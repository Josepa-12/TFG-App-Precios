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
        /// <summary>Frescura mostrada al enviar, conservada hasta emitir AporteCreado.</summary>
        public EstadoFrescura? FrescuraUltimoAporte { get; private set; }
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
        // 4.9b: copias privadas que siguen en la cola de Firestore (también de antes de reiniciar)
        IDisposable escuchaCola;
        string colaDe;
        int turnoCola;
        /// <summary>Por enviar que vigila la escucha (no los de Observar), por id; también están en <see cref="pendientes"/>.</summary>
        readonly System.Collections.Generic.Dictionary<string, Aporte> vigilados = new System.Collections.Generic.Dictionary<string, Aporte>();
        /// <summary>Envíos dentro de la espera: aún no son de nadie y la escucha no los toma.</summary>
        readonly System.Collections.Generic.HashSet<string> enCurso = new System.Collections.Generic.HashSet<string>();
        /// <summary>Ya resueltos en esta cuenta: un aviso por aporte, aunque llegue después otra foto con él por enviar.</summary>
        readonly System.Collections.Generic.HashSet<string> resueltos = new System.Collections.Generic.HashSet<string>();

        // 4.11: lo que ve la app al enviar (aportes públicos del lugar y el lugar con ellos) para el pionero y el tramo
        readonly Func<string, System.Collections.Generic.IReadOnlyList<AportePrecio>> aportesPublicos;
        readonly Func<string, Lugar> conAportes;
        readonly Func<string, Revision> revision;
        /// <summary>
        /// 4.11: lo ganado en la pregunta en curso (precio y, si la hubo, valoración), en cuanto se da por bueno el envío;
        /// null si aún nada. Se olvida al cerrar o cambiar de pregunta.
        /// </summary>
        public Recompensa Recompensa { get; private set; }

        /// <param name="aportesPublicos">4.11: aportes públicos que ve la app de un lugar (ServicioAportesLugares.De); sin él, ninguno.</param>
        /// <param name="revision">7.2: qué está en revisión en un lugar (ServicioRevision.De); sin él, nada.</param>
        /// <param name="conAportes">4.11: el lugar con sus aportes (ServicioLugares.BuscarConAportes); sin él, la fila «Gasto por persona» no se ve.</param>
        public ServicioAportes(ServicioCuentas cuentas, ServicioVisitas visitas, IAportes aportes,
            Func<string, Lugar> buscar, Func<DateTime> reloj = null, Func<int, Task> esperar = null,
            ICatalogoConceptos catalogo = null,
            Func<string, System.Collections.Generic.IReadOnlyList<AportePrecio>> aportesPublicos = null,
            Func<string, Lugar> conAportes = null, Func<string, Revision> revision = null)
        {
            this.revision = revision;
            this.aportesPublicos = aportesPublicos; this.conAportes = conAportes;
            this.cuentas = cuentas; this.visitas = visitas; this.aportes = aportes; this.buscar = buscar; this.catalogo = catalogo;
            this.reloj = reloj ?? (() => DateTime.UtcNow); this.esperar = esperar ?? Task.Delay;
            cuentas.Aportes = this;
            visitas.PreguntaCambiada += Seguir;
            cuentas.SesionCambiada += Sesion;
            cuentas.TipoCambiado += Sesion;
            Vigilar();
            Seguir();
        }
        void Sesion()
        {
            if (propietario != cuentas.Usuario?.Uid || !cuentas.EsCliente)
            { sesion++; visita = null; Flujo = null; propietario = null; Error = null; Enviando = false; EnvioPendiente = false; Recompensa = null; pendientes.Clear(); Cambiado?.Invoke(); }
            Vigilar();
            Seguir();
        }

        /// <summary>
        /// 4.9b: con sesión de cliente, escucha las copias privadas; las que están por enviar se vigilan (sin aviso al
        /// empezar) y se avisa al resolverse. Otra cuenta, sin sesión o sin ser cliente: se para y se vacía, sin avisos.
        /// </summary>
        void Vigilar()
        {
            var uid = !cerrado && cuentas.EsCliente ? cuentas.Usuario?.Uid : null;
            if (uid != null && uid == colaDe)
            {
                // Misma cuenta: si Sesion vació la lista, los vigilados siguen en ella
                bool repuestos = false;
                foreach (var a in vigilados.Values) if (!pendientes.Contains(a)) { pendientes.Add(a); repuestos = true; }
                if (repuestos) Cambiado?.Invoke();
                return;
            }
            PararCola();
            resueltos.Clear();
            if (uid == null) return;
            colaDe = uid;
            int turno = ++turnoCola;
            IDisposable escucha = null;
            try { escucha = aportes.EscucharPendientes(uid, r => Cola(turno, r)); }
            catch { escucha = null; }
            // Un fallo al momento ya paró la escucha (Cola cambió el turno)
            if (turno == turnoCola) escuchaCola = escucha; else escucha?.Dispose();
        }
        void PararCola()
        {
            turnoCola++;
            escuchaCola?.Dispose(); escuchaCola = null; colaDe = null;
            foreach (var a in vigilados.Values) pendientes.Remove(a);
            vigilados.Clear();
        }
        void Cola(int turno, Resultado<System.Collections.Generic.IReadOnlyList<CopiaAporte>> r)
        {
            if (cerrado || turno != turnoCola) return;
            if (!r.Ok || r.Valor == null)
            {
                // Sin avisos: se deja de vigilar; el siguiente cambio de sesión o de tipo vuelve a escuchar
                bool habia = vigilados.Count > 0;
                PararCola();
                if (habia) Cambiado?.Invoke();
                return;
            }
            var vistas = new System.Collections.Generic.Dictionary<string, CopiaAporte>();
            foreach (var c in r.Valor) if (c?.Id != null) vistas[c.Id] = c;
            var publicados = new System.Collections.Generic.List<Aporte>();
            var rechazados = new System.Collections.Generic.List<Aporte>();
            foreach (var par in vigilados.ToArray())
            {
                if (vistas.TryGetValue(par.Key, out var c))
                {
                    if (c.PorEnviar) continue;
                    publicados.Add(par.Value);
                }
                // Firestore deshizo el lote (la visita vuelve sola): no se toca
                else rechazados.Add(par.Value);
                vigilados.Remove(par.Key); pendientes.Remove(par.Value); resueltos.Add(par.Key);
            }
            bool borrando = cuentas.Borrando, nuevos = false;
            if (!borrando)
                foreach (var c in vistas.Values)
                    // Solo los por enviar; ni los de Observar, ni los que están en la espera, ni los ya resueltos
                    if (c.PorEnviar && c.Aporte != null && !vigilados.ContainsKey(c.Id) && !enCurso.Contains(c.Id) &&
                        !resueltos.Contains(c.Id) && !pendientes.Any(p => p.Id == c.Id))
                    { vigilados[c.Id] = c.Aporte; pendientes.Add(c.Aporte); nuevos = true; }
            if (nuevos || publicados.Count > 0 || rechazados.Count > 0) Cambiado?.Invoke();
            if (borrando) return;
            foreach (var a in publicados) { if (cerrado || turno != turnoCola) return; AportePublicado?.Invoke(a); }
            foreach (var a in rechazados) { if (cerrado || turno != turnoCola) return; AporteRechazado?.Invoke(a, ErroresServidor.Desconocido); }
        }
        void Seguir()
        {
            if (cerrado || respondiendo || Enviando || Flujo?.Paso == PasoPregunta.Valorar) return;
            var abierta = visitas.PreguntaAbierta;
            if (abierta == null)
            {
                if (Flujo?.Paso == PasoPregunta.Gracias || Flujo?.Paso == PasoPregunta.GraciasNoFui || Flujo?.Paso == PasoPregunta.Valorar) return;
                visita = null; Flujo = null; Recompensa = null;
            }
            else if (visita?.Id != abierta.Id || propietario != cuentas.Usuario?.Uid)
            {
                var lugar = buscar(abierta.LugarId);
                visita = abierta; propietario = cuentas.Usuario?.Uid; EnvioPendiente = false; Recompensa = null;
                Flujo = lugar == null ? null : new FlujoPregunta(lugar, reloj(), Sugeridos(lugar), revision == null ? (Func<Revision>)null : () => revision(lugar.Id));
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
            visita = null; Flujo = null; Error = null; EnvioPendiente = false; Recompensa = null;
            Cambiado?.Invoke();
        }
        public async Task Confirmar()
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.TeCosto) return;
            var frescura = FrescuraElegida();
            await EnviarPrecio(() => (new Aporte(visita.LugarId, Flujo.Elegida.ConceptoId, Flujo.ImporteCent.Value),
                ReglaRecompensa.Confirmar(frescura)), Flujo.Confirmar);
        }
        EstadoFrescura? FrescuraElegida() => Flujo.Elegida?.Precio.Frescura?.Estado;
        public async Task EnviarOtro(int importeCent)
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.OtroPrecio) return;
            // Pionero (4.7): primer precio de un concepto sugerido; misma forma fija y mismo lote
            bool pionero = Flujo.EsPionero;
            var tipo = pionero ? "pionero" : importeCent == Flujo.ImporteCent ? "confirmacion" : "distinto";
            var concepto = pionero ? Flujo.SugeridoElegido?.Id : Flujo.Elegida?.ConceptoId;
            // 4.11: pionero de verdad solo si la app no ve ningún aporte público de ese concepto en el lugar
            var recompensa = pionero ? ReglaRecompensa.DePionero(Publicos(visita.LugarId), concepto)
                : tipo == "confirmacion" ? ReglaRecompensa.Confirmar(FrescuraElegida()) : ReglaRecompensa.Distinto();
            await EnviarPrecio(() => (new Aporte(visita.LugarId, concepto, importeCent, tipo: tipo), recompensa), Flujo.Enviado);
        }
        /// <summary>Hostelería: el tramo de gasto por persona (índice en <see cref="TramoGasto.Todos"/>); un toque envía.</summary>
        public async Task ElegirTramo(int indice)
        {
            if (!Puede() || Flujo.Paso != PasoPregunta.Tramo) return;
            var lugarId = visita.LugarId;
            await EnviarPrecio(() =>
            {
                var tramo = Flujo.ElegirTramo(indice);
                return (Aporte.DeTramo(lugarId, tramo), ReglaRecompensa.DeTramo(tramo, FilaGasto(lugarId)));
            }, Flujo.Enviado);
        }
        System.Collections.Generic.IReadOnlyList<AportePrecio> Publicos(string lugarId)
        {
            try { return aportesPublicos?.Invoke(lugarId) ?? Array.Empty<AportePrecio>(); }
            catch { return Array.Empty<AportePrecio>(); }
        }
        // 4.11: el precio de la fila «Gasto por persona» del lugar con aportes (4.10b), si la hay
        ValorPrecio? FilaGasto(string lugarId)
        {
            Lugar lugar;
            try { lugar = conAportes?.Invoke(lugarId); }
            catch { lugar = null; }
            var fila = lugar?.Conceptos.FirstOrDefault(c => c.Id == TramoGasto.ConceptoGasto);
            return fila == null ? (ValorPrecio?)null : CalculadoraPrecio.Calcular(fila.Fuentes, reloj()).Valor;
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
            var ganado = ReglaRecompensa.Valorar();
            Enviando = true; Error = null; Cambiado?.Invoke();
            var envio = EnviarValoracion(uid, v, valoracion, ganado);
            var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            var resultado = primero == envio ? await envio : Resultado<bool>.Exito(true);
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || !cuentas.EsCliente) return;
            Enviando = false;
            if (resultado.Ok) { Recompensa = (Recompensa ?? Recompensa.Nada).Mas(ganado); Flujo.Valorar(); Valorado?.Invoke(valoracion); }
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
        async Task<Resultado<bool>> EnviarValoracion(string uid, Visita v, Valoracion valoracion, Recompensa ganado)
        {
            try { return await aportes.Valorar(uid, v, valoracion, ganado); }
            catch { return Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
        }
        async Task EnviarPrecio(Func<(Aporte aporte, Recompensa recompensa)> crear, Action terminar)
        {
            var v = visita; var uid = propietario; var turno = sesion;
            var frescuraMostrada = Flujo.Elegida?.Precio.Frescura?.Estado;
            if (Flujo.EsHosteleria) frescuraMostrada = Flujo.Opciones.FirstOrDefault(o => o.ConceptoId == TramoGasto.ConceptoGasto)?.Precio.Frescura?.Estado;
            Aporte aporte; Recompensa ganado;
            try { (aporte, ganado) = crear(); }
            catch (ArgumentException) { Error = ErroresServidor.NoValido; Cambiado?.Invoke(); return; }
            Enviando = true; Error = null; EnvioPendiente = false; Cambiado?.Invoke();
            // 4.9b: durante la espera la escucha de la cola no lo toma (lo vigila Observar si la espera vence)
            enCurso.Add(aporte.Id);
            Task<Resultado<bool>> envio;
            Task primero;
            try
            {
                envio = Enviar(uid, v, aporte, ganado);
                primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            }
            finally { enCurso.Remove(aporte.Id); }
            // Resuelto dentro de la espera: una foto atrasada con la copia por enviar no debe tomarlo la cola
            if (primero == envio) resueltos.Add(aporte.Id);
            var resultado = primero == envio ? await envio : Resultado<bool>.Exito(true);
            if (cerrado || turno != sesion || cuentas.Usuario?.Uid != uid || !cuentas.EsCliente) return;
            Enviando = false;
            // 4.9: vencida la espera, el lote sigue en la cola de Firestore; se avisa al resolverse
            if (primero != envio)
            {
                // Si la escucha llegó a tomarlo, pasa a Observar: un solo aviso
                if (vigilados.TryGetValue(aporte.Id, out var tomado)) { vigilados.Remove(aporte.Id); pendientes.Remove(tomado); }
                pendientes.Add(aporte); EnvioPendiente = true;
            }
            if (resultado.Ok)
            {
                // 4.11: la recompensa se ve al momento; en la cola, el saldo del servidor la suma al enviarse el lote
                Recompensa = ganado;
                terminar();
                respondiendo = true;
                try { visitas.Responder(v, aporte.Id); }
                finally { respondiendo = false; }
                FrescuraUltimoAporte = frescuraMostrada;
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
        async Task<Resultado<bool>> Enviar(string uid, Visita v, Aporte aporte, Recompensa ganado)
        {
            try { return await aportes.Crear(uid, v, aporte, ganado); }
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
            // 4.9b: la escucha de la cola ya no lo toma aunque llegue otra foto con él por enviar
            if (salio) resueltos.Add(aporte.Id);
            // Resuelto durante la valoración: el «Gracias» posterior vuelve al texto normal
            if (salio && visita?.Id == v.Id) EnvioPendiente = false;
            if (r.Ok) { Cambiado?.Invoke(); if (avisar) AportePublicado?.Invoke(aporte); return; }
            if (r.Error == ErroresServidor.SinPermiso)
            { visitas.RechazarAporte(v); if (visita?.Id == v.Id) { Error = VisitaSinRespuestas; Recompensa = null; } }
            else
            {
                visitas.Restaurar(v);
                // 4.11: el servidor no sumó nada: no se enseña lo ganado
                if (visita?.Id == v.Id) { Error = r.Error; Recompensa = null; }
            }
            Cambiado?.Invoke();
            if (avisar) AporteRechazado?.Invoke(aporte, r.Error);
        }
        public void Dispose()
        {
            cerrado = true;
            PararCola();
            visitas.PreguntaCambiada -= Seguir;
            cuentas.SesionCambiada -= Sesion; cuentas.TipoCambiado -= Sesion;
            if (cuentas.Aportes == this) cuentas.Aportes = null;
        }
    }
}
