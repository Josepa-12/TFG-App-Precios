using System;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Lógica de la pregunta abierta; la pantalla de 4.4b consumirá estos métodos.</summary>
    public sealed class ServicioAportes : IDisposable
    {
        public const string VisitaSinRespuestas = "visita sin respuestas";
        readonly ServicioCuentas cuentas;
        readonly ServicioVisitas visitas;
        readonly IAportes aportes;
        readonly Func<string, Lugar> buscar;
        readonly Func<DateTime> reloj;
        readonly Func<int, Task> esperar;
        readonly ICatalogoConceptos catalogo;
        Visita visita;
        string propietario;
        bool cerrado, respondiendo;
        int sesion;
        public FlujoPregunta Flujo { get; private set; }
        public string Error { get; private set; }
        public bool Enviando { get; private set; }
        public event Action Cambiado;
        public event Action<Visita> PreguntaRespondida;
        public event Action<Visita> PreguntaAplazada;
        /// <summary>Salta al dar por bueno el envío, también si vence la espera y el lote sigue en la cola.
        /// La recompensa de la 4.11 debe usar <see cref="AportePublicado"/> o un envío confirmado.</summary>
        public event Action<Aporte> AporteCreado;
        public event Action<Valoracion> Valorado;
        /// <summary>4.9: aportes que pasaron la espera y siguen en la cola de Firestore (solo memoria).</summary>
        readonly System.Collections.Generic.List<Aporte> pendientes = new System.Collections.Generic.List<Aporte>();
        public System.Collections.Generic.IReadOnlyList<Aporte> Pendientes => pendientes;
        /// <summary>El último envío del flujo actual venció la espera: la pantalla elige el toast «se enviará…».</summary>
        public bool EnvioPendiente { get; private set; }
        /// <summary>Un aporte pendiente se publicó (una sola vez por aporte).</summary>
        public event Action<Aporte> AportePublicado;
        /// <summary>Un aporte pendiente se rechazó; el error es el de <see cref="ErroresServidor"/>.</summary>
        public event Action<Aporte, string> AporteRechazado;

        public ServicioAportes(ServicioCuentas cuentas, ServicioVisitas visitas, IAportes aportes,
            Func<string, Lugar> buscar, Func<DateTime> reloj = null, Func<int, Task> esperar = null,
            ICatalogoConceptos catalogo = null)
        {
            this.cuentas = cuentas; this.visitas = visitas; this.aportes = aportes; this.buscar = buscar; this.catalogo = catalogo;
            this.reloj = reloj ?? (() => DateTime.UtcNow); this.esperar = esperar ?? Task.Delay;
            cuentas.Aportes = this;
            visitas.PreguntaCambiada += Seguir;
            cuentas.SesionCambiada += Sesion;
            cuentas.TipoCambiado += Sesion;
            Seguir();
        }
        void Sesion()
        {
            if (propietario != cuentas.Usuario?.Uid || !cuentas.EsCliente)
            { sesion++; visita = null; Flujo = null; propietario = null; Error = null; Enviando = false; EnvioPendiente = false; pendientes.Clear(); Cambiado?.Invoke(); }
            Seguir();
        }
        void Seguir()
        {
            if (cerrado || respondiendo || Enviando || Flujo?.Paso == PasoPregunta.Valorar) return;
            var abierta = visitas.PreguntaAbierta;
            if (abierta == null)
            {
                if (Flujo?.Paso == PasoPregunta.Gracias || Flujo?.Paso == PasoPregunta.GraciasNoFui || Flujo?.Paso == PasoPregunta.Valorar) return;
                visita = null; Flujo = null;
            }
            else if (visita?.Id != abierta.Id || propietario != cuentas.Usuario?.Uid)
            {
                var lugar = buscar(abierta.LugarId);
                visita = abierta; propietario = cuentas.Usuario?.Uid; EnvioPendiente = false;
                Flujo = lugar == null ? null : new FlujoPregunta(lugar, reloj(), Sugeridos(lugar));
                Error = lugar == null ? ErroresServidor.NoEncontrado : null;
            }
            Cambiado?.Invoke();
        }
        System.Collections.Generic.IReadOnlyList<ConceptoSugerido> Sugeridos(Lugar lugar)
        {
            // Solo hace falta en un sitio sin conceptos fuera de hostelería (FlujoPregunta ignora el resto)
            if (catalogo == null || lugar.Plantilla == Plantilla.Hosteleria || lugar.Conceptos.Count > 0) return null;
            try { return catalogo.Sugeridos(lugar.Tipo, lugar.Plantilla); }
            catch { return null; }
        }
        bool Puede() => !cerrado && !Enviando && Flujo != null && visita != null &&
            propietario == cuentas.Usuario?.Uid && cuentas.EsCliente && !cuentas.Borrando &&
            visitas.PreguntaAbierta?.Id == visita.Id;
        public void HasIdo(bool si)
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.HasIdo) return;
            Error = null;
            respondiendo = true;
            try
            {
                if (!si && !visitas.Descartar(visita.Id))
                { Error = VisitaSinRespuestas; Cambiado?.Invoke(); return; }
                Flujo.HasIdo(si);
                if (!si) PreguntaRespondida?.Invoke(visita);
                else if (Flujo.Paso == PasoPregunta.Gracias) { visitas.Responder(visita); PreguntaRespondida?.Invoke(visita); }
            }
            finally { respondiendo = false; }
            Cambiado?.Invoke();
        }
        public void Elegir(string conceptoId)
        { if (Puede() && Flujo.Paso == PasoPregunta.QueUsaste) {
            try { Flujo.Elegir(conceptoId); Error = null; }
            catch (ArgumentException) { Error = ErroresServidor.NoValido; }
            Cambiado?.Invoke(); } }
        /// <summary>Pionero (4.7): el concepto sugerido; un id que no está deja el paso y pone <see cref="ErroresServidor.NoValido"/>.</summary>
        public void ElegirSugerido(string id)
        { if (Puede() && Flujo.Paso == PasoPregunta.Pionero) {
            try { Flujo.ElegirSugerido(id); Error = null; }
            catch (ArgumentException) { Error = ErroresServidor.NoValido; }
            Cambiado?.Invoke(); } }
        public void OtroPrecio()
        { if (Puede() && Flujo.Paso == PasoPregunta.TeCosto) { Flujo.OtroPrecio(); Error = null; Cambiado?.Invoke(); } }
        public void Atras()
        {
            if (cerrado || Enviando) return;
            if (Flujo?.Paso == PasoPregunta.Valorar) { Saltar(); return; }
            if (Terminada()) { Limpiar(); return; }
            if (!Puede()) return;
            if (!Flujo.Atras()) MasTarde();
            else { Error = null; Cambiado?.Invoke(); }
        }
        public void MasTarde()
        {
            if (cerrado || Enviando) return;
            if (Flujo?.Paso == PasoPregunta.Valorar) { Saltar(); return; }
            if (Terminada()) { Limpiar(); return; }
            if (visita == null) return;
            var aplazada = visita;
            visitas.MasTarde();
            Limpiar();
            PreguntaAplazada?.Invoke(aplazada);
        }
        bool Terminada() => Flujo?.Paso == PasoPregunta.Gracias || Flujo?.Paso == PasoPregunta.GraciasNoFui;
        void Limpiar()
        {
            visita = null; Flujo = null; Error = null; EnvioPendiente = false;
            Cambiado?.Invoke();
        }
        public async Task Confirmar()
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.TeCosto) return;
            await EnviarPrecio(() => new Aporte(visita.LugarId, Flujo.Elegida.ConceptoId, Flujo.ImporteCent.Value), Flujo.Confirmar);
        }
        public async Task EnviarOtro(int importeCent)
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.OtroPrecio) return;
            // Pionero (4.7): primer precio de un concepto sugerido; misma forma fija y mismo lote
            bool pionero = Flujo.EsPionero;
            var tipo = pionero ? "pionero" : importeCent == Flujo.ImporteCent ? "confirmacion" : "distinto";
            var concepto = pionero ? Flujo.SugeridoElegido?.Id : Flujo.Elegida?.ConceptoId;
            await EnviarPrecio(() => new Aporte(visita.LugarId, concepto, importeCent, tipo: tipo), Flujo.Enviado);
        }
        /// <summary>Hostelería: el tramo de gasto por persona (índice en <see cref="TramoGasto.Todos"/>); un toque envía.</summary>
        public async Task ElegirTramo(int indice)
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.Tramo) return;
            await EnviarPrecio(() => Aporte.DeTramo(visita.LugarId, Flujo.ElegirTramo(indice)), Flujo.Enviado);
        }
        public async Task Valorar(System.Collections.Generic.IReadOnlyDictionary<string, int> criterios)
        {
            if (cerrado || Enviando || Flujo?.Paso != PasoPregunta.Valorar || visita == null || propietario != cuentas.Usuario?.Uid || !cuentas.EsCliente || cuentas.Borrando) return;
            if (criterios != null && criterios.Keys.Any(clave => !Flujo.Criterios.Contains(clave)))
            { Error = ErroresServidor.NoValido; Cambiado?.Invoke(); return; }
            Valoracion valoracion;
            try { valoracion = new Valoracion(visita.LugarId, criterios); }
            catch (ArgumentException) { Error = ErroresServidor.NoValido; Cambiado?.Invoke(); return; }
            var uid = propietario; var v = visita; var turno = sesion;
            Enviando = true; Error = null; Cambiado?.Invoke();
            var envio = EnviarValoracion(uid, v, valoracion);
            var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            var resultado = primero == envio ? await envio : Resultado<bool>.Exito(true);
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || !cuentas.EsCliente) return;
            Enviando = false;
            if (resultado.Ok) { Flujo.Valorar(); Valorado?.Invoke(valoracion); }
            else if (resultado.Error == ErroresServidor.SinPermiso) { Flujo.Saltar(); }
            else Error = resultado.Error;
            if (Flujo.Paso == PasoPregunta.Gracias && visitas.PreguntaAbierta != null && visitas.PreguntaAbierta.Id != v.Id) Seguir();
            Cambiado?.Invoke();
        }
        public void Saltar()
        {
            if (cerrado || Enviando || Flujo?.Paso != PasoPregunta.Valorar) return;
            Flujo.Saltar();
            if (visitas.PreguntaAbierta != null && visitas.PreguntaAbierta.Id != visita.Id) Seguir();
            Cambiado?.Invoke();
        }
        async Task<Resultado<bool>> EnviarValoracion(string uid, Visita v, Valoracion valoracion)
        {
            try { return await aportes.Valorar(uid, v, valoracion); }
            catch { return Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
        }
        async Task EnviarPrecio(Func<Aporte> crear, Action terminar)
        {
            var v = visita; var uid = propietario; var turno = sesion;
            Aporte aporte;
            try { aporte = crear(); }
            catch (ArgumentException) { Error = ErroresServidor.NoValido; Cambiado?.Invoke(); return; }
            Enviando = true; Error = null; EnvioPendiente = false; Cambiado?.Invoke();
            var envio = Enviar(uid, v, aporte);
            var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            var resultado = primero == envio ? await envio : Resultado<bool>.Exito(true);
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || !cuentas.EsCliente) return;
            Enviando = false;
            // 4.9: vencida la espera, el lote sigue en la cola de Firestore; se avisa al resolverse
            if (primero != envio) { pendientes.Add(aporte); EnvioPendiente = true; }
            if (resultado.Ok)
            {
                terminar();
                respondiendo = true;
                try { visitas.Responder(v, aporte.Id); }
                finally { respondiendo = false; }
                PreguntaRespondida?.Invoke(v); AporteCreado?.Invoke(aporte);
            }
            else if (resultado.Error == ErroresServidor.SinPermiso)
            {
                Error = VisitaSinRespuestas;
                respondiendo = true;
                try { visitas.RechazarAporte(v); }
                finally { respondiendo = false; }
            }
            else Error = resultado.Error;
            if (visitas.PreguntaAbierta != null && visitas.PreguntaAbierta.Id != v.Id) Seguir();
            Cambiado?.Invoke();
            if (primero != envio) _ = Observar(envio, uid, v, turno, aporte);
        }
        async Task<Resultado<bool>> Enviar(string uid, Visita v, Aporte aporte)
        {
            try { return await aportes.Crear(uid, v, aporte); }
            catch { return Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
        }
        async Task Observar(Task<Resultado<bool>> envio, string uid, Visita v, int turno, Aporte aporte)
        {
            var r = await envio;
            // Otra cuenta o sesión: Sesion() ya vació Pendientes y no se avisa de la anterior
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid) return;
            // La lista solo decide el aviso (uno por aporte, nunca repetido; ninguno mientras se borra la cuenta)
            bool salio = pendientes.Remove(aporte);
            bool avisar = salio && !cuentas.Borrando;
            // Resuelto durante la valoración: el «Gracias» posterior vuelve al texto normal
            if (salio && visita?.Id == v.Id) EnvioPendiente = false;
            if (r.Ok) { Cambiado?.Invoke(); if (avisar) AportePublicado?.Invoke(aporte); return; }
            if (r.Error == ErroresServidor.SinPermiso)
            { visitas.RechazarAporte(v); if (visita?.Id == v.Id) Error = VisitaSinRespuestas; }
            else
            {
                visitas.Restaurar(v);
                if (visita?.Id == v.Id) Error = r.Error;
            }
            Cambiado?.Invoke();
            if (avisar) AporteRechazado?.Invoke(aporte, r.Error);
        }
        public void Dispose()
        {
            cerrado = true;
            visitas.PreguntaCambiada -= Seguir;
            cuentas.SesionCambiada -= Sesion; cuentas.TipoCambiado -= Sesion;
            if (cuentas.Aportes == this) cuentas.Aportes = null;
        }
    }
}
