using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;

namespace PriceMap.Tests.EditMode
{
    public class PruebasVisitas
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
            public event Action Cambiado;
            public void Mover(double metros, double este = 0) { Posicion = Punto(metros, este); Cambiado?.Invoke(); }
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
            public int Pedidas;
            public Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo, CancellationToken ct)
            { Pedidas++; return Task.FromResult(Resultado<Ruta>.Exito(new Ruta(new[] { origen, destino }, 600, 120, null))); }
        }
        sealed class PuertoPendiente : IVisitas
        {
            public readonly List<Action<Resultado<IReadOnlyList<DocumentoConId>>>> Avisos = new List<Action<Resultado<IReadOnlyList<DocumentoConId>>>>();
            public int Cerradas;
            sealed class Escucha : IDisposable
            {
                readonly Action cerrar;
                public Escucha(Action cerrar) { this.cerrar = cerrar; }
                public void Dispose() => cerrar();
            }
            public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso)
            { Avisos.Add(aviso); return new Escucha(() => Cerradas++); }
            public int Intentos;
            public readonly TaskCompletionSource<Resultado<bool>> Respuesta = new TaskCompletionSource<Resultado<bool>>();
            public Task<Resultado<bool>> Crear(string uid, Visita visita) { Intentos++; return Respuesta.Task; }
        }
        static Coordenada Punto(double metros, double este = 0) => new Coordenada(metros / 111194.9266, este / 111194.9266);
        static Lugar Lugar(bool publico = false) => new Lugar("clinica-areas", "Clínica Areas", "Clínica", default, Punto(600), publico: publico);
        DateTime ahora;
        Preferencias prefs;
        Gps gps;
        Rutas rutas;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioNavegacion nav;
        ServicioVisitas servicio;
        int eventos;
        string RutaVisita => "usuarios/falsa/visitas/clinica-areas_20261118";
        [SetUp] public void Preparar()
        {
            eventos = 0;
            ahora = new DateTime(2026, 11, 18, 23, 30, 0, DateTimeKind.Utc);
            prefs = new Preferencias(); gps = new Gps(); rutas = new Rutas(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            auth.Poner(CuentasFalsas.Ana);
            nav = new ServicioNavegacion(new ServicioUbicacion(gps, prefs), new ServicioRutas(rutas, null, Task.Delay), Task.Delay, () => ahora);
            ConPuerto(new VisitasAlmacen(almacen));
        }
        void ConPuerto(IVisitas puerto)
        {
            servicio?.Dispose();
            servicio = new ServicioVisitas(nav, cuentas, puerto, prefs, () => ahora);
            servicio.VisitaCreada += _ => eventos++;
        }
        [TearDown] public void Cerrar() { servicio.Dispose(); nav.Terminar(); }
        void Empezar(double segundos = 600, Lugar lugar = null, bool libre = false) =>
            nav.Empezar(new Ruta(new[] { Punto(0), Punto(600) }, 600, segundos, null), Punto(600), "Destino", ModoViaje.APie, libre ? null : lugar ?? Lugar());
        int Escritas => almacen.Escrituras.Count(e => e.ruta.Contains("/visitas/"));

        [Test] public void Acercarse_301A299_CreaUnaConCamposExactos()
        {
            Empezar(); gps.Mover(299); Assert.AreEqual(0, Escritas);
            gps.Mover(301); Assert.AreEqual(1, Escritas); Assert.AreEqual(1, eventos);
            var e = almacen.Escrituras.Single(); Assert.AreEqual(RutaVisita, e.ruta);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "creado", "aporteHecho", "estado" }, e.campos.Keys);
            Assert.AreSame(HoraServidor.Ahora, e.campos["creado"]); Assert.AreEqual(false, e.campos["aporteHecho"]);
            Assert.AreEqual("nueva", e.campos["estado"]);
        }
        [Test] public void SigueBajando_NoRepite() { Empezar(); gps.Mover(301); gps.Mover(480); Assert.AreEqual(1, Escritas); }
        [Test] public void TerminarA200_ConservaVisita() { Empezar(); gps.Mover(400); nav.Terminar(); Assert.IsTrue(almacen.Leer(RutaVisita).Result.Valor.Existe); }
        [Test] public void TerminarA400_NoCrea() { Empezar(); gps.Mover(200); nav.Terminar(); Assert.AreEqual(0, Escritas); }
        [Test] public void PuntoLibre_NoCrea() { Empezar(180, libre: true); Assert.AreEqual(0, Escritas); }
        [Test] public void Publico_NoCrea() { Empezar(180, Lugar(true)); Assert.AreEqual(0, Escritas); }
        [Test] public void Negocio_NoCrea() { auth.Poner(null); almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "negocio" }); auth.Poner(CuentasFalsas.Ana); Empezar(180); Assert.AreEqual(0, Escritas); }
        [Test] public void SinCuenta_NoCrea() { auth.Poner(null); Empezar(180); Assert.AreEqual(0, Escritas); }
        [Test] public void SegundaRuta_NoPisaVisitaConsumida()
        {
            Empezar(180); nav.Terminar();
            almacen.Poner(RutaVisita, new Dictionary<string, object> { ["aporteHecho"] = true, ["estado"] = "respondida" });
            Empezar(180); Assert.AreEqual(1, Escritas); Assert.AreEqual(1, eventos);
            Assert.AreEqual(true, almacen.Leer(RutaVisita).Result.Valor.Campos["aporteHecho"]);
        }
        [Test] public void ProcesoMuere_ReintentaPendienteAlArrancar()
        {
            ConPuerto(new PuertoPendiente()); Empezar(180); servicio.Dispose(); nav.Terminar();
            ConPuerto(new VisitasAlmacen(almacen)); Assert.AreEqual(1, Escritas); Assert.IsNull(prefs.Leer(ServicioVisitas.ClavePendiente));
        }
        [Test] public void EmpezarA180_CreaInclusoSinConceptos() { Empezar(180); Assert.AreEqual(1, Escritas); }
        [Test] public void SaltoGpsHastaLaLlegada_CreaVisita() { Empezar(); gps.Mover(600); Assert.IsTrue(nav.Llegado); Assert.AreEqual(1, Escritas); }
        [Test] public void FechaUTC_2330_NoPasaAlDiaLocal() { Empezar(180); Assert.AreEqual(RutaVisita, almacen.Escrituras.Single().ruta); }
        [Test] public void Recalculo_NoCreaOtra()
        {
            Empezar(180); gps.Mover(100, 100); ahora = ahora.AddSeconds(6); gps.Mover(101, 100);
            Assert.AreEqual(1, rutas.Pedidas); Assert.AreEqual(1, Escritas); Assert.AreEqual("clinica-areas", nav.LugarDestino.Id);
        }
        [Test] public async Task Pendiente_SeBorraSoloAlConfirmar()
        {
            var puerto = new PuertoPendiente(); ConPuerto(puerto); Empezar(180);
            Assert.IsNotNull(prefs.Leer(ServicioVisitas.ClavePendiente)); Assert.AreEqual(0, eventos);
            puerto.Respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.IsNull(prefs.Leer(ServicioVisitas.ClavePendiente)); Assert.AreEqual(1, eventos);
        }
        [TestCase(ErroresServidor.SinConexion, false)]
        [TestCase(ErroresServidor.SinPermiso, true)]
        public async Task Pendiente_FalloTransitorioORechazo(string error, bool borrado)
        {
            var puerto = new PuertoPendiente(); ConPuerto(puerto); Empezar(180);
            puerto.Respuesta.SetResult(Resultado<bool>.Fallo(error)); await Task.Yield();
            Assert.AreEqual(borrado, prefs.Leer(ServicioVisitas.ClavePendiente) == null); Assert.AreEqual(0, eventos);
        }
        [Test] public void Pendiente_OtroUid_NoReintenta()
        {
            ConPuerto(new PuertoPendiente()); Empezar(180); nav.Terminar(); auth.Poner(null);
            var puerto = new PuertoPendiente(); ConPuerto(puerto);
            auth.Poner(new UsuarioCuenta("otra", "Otra", "otra@example.com"));
            Assert.AreEqual(0, puerto.Intentos); Assert.IsNotNull(prefs.Leer(ServicioVisitas.ClavePendiente));
        }
        [TestCase(300, true)] [TestCase(301, false)] [TestCase(double.NaN, false)] [TestCase(-1, false)]
        public void Regla_Limite(double segundos, bool esperado) => Assert.AreEqual(esperado, ReglaVisita.PuedeCrear(Lugar(), true, segundos, false));

        [Test] public async Task Borrando_NoCreaNiReintenta()
        {
            var confirmacion = new TaskCompletionSource<Resultado<bool>>();
            auth.ResponderConfirmar = (_, __) => confirmacion.Task;
            var borrado = cuentas.BorrarCuenta(null);
            Assert.IsTrue(cuentas.Borrando);
            Empezar(180); Assert.AreEqual(0, Escritas);
            Assert.IsNull(prefs.Leer(ServicioVisitas.ClavePendiente));
            confirmacion.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); await borrado;
        }
        [Test] public void VariasRutasSinConexion_ConservanTodosLosPendientes()
        {
            ConPuerto(new PuertoPendiente()); Empezar(180); nav.Terminar();
            Empezar(180, new Lugar("bar-pepe", "Bar Pepe", "Bar", default, Punto(600)));
            Assert.AreEqual(2, prefs.Leer(ServicioVisitas.ClavePendiente).Split('\n').Length);
            nav.Terminar(); ConPuerto(new VisitasAlmacen(almacen));
            Assert.AreEqual(2, Escritas); Assert.IsNull(prefs.Leer(ServicioVisitas.ClavePendiente));
        }

        [Test] public async Task BorrarCuenta_FavoritoUsuarioVisitasYAuth_EnOrden()
        {
            almacen.Poner("usuarios/falsa/favoritos/bar", new Dictionary<string, object>());
            almacen.Poner(RutaVisita, new Dictionary<string, object>());
            almacen.Poner(RutaVisita + "2", new Dictionary<string, object>());
            using var favoritos = new ServicioFavoritos(almacen, cuentas);
            var orden = new List<string>();
            almacen.ResponderBorrar = ruta => { orden.Add(ruta); return Task.FromResult(Resultado<bool>.Exito(true)); };
            auth.ResponderBorrar = _ => { orden.Add("Auth"); return Task.FromResult(Resultado<bool>.Exito(true)); };
            await cuentas.BorrarCuenta(null);
            CollectionAssert.AreEqual(new[] { "usuarios/falsa/favoritos/bar", "usuarios/falsa", RutaVisita, RutaVisita + "2", "Auth" }, orden);
            Assert.IsNull(cuentas.ErrorBorrado);
        }

        [TestCase("cliente")] [TestCase("negocio")]
        public async Task BorrarCuenta_SinVisitas_BorraComoAntes(string tipo)
        {
            auth.Poner(null);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            auth.Poner(CuentasFalsas.Ana);
            await cuentas.BorrarCuenta(null);
            CollectionAssert.AreEqual(new[] { "usuarios/falsa" }, almacen.Borrados);
            Assert.IsNull(auth.Usuario); Assert.IsNull(cuentas.ErrorBorrado);
        }

        [TestCase(false)] [TestCase(true)]
        public async Task BorrarCuenta_LecturaFallaONoLlega_NoBorraNada(bool plazo)
        {
            servicio.Dispose();
            var vence = new TaskCompletionSource<bool>();
            cuentas = new ServicioCuentas(auth, null, prefs, (_, __) => vence.Task, almacen);
            var puerto = new PuertoPendiente(); ConPuerto(puerto);
            using var favoritos = new ServicioFavoritos(almacen, cuentas);
            almacen.Poner("usuarios/falsa/favoritos/bar", new Dictionary<string, object>());
            var borrar = cuentas.BorrarCuenta(null);
            Assert.IsFalse(borrar.IsCompleted); Assert.IsEmpty(almacen.Borrados);
            if (plazo) vence.SetResult(true);
            else puerto.Avisos[0](Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.SinConexion));
            await borrar;
            Assert.IsEmpty(almacen.Borrados); Assert.IsNotNull(auth.Usuario);
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
        }

        [Test] public async Task BorrarCuenta_VisitaSinConexion_RestauraYReintentaConUsuarioPrimero()
        {
            almacen.Poner(RutaVisita, new Dictionary<string, object>());
            almacen.ResponderBorrar = ruta => Task.FromResult(ruta == RutaVisita
                ? Resultado<bool>.Fallo(ErroresServidor.SinConexion) : Resultado<bool>.Exito(true));
            await cuentas.BorrarCuenta(null);
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.IsNotNull(auth.Usuario);
            Assert.AreEqual("cliente", (await almacen.Leer("usuarios/falsa")).Valor.Campos["tipo"]);
            almacen.ResponderBorrar = ruta =>
            {
                if (ruta == RutaVisita) Assert.IsFalse(almacen.Leer("usuarios/falsa").Result.Valor.Existe);
                return Task.FromResult(Resultado<bool>.Exito(true));
            };
            await cuentas.BorrarCuenta(null);
            CollectionAssert.AreEqual(new[] { "usuarios/falsa", "usuarios/falsa", RutaVisita }, almacen.Borrados);
            Assert.IsNull(auth.Usuario); Assert.IsNull(cuentas.ErrorBorrado);
        }

        [Test] public async Task BorrarCuenta_SinTipoMientrasBorra_NoAbreEleccion()
        {
            auth.Poner(null);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object>());
            var confirmar = new TaskCompletionSource<Resultado<bool>>();
            auth.ResponderConfirmar = (_, __) => confirmar.Task;
            // La copia local aún no conoce el tipo; el aviso del servidor llega borrando.
            var diferido = new TipoDiferido(almacen);
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, diferido);
            auth.Poner(CuentasFalsas.Ana);
            ConPuerto(new VisitasAlmacen(almacen));
            var borrar = cuentas.BorrarCuenta(null);
            diferido.Aviso(Resultado<Documento>.Exito(new Documento(false, null, false)));
            Assert.IsFalse(cuentas.Eligiendo);
            confirmar.SetResult(Resultado<bool>.Exito(true)); await borrar;
            Assert.IsFalse(cuentas.Eligiendo);
        }

        [Test] public async Task Escucha_CambiaSesion_IgnoraAvisoAnteriorYBorraSoloLaActual()
        {
            var puerto = new PuertoPendiente(); ConPuerto(puerto);
            var anterior = servicio.EsperarLectura();
            auth.Poner(new UsuarioCuenta("otra", "Otra", "otra@example.com"));
            Assert.IsFalse((await anterior).Ok); Assert.AreEqual(1, puerto.Cerradas);
            puerto.Avisos[0](Resultado<IReadOnlyList<DocumentoConId>>.Exito(new[] { new DocumentoConId("vieja", new Documento(false, null, false)) }));
            Assert.IsEmpty(servicio.Documentos); Assert.IsFalse(servicio.EsperarLectura().IsCompleted);
            puerto.Avisos[1](Resultado<IReadOnlyList<DocumentoConId>>.Exito(new[] { new DocumentoConId("actual", new Documento(false, null, false)) }));
            await cuentas.BorrarCuenta("clave");
            CollectionAssert.AreEqual(new[] { "usuarios/otra", "usuarios/otra/visitas/actual" }, almacen.Borrados);
        }

        [Test] public void DocumentosDe_VisitasDespuesDelUsuario()
        {
            CollectionAssert.AreEqual(new[] { "usuarios/u/favoritos/f", "usuarios/u", "usuarios/u/visitas/v" },
                ServicioCuentas.DocumentosDe("u", new[] { "f" }, new[] { "v" }));
        }
        [Test] public async Task BorrarCuenta_CambiaSesionAMitad_DejaDeBorrarYRestaura()
        {
            almacen.Poner(RutaVisita, new Dictionary<string, object>());
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderBorrar = _ => respuesta.Task;
            var borrar = cuentas.BorrarCuenta(null);
            auth.Poner(new UsuarioCuenta("otra", "Otra", "otra@example.com"));
            respuesta.SetResult(Resultado<bool>.Exito(true));
            await borrar;
            CollectionAssert.AreEqual(new[] { "usuarios/falsa" }, almacen.Borrados);
            Assert.AreEqual("cliente", (await almacen.Leer("usuarios/falsa")).Valor.Campos["tipo"]);
            Assert.AreEqual(0, auth.Borradas); Assert.IsNull(cuentas.ErrorBorrado);
        }

        [TestCase(false)] [TestCase(true)]
        public async Task BorrarCuenta_VisitaFallaSinPermisoOExcepcion_Restaura(bool excepcion)
        {
            almacen.Poner(RutaVisita, new Dictionary<string, object>());
            almacen.ResponderBorrar = ruta => ruta != RutaVisita ? Task.FromResult(Resultado<bool>.Exito(true))
                : excepcion ? Task.FromException<Resultado<bool>>(new InvalidOperationException())
                : Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            await cuentas.BorrarCuenta(null);
            Assert.AreEqual("cliente", (await almacen.Leer("usuarios/falsa")).Valor.Campos["tipo"]);
            Assert.AreEqual(0, auth.Borradas); Assert.IsNotNull(cuentas.ErrorBorrado);
        }

        [Test] public async Task BorrarCuenta_CambiaSesionEsperandoVisitas_CancelaSinError()
        {
            ConPuerto(new PuertoPendiente());
            var borrar = cuentas.BorrarCuenta(null);
            auth.Poner(null);
            await borrar;
            Assert.IsEmpty(almacen.Borrados); Assert.IsNull(cuentas.ErrorBorrado);
            Assert.AreEqual(0, cuentas.FallosBorrado);
        }

        [Test] public async Task BorrarCuenta_LimpiaSoloPendientesDelUidBorrado()
        {
            var puerto = new PuertoPendiente(); ConPuerto(puerto); Empezar(180);
            const string otro = "otra|bar|20261118";
            prefs.Guardar(ServicioVisitas.ClavePendiente, prefs.Leer(ServicioVisitas.ClavePendiente) + "\n" + otro);
            puerto.Avisos[0](Resultado<IReadOnlyList<DocumentoConId>>.Exito(Array.Empty<DocumentoConId>()));
            await cuentas.BorrarCuenta(null);
            Assert.IsNull(auth.Usuario);
            Assert.AreEqual(otro, prefs.Leer(ServicioVisitas.ClavePendiente));
            puerto.Respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual(otro, prefs.Leer(ServicioVisitas.ClavePendiente));
        }

        [TestCase(false)] [TestCase(true)]
        public void RutaCercana_AlLlegarSesionOTipo_CreaSinEsperarOtroMinuto(bool llegaTipo)
        {
            auth.Poner(null);
            if (llegaTipo) almacen.Poner("usuarios/falsa", null);
            if (llegaTipo) auth.Poner(CuentasFalsas.Ana);
            Empezar(180); Assert.AreEqual(0, Escritas);
            if (llegaTipo) cuentas.Elegir(TipoCuenta.Cliente);
            else auth.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(1, Escritas);
        }

        [TestCase(false)] [TestCase(true)]
        public async Task Almacen_CopiaLocalOLecturaFallida_NoConfirmaNiQuitaPendiente(bool falla)
        {
            var copia = new TipoDiferido(almacen) { Lectura = falla
                ? Resultado<Documento>.Fallo(ErroresServidor.NoDisponible)
                : Resultado<Documento>.Exito(new Documento(true, null, true)) };
            var puerto = new VisitasAlmacen(copia);
            var r = await puerto.Crear("falsa", new Visita(Lugar().Id, ahora));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(falla ? ErroresServidor.NoDisponible : ErroresServidor.SinConexion, r.Error);
            ConPuerto(puerto); Empezar(180);
            Assert.IsNotNull(prefs.Leer(ServicioVisitas.ClavePendiente));
            Assert.AreEqual(0, Escritas); Assert.AreEqual(0, eventos);
        }

        sealed class TipoDiferido : IAlmacen
        {
            readonly IAlmacen interior;
            public Action<Resultado<Documento>> Aviso;
            public Resultado<Documento>? Lectura;
            public TipoDiferido(IAlmacen interior) { this.interior = interior; }
            public IDisposable Escuchar(string ruta, Action<Resultado<Documento>> aviso)
            { Aviso = aviso; return interior.Escuchar(ruta, _ => { }); }
            public Task<Resultado<Documento>> Leer(string ruta) => Lectura.HasValue ? Task.FromResult(Lectura.Value) : interior.Leer(ruta);
            public IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso) => interior.EscucharColeccion(ruta, aviso);
            public Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos) => interior.Escribir(ruta, campos);
            public Task<Resultado<bool>> Borrar(string ruta) => interior.Borrar(ruta);
            public Task<Resultado<bool>> OlvidarCopia() => interior.OlvidarCopia();
        }
    }
}
