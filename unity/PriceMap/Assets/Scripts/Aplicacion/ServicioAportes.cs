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
        public event Action<Aporte> AporteCreado;
        public event Action<Valoracion> Valorado;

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
            { sesion++; visita = null; Flujo = null; propietario = null; Error = null; Enviando = false; Cambiado?.Invoke(); }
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
                visita = abierta; propietario = cuentas.Usuario?.Uid;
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
            visita = null; Flujo = null; Error = null;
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
            Enviando = true; Error = null; Cambiado?.Invoke();
            var envio = Enviar(uid, v, aporte);
            var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            var resultado = primero == envio ? await envio : Resultado<bool>.Exito(true);
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || !cuentas.EsCliente) return;
            Enviando = false;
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
            if (primero != envio) _ = Observar(envio, uid, v, turno);
        }
        async Task<Resultado<bool>> Enviar(string uid, Visita v, Aporte aporte)
        {
            try { return await aportes.Crear(uid, v, aporte); }
            catch { return Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
        }
        async Task Observar(Task<Resultado<bool>> envio, string uid, Visita v, int turno)
        {
            var r = await envio;
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || r.Ok) return;
            if (r.Error == ErroresServidor.SinPermiso)
            { visitas.RechazarAporte(v); if (visita?.Id == v.Id) Error = VisitaSinRespuestas; }
            else
            {
                visitas.Restaurar(v);
                if (visita?.Id == v.Id) Error = r.Error;
            }
            Cambiado?.Invoke();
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
