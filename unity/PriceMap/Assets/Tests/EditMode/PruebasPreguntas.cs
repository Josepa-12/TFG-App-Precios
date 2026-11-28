using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Adaptadores.Sistema;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.3, parte 1: la pregunta llega una hora después (lógica). Una prueba por fila de la matriz.</summary>
    public class PruebasPreguntas
    {
        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }
        sealed class Gps : IUbicacion
        {
            public EstadoUbicacion Estado => EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; private set; } = Punto(0);
            public float? Rumbo => null;
            public bool PuedePedirPermiso => true;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() { }
            public bool RutaActiva => false;
            public bool RutaSoloPrimerPlano => false;
            public Resultado<bool> IniciarRuta(string texto) => Resultado<bool>.Exito(false);
            public void ActualizarNotificacion(string texto) { }
            public void TerminarRuta() { }
        }
        sealed class Rutas : IRutas
        {
            public Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo, CancellationToken ct) =>
                Task.FromResult(Resultado<Ruta>.Exito(new Ruta(new[] { origen, destino }, 600, 120, null)));
        }
        sealed class Avisos : INotificaciones
        {
            public EstadoNotificaciones Estado { get; set; } = EstadoNotificaciones.Concedido;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public readonly List<(string id, string titulo, string texto, DateTime cuando, string datos)> Programadas =
                new List<(string, string, string, DateTime, string)>();
            public readonly List<string> Canceladas = new List<string>();
            public string Abierta;
            public void Programar(string id, string titulo, string texto, DateTime cuando, string datos) =>
                Programadas.Add((id, titulo, texto, cuando, datos));
            public void Cancelar(string id) => Canceladas.Add(id);
            public int Todas;
            public void CancelarTodas() => Todas++;
            public string TomarAbierta() { var d = Abierta; Abierta = null; return d; }
        }

        // Sobre el almacén en memoria: la escucha puede esperar (sin primera lectura) y Crear puede contestar otra cosa
        sealed class PuertoControlado : IVisitas
        {
            readonly VisitasAlmacen interior;
            public bool Retener;
            public readonly List<(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso)> Retenidas =
                new List<(string, Action<Resultado<IReadOnlyList<DocumentoConId>>>)>();
            public Func<Resultado<bool>> RespuestaCrear;
            public PuertoControlado(IAlmacen almacen) { interior = new VisitasAlmacen(almacen); }
            public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso)
            {
                if (!Retener) return interior.Escuchar(uid, aviso);
                Retenidas.Add((uid, aviso));
                return new Nada();
            }
            public void Soltar() { var r = Retenidas.ToList(); Retenidas.Clear(); Retener = false; foreach (var (u, a) in r) interior.Escuchar(u, a); }
            public Task<Resultado<bool>> Crear(string uid, Visita visita) =>
                RespuestaCrear != null ? Task.FromResult(RespuestaCrear()) : interior.Crear(uid, visita);
            public Task<Resultado<bool>> CambiarEstado(string uid, string visitaId, EstadoVisita estado) =>
                interior.CambiarEstado(uid, visitaId, estado);
            sealed class Nada : IDisposable { public void Dispose() { } }
        }

        static Coordenada Punto(double metros) => new Coordenada(metros / 111194.9266, 0);
        static Lugar Clinica() => new Lugar("clinica-areas", "Clínica Areas", "Clínica", default, Punto(600));

        DateTime ahora;
        Preferencias prefs;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioNavegacion nav;
        ServicioVisitas servicio;
        Avisos avisos;
        int preguntas, cambiosPendientes;

        const string Uid = "falsa";
        string IdHoy => "clinica-areas_" + ahora.ToString("yyyyMMdd");
        string Ruta(string id) => "usuarios/" + Uid + "/visitas/" + id;

        [SetUp] public void Preparar()
        {
            // Los documentos que escribe el servicio llevan la hora real (HoraServidor en memoria): «ahora» parte de ella
            ahora = DateTime.UtcNow;
            preguntas = cambiosPendientes = 0;
            prefs = new Preferencias(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); avisos = new Avisos();
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "cliente" });
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            auth.Poner(CuentasFalsas.Ana);
            nav = new ServicioNavegacion(new ServicioUbicacion(new Gps(), prefs), new ServicioRutas(new Rutas(), null, Task.Delay),
                Task.Delay, () => ahora);
            Crear();
        }
        void Crear(IVisitas puerto = null)
        {
            servicio?.Dispose();
            servicio = new ServicioVisitas(nav, cuentas, puerto ?? new VisitasAlmacen(almacen), prefs, () => ahora, avisos,
                lugar => "¿Qué tal en " + lugar + "?", () => "Cuéntanos cuánto pagaste y gana monedas.");
            servicio.PreguntaCambiada += () => preguntas++;
            servicio.PendientesCambiadas += () => cambiosPendientes++;
        }
        [TearDown] public void Cerrar() { servicio.Dispose(); nav.Terminar(); }

        void Empezar(double segundos) =>
            nav.Empezar(new Ruta(new[] { Punto(0), Punto(600) }, 600, segundos, null), Punto(600), "Destino", ModoViaje.APie, Clinica());

        void Poner(string id, DateTime creado, string estado = "nueva", bool aporte = false, string uid = Uid) =>
            almacen.Poner("usuarios/" + uid + "/visitas/" + id, new Dictionary<string, object>
            {
                ["lugarId"] = id.Substring(0, id.LastIndexOf('_')), ["creado"] = creado,
                ["aporteHecho"] = aporte, ["estado"] = estado,
            });
        object Estado(string id) => almacen.Leer(Ruta(id)).Result.Valor.Campos["estado"];
        int EscriturasDe(string id) => almacen.Escrituras.Count(e => e.ruta == Ruta(id));
        void Tocar(string id, string uid = Uid) { avisos.Abierta = ServicioVisitas.Datos(uid, id); servicio.Revisar(); }

        // ── Filas de la matriz ──

        [Test] public void VisitaCreada_ProgramaA1hConIdYLugar()
        {
            Empezar(180);
            var p = avisos.Programadas.Single();
            Assert.AreEqual(ServicioVisitas.IdNotificacion(Uid, IdHoy), p.id);
            Assert.AreEqual("¿Qué tal en Clínica Areas?", p.titulo);
            Assert.AreEqual("Cuéntanos cuánto pagaste y gana monedas.", p.texto);
            Assert.AreEqual(ahora.AddHours(1), p.cuando);
            Assert.AreEqual(ServicioVisitas.Datos(Uid, IdHoy), p.datos);
            Assert.AreEqual("nueva", Estado(IdHoy));
        }

        [Test] public void Denegadas_SinProgramar_VisitaPendiente()
        {
            avisos.Estado = EstadoNotificaciones.Denegado;
            Empezar(180);
            Assert.IsEmpty(avisos.Programadas);
            Assert.AreEqual("pendiente", Estado(IdHoy));
            Assert.AreEqual(IdHoy, servicio.Pendientes.Single().Id);
        }

        [Test] public void TocarConAppCerrada_AbreTrasSesionYLectura()
        {
            servicio.Dispose(); auth.Poner(null);
            Poner("clinica-areas_x", ahora.AddMinutes(-61));
            Crear();
            avisos.Abierta = ServicioVisitas.Datos(Uid, "clinica-areas_x");
            servicio.Revisar();                         // el Arranque, antes de que haya sesión
            Assert.IsNull(servicio.PreguntaAbierta);
            auth.Poner(CuentasFalsas.Ana);              // sesión, tipo y lectura de visitas
            Assert.AreEqual("clinica-areas_x", servicio.PreguntaAbierta?.Id);
            Assert.AreEqual(1, preguntas);
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, "clinica-areas_x"));
        }

        [Test] public void TocarConRutaEnCurso_PendienteSinAbrir()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            Empezar(600);                               // ruta lejos: no crea visita
            Assert.IsTrue(nav.Activa);
            Tocar("bar_x");
            Assert.IsNull(servicio.PreguntaAbierta);
            Assert.AreEqual("pendiente", Estado("bar_x"));
            Assert.AreEqual("bar_x", servicio.Pendientes.Single().Id);
        }

        [Test] public void TocarConOtraPreguntaAbierta_Pendiente()
        {
            Poner("bar_a", ahora.AddMinutes(-30));
            Poner("bar_b", ahora.AddMinutes(-20));
            Tocar("bar_a");
            Assert.AreEqual("bar_a", servicio.PreguntaAbierta.Id);
            Tocar("bar_b");
            Assert.AreEqual("bar_a", servicio.PreguntaAbierta.Id);
            Assert.AreEqual("pendiente", Estado("bar_b"));
            Assert.AreEqual("nueva", Estado("bar_a"));
        }

        [Test] public void SinTocar_AbrirA2h_PasaAPendiente()
        {
            Empezar(180); nav.Terminar();
            string id = IdHoy;
            Assert.IsEmpty(servicio.Pendientes);        // aún dentro de la hora
            ahora = ahora.AddHours(2);
            servicio.Revisar();
            Assert.AreEqual("pendiente", Estado(id));
            Assert.AreEqual(id, servicio.Pendientes.Single().Id);
            Assert.IsNull(servicio.PreguntaAbierta);    // nunca se abre sola
            Assert.AreEqual(2, EscriturasDe(id));       // creación y un único cambio de estado
        }

        [Test] public void Caducada_8dias_FueraDePendientes()
        {
            Poner("bar_vieja", ahora.AddDays(-8), "pendiente");
            Poner("bar_reciente", ahora.AddHours(-23), "pendiente");
            servicio.Revisar();
            CollectionAssert.AreEqual(new[] { "bar_reciente" }, servicio.Pendientes.Select(v => v.Id));
            Tocar("bar_vieja");
            Assert.IsNull(servicio.PreguntaAbierta);
        }

        [Test] public void MasTarde_PendienteCanceladaYCerrada()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            Tocar("bar_x");
            avisos.Canceladas.Clear();
            servicio.MasTarde();
            Assert.IsNull(servicio.PreguntaAbierta);
            Assert.AreEqual("pendiente", Estado("bar_x"));
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, "bar_x"));
            Assert.AreEqual(2, preguntas);
        }

        [Test] public void Ajena_OtraCuentaOInexistenteOConAporte_SeIgnora()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            Poner("bar_hecha", ahora.AddMinutes(-30), "respondida", aporte: true);
            Tocar("bar_x", "otra");
            Tocar("no-existe_20261118");
            Tocar("bar_hecha");
            avisos.Abierta = "basura"; servicio.Revisar();
            Assert.IsNull(servicio.PreguntaAbierta);
            Assert.AreEqual(0, preguntas);
            Assert.AreEqual("nueva", Estado("bar_x"));
            Assert.AreEqual(0, almacen.Escrituras.Count(e => e.ruta.Contains("/visitas/")));
        }

        [TestCase(false)] [TestCase(true)]
        public void NegocioOSinSesion_Nada(bool negocio)
        {
            servicio.Dispose(); auth.Poner(null);
            if (negocio) almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "negocio" });
            Poner("bar_x", ahora.AddHours(-2));
            Crear();
            if (negocio) auth.Poner(CuentasFalsas.Ana);
            Tocar("bar_x");
            Empezar(180);
            Assert.IsNull(servicio.PreguntaAbierta);
            Assert.IsEmpty(servicio.Pendientes);
            Assert.IsEmpty(avisos.Programadas);
            Assert.AreEqual("nueva", Estado("bar_x"));
        }

        [Test] public void CerrarSesion_CancelaSusNotificaciones()
        {
            Poner("bar_x", ahora.AddMinutes(-10));      // de otra ejecución
            Empezar(180); nav.Terminar();
            avisos.Canceladas.Clear();
            cuentas.CerrarSesion();
            CollectionAssert.IsSupersetOf(avisos.Canceladas, new[]
                { ServicioVisitas.IdNotificacion(Uid, IdHoy), ServicioVisitas.IdNotificacion(Uid, "bar_x") });
            Assert.IsNull(servicio.PreguntaAbierta); Assert.IsEmpty(servicio.Pendientes);
        }

        [Test] public async Task BorrarCuenta_CancelaSusNotificaciones()
        {
            Poner("bar_x", ahora.AddMinutes(-10));
            Empezar(180); nav.Terminar();
            await cuentas.BorrarCuenta(null);
            Assert.IsNull(auth.Usuario);
            CollectionAssert.IsSupersetOf(avisos.Canceladas, new[]
                { ServicioVisitas.IdNotificacion(Uid, IdHoy), ServicioVisitas.IdNotificacion(Uid, "bar_x") });
        }

        // ── API para la 4.3b y la 4.4 ──

        [Test] public void AbrirPendiente_YDescartar()
        {
            Poner("bar_x", ahora.AddHours(-3), "pendiente");
            Assert.IsTrue(servicio.AbrirPregunta("bar_x"));
            Assert.IsFalse(servicio.AbrirPregunta("bar_x"));            // ya hay una abierta
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, "bar_x"));
            Assert.IsTrue(servicio.Descartar());
            Assert.IsNull(servicio.PreguntaAbierta);
            Assert.AreEqual("descartada", Estado("bar_x"));
            Assert.IsEmpty(servicio.Pendientes);
            Assert.IsFalse(servicio.AbrirPregunta("bar_x"));
        }

        [Test] public void Respondida_CierraLaPreguntaYCancelaSuNotificacion()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            Tocar("bar_x"); avisos.Canceladas.Clear();
            Poner("bar_x", ahora.AddMinutes(-30), "respondida", aporte: true);   // la 4.4 la contesta
            Assert.IsNull(servicio.PreguntaAbierta);
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, "bar_x"));
        }

        [Test] public void SegundaRutaDelDia_NoReprogramaUnaQueYaExiste()
        {
            Poner(IdHoy, ahora.AddMinutes(-90), "respondida", aporte: true);
            Empezar(180);
            Assert.IsEmpty(avisos.Programadas);
        }

        [Test] public void PendienteTrasMorir_ConservaElEstadoInicial()
        {
            avisos.Estado = EstadoNotificaciones.Denegado;
            servicio.Dispose();
            prefs.Guardar(ServicioVisitas.ClavePendiente, Uid + "|clinica-areas|" + ahora.ToString("yyyyMMdd") + "|pendiente");
            Crear();
            Assert.AreEqual("pendiente", Estado(IdHoy));
            Assert.IsNull(prefs.Leer(ServicioVisitas.ClavePendiente));
        }

        // ── Arreglos de la revisión ──

        [Test] public void AntesDeLeer_ProgramaTrasLaPrimeraLectura()
        {
            var puerto = new PuertoControlado(almacen) { Retener = true };
            Crear(puerto);
            Empezar(180);
            Assert.IsEmpty(avisos.Programadas, "Sin haber leído las visitas no se sabe si ya existía.");
            puerto.Soltar();
            Assert.AreEqual(ServicioVisitas.IdNotificacion(Uid, IdHoy), avisos.Programadas.Single().id);
        }

        [Test] public void AntesDeLeer_YaContestada_NoSeProgramaAlLeer()
        {
            Poner(IdHoy, ahora.AddMinutes(-90), "respondida", aporte: true);
            var puerto = new PuertoControlado(almacen) { Retener = true };
            Crear(puerto);
            Empezar(180);
            puerto.Soltar();
            Assert.IsEmpty(avisos.Programadas);
        }

        [Test] public void YaExistiaContestada_CancelaLaRecienProgramada()
        {
            var puerto = new PuertoControlado(almacen) { RespuestaCrear = () => Resultado<bool>.Exito(false) };
            Crear(puerto);
            // La existente llega contestada (de otro móvil) justo después de programar
            puerto.RespuestaCrear = () =>
            {
                Poner(IdHoy, ahora.AddMinutes(-90), "respondida", aporte: true);
                return Resultado<bool>.Exito(false);
            };
            avisos.Canceladas.Clear();
            Empezar(180);
            Assert.AreEqual(1, avisos.Programadas.Count);
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, IdHoy));
        }

        [Test] public void YaExistiaNueva_ConservaLaProgramada()
        {
            var puerto = new PuertoControlado(almacen);
            Crear(puerto);
            puerto.RespuestaCrear = () => { Poner(IdHoy, ahora.AddMinutes(-10)); return Resultado<bool>.Exito(false); };
            Empezar(180);
            Assert.AreEqual(1, avisos.Programadas.Count);
            CollectionAssert.DoesNotContain(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, IdHoy));
        }

        [Test] public void Reprogramada_SeVuelveACancelarAlCerrarse()
        {
            Poner(IdHoy, ahora.AddMinutes(-90), "respondida", aporte: true);   // cancelada una vez
            almacen.Poner(Ruta(IdHoy), null);                                  // ya no está
            Empezar(180);                                                       // se programa otra vez
            Poner(IdHoy, ahora.AddMinutes(-90), "respondida", aporte: true);
            Assert.AreEqual(2, avisos.Canceladas.Count(c => c == ServicioVisitas.IdNotificacion(Uid, IdHoy)));
        }

        [Test] public void CreacionRechazada_CancelaLaNotificacion()
        {
            Crear(new PuertoControlado(almacen) { RespuestaCrear = () => Resultado<bool>.Fallo(ErroresServidor.SinPermiso) });
            Empezar(180);
            Assert.AreEqual(1, avisos.Programadas.Count);
            CollectionAssert.Contains(avisos.Canceladas, ServicioVisitas.IdNotificacion(Uid, IdHoy));
        }

        [Test] public void SinHoraDelServidor_SigueEnPendientesYSeAbre()
        {
            almacen.Poner(Ruta("bar_x"), new Dictionary<string, object>
                { ["lugarId"] = "bar", ["aporteHecho"] = false, ["estado"] = "pendiente" });   // sin «creado»
            servicio.Revisar();
            Assert.AreEqual("bar_x", servicio.Pendientes.Single().Id);
            Tocar("bar_x");
            Assert.AreEqual("bar_x", servicio.PreguntaAbierta?.Id);
        }

        [Test] public void CerrarSesionAntesDeLeer_CancelaTodas()
        {
            Crear(new PuertoControlado(almacen) { Retener = true });
            cuentas.CerrarSesion();
            Assert.AreEqual(1, avisos.Todas);
        }

        [Test] public void AppDelanteMasDeUnaHora_ComprobarPasaAPendienteYQuitaCaducadas()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            Poner("bar_y", ahora.AddHours(-167.5), "pendiente");
            servicio.Comprobar();
            CollectionAssert.AreEqual(new[] { "bar_y" }, servicio.Pendientes.Select(v => v.Id));
            ahora = ahora.AddMinutes(45);
            servicio.Comprobar();
            Assert.AreEqual("pendiente", Estado("bar_x"));
            CollectionAssert.AreEqual(new[] { "bar_x" }, servicio.Pendientes.Select(v => v.Id));
        }

        [Test] public void Arranque_ComprobarVisitasUnaVezPorMinuto()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            double siguiente = 0;
            Assert.IsTrue(PriceMap.Arranque.Arranque.ComprobarVisitas(cuentas, 10, ref siguiente));
            ahora = ahora.AddHours(1);
            Assert.IsFalse(PriceMap.Arranque.Arranque.ComprobarVisitas(cuentas, 69, ref siguiente));
            Assert.AreEqual("nueva", Estado("bar_x"));
            Assert.IsTrue(PriceMap.Arranque.Arranque.ComprobarVisitas(cuentas, 70, ref siguiente));
            Assert.AreEqual("pendiente", Estado("bar_x"));
            Assert.IsTrue(PriceMap.Arranque.Arranque.ComprobarVisitas(null, 200, ref siguiente));
        }

        [Test] public void Arranque_RevisarVisitasSoloDelanteYActivo()
        {
            Poner("bar_x", ahora.AddMinutes(-30));
            avisos.Abierta = ServicioVisitas.Datos(Uid, "bar_x");
            PriceMap.Arranque.Arranque.RevisarVisitas(cuentas, delante: false, activo: true);
            PriceMap.Arranque.Arranque.RevisarVisitas(cuentas, delante: true, activo: false);
            Assert.IsNotNull(avisos.Abierta, "Sin foco o con el Arranque inactivo no se lee.");
            Assert.IsNull(servicio.PreguntaAbierta);
            PriceMap.Arranque.Arranque.RevisarVisitas(cuentas, delante: true, activo: true);
            Assert.IsNull(avisos.Abierta);
            Assert.AreEqual("bar_x", servicio.PreguntaAbierta?.Id);
            Assert.DoesNotThrow(() => PriceMap.Arranque.Arranque.RevisarVisitas(null, delante: true, activo: true));
        }

        // ── Regla y adaptador ──

        [Test] public void Regla_PendienteYCaducidad()
        {
            var t0 = new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc);
            var nueva = new Visita("bar", "20261118", t0, EstadoVisita.Nueva, false);
            Assert.IsFalse(ReglaPreguntas.EsPendiente(nueva, t0.AddMinutes(59)));
            Assert.IsTrue(ReglaPreguntas.EsPendiente(nueva, t0.AddMinutes(60)));
            Assert.IsTrue(ReglaPreguntas.PasaAPendiente(nueva, t0.AddMinutes(60)));
            Assert.IsFalse(ReglaPreguntas.EsPendiente(nueva, t0.AddHours(168)));
            var conAporte = new Visita("bar", "20261118", t0, EstadoVisita.Pendiente, true);
            Assert.IsFalse(ReglaPreguntas.EsPendiente(conAporte, t0.AddHours(2)));
            Assert.AreEqual(t0.AddHours(1), ReglaPreguntas.Aviso(t0));
        }

        [Test] public void IdNumerico_EstableYPositivo()
        {
            Assert.AreEqual(440920331, NotificacionesAndroid.IdNumerico("abc")); // FNV-1a de 32 bits
            Assert.AreEqual(NotificacionesAndroid.IdNumerico("visita:u/bar_20261118"), NotificacionesAndroid.IdNumerico("visita:u/bar_20261118"));
            Assert.AreNotEqual(NotificacionesAndroid.IdNumerico("visita:u/bar_20261118"), NotificacionesAndroid.IdNumerico("visita:u/bar_20261119"));
            Assert.Greater(NotificacionesAndroid.IdNumerico("visita:u/bar_20261118"), 0);
        }

        [Test] public async Task Almacen_CambiarEstado_SoloElEstado()
        {
            Poner("bar_x", ahora);
            var r = await new VisitasAlmacen(almacen).CambiarEstado(Uid, "bar_x", EstadoVisita.Descartada);
            Assert.IsTrue(r.Ok);
            CollectionAssert.AreEqual(new[] { "estado" }, almacen.Escrituras.Last().campos.Keys);
            Assert.AreEqual("descartada", Estado("bar_x"));
        }
    }
}
