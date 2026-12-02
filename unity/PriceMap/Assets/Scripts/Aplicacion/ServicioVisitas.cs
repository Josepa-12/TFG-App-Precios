using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Visitas verificadas (historia 4.2) y su pregunta de llegada (historia 4.3): crea la visita al acercarse, programa la
    /// notificación +1 h, abre la pregunta al tocarla (o la deja pendiente), pasa a pendiente las que nadie tocó, lleva la
    /// lista de pendientes (7 días) y cierra la pregunta con «Más tarde» o descartándola. Solo clientes con sesión.
    /// </summary>
    public sealed class ServicioVisitas : IDisposable
    {
        public const string ClavePendiente = "visitas.pendiente";
        readonly ServicioNavegacion navegacion;
        readonly ServicioCuentas cuentas;
        readonly IVisitas visitas;
        readonly IPreferencias preferencias;
        readonly Func<DateTime> reloj;
        readonly INotificaciones notificaciones;
        readonly Func<string, string> titulo;
        readonly Func<string> texto;
        readonly Action<string> registrar;
        readonly HashSet<string> enviando = new HashSet<string>();
        // Cambios de estado en vuelo («id|estado»), para no repetirlos mientras llega la instantánea nueva
        readonly HashSet<string> cambiando = new HashSet<string>();
        // Notificaciones ya canceladas en esta sesión (visitas cerradas), para no repetir la llamada en cada instantánea
        readonly HashSet<string> canceladas = new HashSet<string>();
        // Programadas en esta ejecución (uid, id de visita), para cancelarlas al salir aunque aún no estén en la escucha
        readonly List<(string uid, string id)> programadas = new List<(string, string)>();
        // Visitas de la sesión que se han visto sin contestar: su notificación puede seguir programada
        readonly HashSet<string> vistasAbiertas = new HashSet<string>();
        // Decididas antes de la primera lectura: se programan (o no) al leer
        readonly List<(string uid, Visita visita, string nombre)> porProgramar = new List<(string, Visita, string)>();
        // Hora local a la que se decidió crear cada visita: «creado» mientras el servidor no ha puesto la suya
        readonly Dictionary<string, DateTime> creadasAqui = new Dictionary<string, DateTime>();
        Dictionary<string, Visita> conocidas = new Dictionary<string, Visita>();
        bool creada, cerrado, leidas, actualizando, otraVez;
        IDisposable escucha;
        string uid;
        string uidBorrando;
        string tocada;
        int sesion;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();
        public IReadOnlyList<string> Documentos { get; private set; } = Array.Empty<string>();
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;
        public static string Coleccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/visitas";
        public event Action<Visita> VisitaCreada;

        /// <summary>La visita cuya pregunta está abierta (historia 4.3); null si no hay ninguna.</summary>
        public Visita PreguntaAbierta { get; private set; }
        /// <summary>Ha cambiado PreguntaAbierta.</summary>
        public event Action PreguntaCambiada;
        /// <summary>
        /// Visitas propias sin aporte, pendientes (o nuevas con la hora pasada) y de menos de 7 días; la más reciente primero.
        /// </summary>
        public IReadOnlyList<Visita> Pendientes { get; private set; } = Array.Empty<Visita>();
        /// <summary>Ha cambiado Pendientes.</summary>
        public event Action PendientesCambiadas;

        /// <param name="notificaciones">Sin él, no se programa nada y la visita se crea «nueva» (como en la 4.2).</param>
        /// <param name="titulo">Título de la notificación con el nombre del lugar («¿Qué tal en …?»).</param>
        /// <param name="texto">Texto de la notificación.</param>
        public ServicioVisitas(ServicioNavegacion navegacion, ServicioCuentas cuentas, IVisitas visitas,
            IPreferencias preferencias, Func<DateTime> reloj = null, INotificaciones notificaciones = null,
            Func<string, string> titulo = null, Func<string> texto = null, Action<string> registrar = null)
        {
            this.navegacion = navegacion; this.cuentas = cuentas; this.visitas = visitas;
            this.preferencias = preferencias; this.reloj = reloj ?? (() => DateTime.UtcNow);
            this.notificaciones = notificaciones;
            this.titulo = titulo ?? (lugar => "¿Qué tal en " + lugar + "?");
            this.texto = texto ?? (() => "Cuéntanos cuánto pagaste y gana monedas.");
            this.registrar = registrar;
            navegacion.RutaIniciada += Empezar;
            navegacion.TiempoRestanteCambiado += Evaluar;
            navegacion.RutaTerminada += Terminar;
            navegacion.HaLlegado += AlLlegar;
            cuentas.SesionCambiada += Seguir;
            cuentas.Visitas = this;
            cuentas.TipoCambiado += AlCambiarCuenta;
            cuentas.BorradoCambiado += AlBorrar;
            cuentas.CuentaBorrada += LimpiarPendientes;
            Seguir();
        }
        void Seguir()
        {
            if (uid != cuentas.Usuario?.Uid)
            {
                if (uid != null) CancelarDe(uid);
                escucha?.Dispose(); escucha = null;
                lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                lectura = new TaskCompletionSource<Resultado<bool>>();
                uid = cuentas.Usuario?.Uid; sesion++;
                Documentos = Array.Empty<string>();
                conocidas = new Dictionary<string, Visita>();
                leidas = false;
                canceladas.Clear();
                porProgramar.Clear();
                if (uid != null)
                {
                    int actual = sesion;
                    var nueva = visitas.Escuchar(uid, r =>
                    {
                        if (cerrado || actual != sesion) return;
                        if (lectura.Task.IsCompleted) lectura = new TaskCompletionSource<Resultado<bool>>();
                        if (!r.Ok) { lectura.TrySetResult(Resultado<bool>.Fallo(r.Error)); return; }
                        Documentos = r.Valor.Select(d => d.Id).ToArray();
                        var mapa = new Dictionary<string, Visita>();
                        var ahora = reloj();
                        foreach (var d in r.Valor)
                            if (LeerVisita(d, ahora, out var v))
                            {
                                mapa[d.Id] = v;
                                if (ReglaPreguntas.Abierta(v, ahora)) vistasAbiertas.Add(d.Id);
                            }
                        conocidas = mapa; leidas = true;
                        if (notificaciones != null) ProgramarEsperadas();
                        lectura.TrySetResult(Resultado<bool>.Exito(true));
                        Actualizar();
                    });
                    if (!cerrado && actual == sesion) escucha = nueva; else nueva.Dispose();
                }
            }
            AlCambiarCuenta();
        }
        void AlCambiarCuenta()
        {
            Reintentar();
            if (navegacion.Activa) Evaluar(navegacion.SegundosRestantes);
            Actualizar();
        }
        void AlBorrar() { if (cuentas.Borrando) uidBorrando = cuentas.Usuario?.Uid; }
        void LimpiarPendientes()
        {
            if (uidBorrando == null) return;
            Guardar(Registros().Where(r => Uri.UnescapeDataString(r.Split('|')[0]) != uidBorrando).ToList());
            uidBorrando = null;
        }
        void Empezar(string _) { creada = false; Evaluar(navegacion.SegundosRestantes); }
        void Terminar(MotivoFinRuta _) { creada = false; }
        // La llegada puede saltar directamente desde > 5 min y no emite el cambio de minuto.
        void AlLlegar(string _) => Evaluar(navegacion.SegundosRestantes);
        void Evaluar(double segundos)
        {
            if (cerrado || cuentas.Borrando || !navegacion.Activa || !ReglaVisita.PuedeCrear(navegacion.LugarDestino,
                cuentas.Usuario != null && cuentas.EsCliente, segundos, creada)) return;
            creada = true;
            var lugar = navegacion.LugarDestino;
            string propio = cuentas.Usuario.Uid;
            // Sin permiso de notificaciones no se programa nada y la visita nace pendiente (UX-DR16)
            bool avisar = notificaciones != null && notificaciones.Estado == EstadoNotificaciones.Concedido;
            var visita = new Visita(lugar.Id, reloj(), notificaciones == null || avisar ? EstadoVisita.Nueva : EstadoVisita.Pendiente);
            creadasAqui[visita.Id] = visita.Creado.Value;
            // En el móvil y sin esperar al servidor: sirve sin conexión. Si ya existe (otra ruta del día), tiene la suya;
            // sin haber leído aún las visitas, se decide con la primera lectura
            if (avisar)
            {
                if (leidas && uid == propio) { if (!conocidas.ContainsKey(visita.Id)) Programar(propio, visita, lugar.Nombre); }
                else porProgramar.Add((propio, visita, lugar.Nombre));
            }
            string registro = Uri.EscapeDataString(propio) + "|" + Uri.EscapeDataString(visita.LugarId) + "|" + visita.Fecha
                + (visita.Estado == EstadoVisita.Nueva ? "" : "|" + Visita.Texto(visita.Estado));
            var pendientes = Registros();
            if (!pendientes.Contains(registro)) { pendientes.Add(registro); Guardar(pendientes); }
            Reintentar();
        }
        void Programar(string propio, Visita visita, string nombre)
        {
            notificaciones.Programar(IdNotificacion(propio, visita.Id), titulo(nombre), texto(),
                ReglaPreguntas.Aviso(visita.Creado.Value), Datos(propio, visita.Id));
            programadas.Add((propio, visita.Id));
            canceladas.Remove(visita.Id); // si se cierra después, hay que volver a cancelarla
        }
        // Lo que esperaba a la primera lectura: solo si la visita no existía o sigue nueva y sin aporte
        void ProgramarEsperadas()
        {
            var esperadas = porProgramar.ToList();
            porProgramar.Clear();
            foreach (var (propio, visita, nombre) in esperadas)
                if (propio == uid && (!conocidas.TryGetValue(visita.Id, out var v) || (v.Estado == EstadoVisita.Nueva && !v.AporteHecho)))
                    Programar(propio, visita, nombre);
        }
        // Varias rutas sin conexión no deben sobrescribir el pendiente anterior.
        List<string> Registros() => (preferencias.Leer(ClavePendiente) ?? "").Split('\n')
            .Where(s => s.Length > 0).ToList();
        void Guardar(List<string> pendientes)
        {
            if (pendientes.Count == 0) preferencias.Borrar(ClavePendiente);
            else preferencias.Guardar(ClavePendiente, string.Join("\n", pendientes));
        }
        void Reintentar()
        {
            if (cerrado || cuentas.Borrando || !cuentas.EsCliente || cuentas.Usuario == null) return;
            foreach (string registro in Registros())
            {
                var partes = registro.Split('|');
                if ((partes.Length != 3 && partes.Length != 4) || Uri.UnescapeDataString(partes[0]) != cuentas.Usuario.Uid
                    || !DateTime.TryParseExact(partes[2], "yyyyMMdd", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var fecha)) continue;
                var estado = EstadoVisita.Nueva;
                if (partes.Length == 4 && !Visita.Leer(partes[3], out estado)) continue;
                if (enviando.Add(registro)) _ = Enviar(registro, cuentas.Usuario.Uid,
                    new Visita(Uri.UnescapeDataString(partes[1]), fecha, estado));
            }
        }
        async Task Enviar(string registro, string uid, Visita visita)
        {
            Resultado<bool> r;
            try { r = await visitas.Crear(uid, visita); }
            catch { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            enviando.Remove(registro);
            if (cerrado) return;
            if (r.Ok || r.Error == ErroresServidor.SinPermiso)
            {
                var pendientes = Registros(); pendientes.Remove(registro); Guardar(pendientes);
                // Rechazada: su notificación preguntaría por una visita que no existe
                if (!r.Ok) notificaciones?.Cancelar(IdNotificacion(uid, visita.Id));
                // Ya existía (otra ruta del día): la recién programada sobra salvo que la existente siga nueva y sin aporte
                else if (!r.Valor && programadas.Contains((uid, visita.Id))
                    && !(this.uid == uid && conocidas.TryGetValue(visita.Id, out var existente)
                         && existente.Estado == EstadoVisita.Nueva && !existente.AporteHecho))
                {
                    notificaciones?.Cancelar(IdNotificacion(uid, visita.Id));
                    programadas.Remove((uid, visita.Id));
                }
                if (r.Ok && r.Valor && cuentas.Usuario?.Uid == uid && cuentas.EsCliente && !cuentas.Borrando)
                    VisitaCreada?.Invoke(visita);
            }
        }

        // ── Pregunta de llegada (historia 4.3) ──

        /// <summary>
        /// Al arrancar y al volver delante (lo llama el Arranque): toma la notificación tocada, si la hay, y pasa a pendiente
        /// las visitas cuya hora ya pasó. Lo tocado espera a que haya sesión y se hayan leído las visitas.
        /// </summary>
        public void Revisar()
        {
            // (Los datos de otra notificación, como las de «Avísame si cambia», los reparte ServicioVigilancia.Revisar.)
            if (cerrado) return;
            string datos = notificaciones?.TomarAbierta();
            if (datos != null) tocada = datos;
            Actualizar();
        }

        /// <summary>
        /// Lo que depende de la hora, sin mirar la notificación: con la app delante, una vez por minuto (Arranque), para pasar
        /// a pendiente las visitas que cumplen la hora y quitar las caducadas.
        /// </summary>
        public void Comprobar() => Actualizar();

        /// <summary>
        /// Una notificación ya tomada de <see cref="INotificaciones.TomarAbierta"/> por otro servicio (ServicioVigilancia, 7.3)
        /// que resultó ser de una visita: se queda como tocada para el siguiente <see cref="Revisar"/>.
        /// </summary>
        public void Tocada(string datos)
        {
            if (!string.IsNullOrEmpty(datos)) tocada = datos;
        }

        /// <summary>
        /// Abre la pregunta de una visita aún sin contestar (lista de pendientes, 4.3b). False si no se puede: otra pregunta
        /// abierta, visita desconocida, caducada o ya contestada, o sin cuenta de cliente.
        /// </summary>
        public bool AbrirPregunta(string visitaId)
        {
            if (!Activo() || PreguntaAbierta != null || visitaId == null
                || !conocidas.TryGetValue(visitaId, out var v) || !ReglaPreguntas.Abierta(v, reloj())) return false;
            Abrir(v);
            Actualizar();
            return true;
        }

        /// <summary>«Más tarde»: la visita de la pregunta abierta queda pendiente y la pregunta se cierra. Sin ella, nada.</summary>
        public void MasTarde()
        {
            var v = PreguntaAbierta;
            if (v == null) return;
            Cerrar();
            if (Activo())
            {
                notificaciones?.Cancelar(IdNotificacion(uid, v.Id));
                if (v.Estado != EstadoVisita.Pendiente) CambiarEstado(v, EstadoVisita.Pendiente);
            }
            Actualizar();
        }

        /// <summary>
        /// Descarta una visita (la de la pregunta abierta si no se dice cuál): queda «descartada» y sale de pendientes.
        /// False si no hay ninguna que descartar.
        /// </summary>
        public bool Descartar(string visitaId = null)
        {
            visitaId ??= PreguntaAbierta?.Id;
            if (!Activo() || visitaId == null || !conocidas.TryGetValue(visitaId, out var v)
                || !ReglaPreguntas.Abierta(v, reloj())) return false;
            if (PreguntaAbierta?.Id == visitaId) Cerrar();
            notificaciones?.Cancelar(IdNotificacion(uid, v.Id));
            CambiarEstado(v, EstadoVisita.Descartada);
            Actualizar();
            return true;
        }

        /// <summary>Cierra una respuesta; con aporte el lote ya escribió el estado.</summary>
        internal void Responder(Visita visita, string aporteId = null)
        {
            if (!Activo()) return;
            if (aporteId == null) CambiarEstado(visita, EstadoVisita.Respondida);
            conocidas[visita.Id] = new Visita(visita.LugarId, visita.Fecha, visita.Creado,
                EstadoVisita.Respondida, aporteId != null, aporteId);
            if (PreguntaAbierta?.Id == visita.Id) Cerrar();
            notificaciones?.Cancelar(IdNotificacion(uid, visita.Id));
            Actualizar();
        }

        internal void Restaurar(Visita visita)
        {
            if (!Activo()) return;
            conocidas[visita.Id] = visita;
            Actualizar();
        }

        internal void RechazarAporte(Visita visita)
        {
            if (!Activo()) return;
            conocidas[visita.Id] = new Visita(visita.LugarId, visita.Fecha, visita.Creado, EstadoVisita.Descartada, false);
            if (PreguntaAbierta?.Id == visita.Id) Cerrar();
            notificaciones?.Cancelar(IdNotificacion(uid, visita.Id));
            CambiarEstado(visita, EstadoVisita.Descartada);
            Actualizar();
        }

        bool Activo() => !cerrado && uid != null && leidas && cuentas.Usuario?.Uid == uid && cuentas.EsCliente && !cuentas.Borrando;

        void Abrir(Visita v)
        {
            PreguntaAbierta = v;
            notificaciones?.Cancelar(IdNotificacion(uid, v.Id));
            registrar?.Invoke("PriceMap: pregunta abierta de la visita " + v.Id + ".");
            PreguntaCambiada?.Invoke();
        }

        void Cerrar()
        {
            if (PreguntaAbierta == null) return;
            PreguntaAbierta = null;
            PreguntaCambiada?.Invoke();
        }

        // Lo que depende de la hora, de la sesión y de lo leído; si se vuelve a pedir mientras se hace, se repite al final
        void Actualizar()
        {
            if (cerrado) return;
            if (actualizando) { otraVez = true; return; }
            actualizando = true;
            try
            {
                do { otraVez = false; ActualizarUnaVez(); } while (otraVez && !cerrado);
            }
            finally { actualizando = false; }
        }

        void ActualizarUnaVez()
        {
            if (!Activo())
            {
                // Sin sesión de cliente no hay pregunta ni pendientes; lo tocado espera a la sesión (si es de otra, se olvida)
                if (uid != null && tocada != null && cuentas.Usuario?.Uid == uid && Partir(tocada).uid != uid) tocada = null;
                Cerrar();
                PonerPendientes(Array.Empty<Visita>());
                return;
            }
            var ahora = reloj();

            // La pregunta abierta se cierra si su visita ya no admite respuesta (contestada, descartada, caducada o borrada)
            if (PreguntaAbierta != null && (!conocidas.TryGetValue(PreguntaAbierta.Id, out var abierta)
                || !ReglaPreguntas.Abierta(abierta, ahora))) Cerrar();
            else if (PreguntaAbierta != null) PreguntaAbierta = conocidas[PreguntaAbierta.Id];

            // Notificación tocada: se abre su pregunta, salvo ruta en curso u otra pregunta abierta (→ pendiente)
            if (tocada != null)
            {
                var (deUid, visitaId) = Partir(tocada);
                tocada = null;
                if (deUid == uid && visitaId != null && conocidas.TryGetValue(visitaId, out var v) && ReglaPreguntas.Abierta(v, ahora)
                    && PreguntaAbierta?.Id != visitaId)
                {
                    if (navegacion.Activa || PreguntaAbierta != null)
                    {
                        notificaciones?.Cancelar(IdNotificacion(uid, v.Id));
                        if (v.Estado != EstadoVisita.Pendiente) CambiarEstado(v, EstadoVisita.Pendiente);
                    }
                    else Abrir(v);
                }
            }

            foreach (var id in conocidas.Keys.ToList())
            {
                if (!conocidas.TryGetValue(id, out var v)) continue;
                // Sin tocarla: nueva con la hora pasada → pendiente (la abierta se queda como está hasta «Más tarde»)
                if (ReglaPreguntas.PasaAPendiente(v, ahora) && PreguntaAbierta?.Id != id) CambiarEstado(v, EstadoVisita.Pendiente);
                // Contestada o descartada hace poco: si su notificación no ha saltado, ya no debe
                if (!ReglaPreguntas.Abierta(v, ahora) && v.Creado.HasValue && ahora.ToUniversalTime() < v.Creado.Value + ReglaPreguntas.Caducidad
                    && canceladas.Add(id))
                    notificaciones?.Cancelar(IdNotificacion(uid, id));
            }

            PonerPendientes(conocidas.Values.Where(v => ReglaPreguntas.EsPendiente(v, ahora))
                .OrderByDescending(v => v.Creado).ThenBy(v => v.Id, StringComparer.Ordinal).ToArray());
        }

        void PonerPendientes(IReadOnlyList<Visita> nuevas)
        {
            bool igual = nuevas.Count == Pendientes.Count
                && nuevas.Zip(Pendientes, (a, b) => a.Id == b.Id && a.Estado == b.Estado).All(x => x);
            if (igual) return;
            Pendientes = nuevas;
            PendientesCambiadas?.Invoke();
        }

        void CambiarEstado(Visita v, EstadoVisita estado)
        {
            string clave = v.Id + "|" + Visita.Texto(estado);
            if (uid == null || !cambiando.Add(clave)) return;
            _ = Cambiar(uid, v.Id, estado, clave);
        }

        async Task Cambiar(string propio, string visitaId, EstadoVisita estado, string clave)
        {
            Resultado<bool> r;
            try { r = await visitas.CambiarEstado(propio, visitaId, estado); }
            catch { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            cambiando.Remove(clave);
            if (!r.Ok) registrar?.Invoke($"PriceMap: no se pudo cambiar el estado de la visita ({r.Error}).");
        }

        // Al salir de una cuenta (cerrar sesión, borrarla o cambiar de cuenta): sus notificaciones que aún pueden saltar
        void CancelarDe(string anterior)
        {
            if (notificaciones != null)
            {
                var ids = new HashSet<string>(programadas.Where(p => p.uid == anterior).Select(p => p.id));
                // Las vistas abiertas en esta sesión: al borrar la cuenta, la escucha ya no las tiene cuando cambia la sesión
                ids.UnionWith(vistasAbiertas);
                foreach (var id in ids) notificaciones.Cancelar(IdNotificacion(anterior, id));
                // Y las de ejecuciones anteriores que aún no se conocen (sin primera lectura): solo hay una cuenta en el móvil
                notificaciones.CancelarTodas();
            }
            programadas.RemoveAll(p => p.uid == anterior);
            vistasAbiertas.Clear();
        }

        /// <summary>Id de la notificación de una visita: de la cuenta y de la visita (dos cuentas en el mismo móvil).</summary>
        public static string IdNotificacion(string uid, string visitaId) => "visita:" + uid + "/" + visitaId;

        /// <summary>Datos que lleva la notificación: la cuenta y la visita.</summary>
        public static string Datos(string uid, string visitaId) =>
            "visita|" + Uri.EscapeDataString(uid) + "|" + Uri.EscapeDataString(visitaId);

        static (string uid, string visitaId) Partir(string datos)
        {
            var partes = (datos ?? "").Split('|');
            if (partes.Length != 3 || partes[0] != "visita") return (null, null);
            return (Uri.UnescapeDataString(partes[1]), Uri.UnescapeDataString(partes[2]));
        }

        // Documento de la escucha → visita; false si le falta lo imprescindible
        bool LeerVisita(DocumentoConId d, DateTime ahora, out Visita visita)
        {
            visita = null;
            var c = d.Documento?.Campos;
            if (c == null || !(c.TryGetValue("lugarId", out var l) && l is string lugarId)) return false;
            if (!(c.TryGetValue("estado", out var e) && e is string textoEstado && Visita.Leer(textoEstado, out var estado))) return false;
            // Sin conexión la hora del servidor aún no ha llegado: la local de cuando se decidió crearla (o la de ahora)
            DateTime creado = c.TryGetValue("creado", out var cr) && cr is DateTime fecha ? fecha
                : creadasAqui.TryGetValue(d.Id, out var local) ? local : ahora;
            bool aporte = c.TryGetValue("aporteHecho", out var a) && a is bool b && b;
            int corte = d.Id.LastIndexOf('_');
            visita = new Visita(lugarId, corte >= 0 ? d.Id.Substring(corte + 1) : "", creado, estado, aporte, c.TryGetValue("aporteId", out var aid) ? aid as string : null);
            return true;
        }

        public void Dispose()
        {
            cerrado = true;
            navegacion.RutaIniciada -= Empezar;
            navegacion.TiempoRestanteCambiado -= Evaluar;
            navegacion.RutaTerminada -= Terminar;
            navegacion.HaLlegado -= AlLlegar;
            cuentas.SesionCambiada -= Seguir;
            if (cuentas.Visitas == this) cuentas.Visitas = null;
            escucha?.Dispose(); escucha = null; sesion++;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            cuentas.TipoCambiado -= AlCambiarCuenta;
            cuentas.BorradoCambiado -= AlBorrar;
            cuentas.CuentaBorrada -= LimpiarPendientes;
        }
    }
}
