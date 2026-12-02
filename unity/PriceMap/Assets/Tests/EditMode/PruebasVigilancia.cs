using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 7.3: «Avísame si cambia». Huella del precio (Dominio), servicio con el almacén en memoria y el reloj
    /// controlado (activar, tope, comprobar, frecuencia, sin conexión, sin permiso, notificación tocada) y borrado de la cuenta.
    /// Las reglas de Firestore, en firebase/pruebas/vigilados.test.js.
    /// </summary>
    public class PruebasVigilancia
    {
        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        sealed class Notificaciones : INotificaciones
        {
            public EstadoNotificaciones Permiso = EstadoNotificaciones.Concedido;
            public readonly List<(string id, string titulo, string texto, string datos)> Mostradas = new List<(string, string, string, string)>();
            public readonly List<string> Canceladas = new List<string>();
            public string Abierta;
            public EstadoNotificaciones Estado => Permiso;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public void Mostrar(string id, string titulo, string texto, string datos) => Mostradas.Add((id, titulo, texto, datos));
            public void Cancelar(string id) => Canceladas.Add(id);
            public string TomarAbierta() { var a = Abierta; Abierta = null; return a; }
        }

        sealed class Repositorio : IRepositorioLugares
        {
            readonly IReadOnlyList<Lugar> lugares;
            public Repositorio(params Lugar[] lugares) { this.lugares = lugares; }
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(lugares);
        }

        const string Uid = "falsa";
        DateTime ahora;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioLugares lugares;
        ServicioAportesLugares aportes;
        ServicioVigilancia servicio;
        Notificaciones notificaciones;
        int siguiente;
        readonly List<string> abiertos = new List<string>();
        readonly List<IReadOnlyList<CambioPrecio>> sinPermiso = new List<IReadOnlyList<CambioPrecio>>();
        int limites;

        static Lugar Clinica() => new Lugar("clinica", "Clínica Areas", "Clínica privada", Plantilla.ServicioLocal, new Coordenada(36.78, -6.35),
            conceptos: new[]
            {
                new Concepto("fisio-sesion", "Fisioterapia", "Sesión", "sesión",
                    new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Desde(4000), "https://x", new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc)))),
            });

        static Lugar Barberia() => new Lugar("barberia", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, new Coordenada(36.76, -6.36),
            conceptos: new[] { new Concepto("corte", "Cortes", "Corte", "corte", new FuentesPrecio(Plantilla.ServicioLocal)) });

        [SetUp]
        public void Preparar()
        {
            ahora = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); notificaciones = new Notificaciones();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), Task.Delay, almacen);
            lugares = new ServicioLugares(new Repositorio(Clinica(), Barberia()));
            Assert.IsTrue(lugares.Cargar().Ok);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, null, () => "Gasto", () => "persona", () => ahora);
            abiertos.Clear(); sinPermiso.Clear(); limites = 0;
        }

        [TearDown] public void Cerrar() { servicio?.Dispose(); servicio = null; }

        void Iniciar(string tipo = "cliente", bool conSesion = true)
        {
            if (conSesion)
            {
                almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = tipo });
                auth.Poner(CuentasFalsas.Ana);
            }
            servicio = new ServicioVigilancia(cuentas, new VigiladosFirestore(almacen), lugares, aportes, notificaciones, () => ahora,
                n => "Cambió el precio en " + n, n => n + " ya tiene precio", () => "Toca");
            servicio.AbrirLugar += abiertos.Add;
            servicio.CambiosSinPermiso += sinPermiso.Add;
            servicio.LimiteAlcanzado += () => limites++;
        }

        // Aporte público fijo tal como lo escribe AportesFirestore (sin autor)
        void Fijo(string lugar, string concepto, int cent, int diasAtras = 1) =>
            almacen.Poner("lugares/" + lugar + "/aportes/a" + (siguiente++), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["creado"] = ahora.AddDays(-diasAtras),
            });

        void TresAportes(string lugar, string concepto, int cent) { for (int i = 0; i < 3; i++) Fijo(lugar, concepto, cent); }

        void Escuchar(params string[] ids) => aportes.Actualizar(null, () => ids, 0);

        string Ruta(string id) => "usuarios/" + Uid + "/vigilados/" + id;

        // ── Huella (Dominio) ──

        [Test] public void Huella_SinPrecio_EsVacia()
        {
            Assert.AreEqual("", HuellaPrecio.De(Barberia(), ahora));
            Assert.AreEqual("", HuellaPrecio.De(null, ahora));
            Assert.AreEqual("", HuellaPrecio.De(new Lugar("hospital", "Hospital", "Hospital", Plantilla.ServicioLocal, new Coordenada(36.7, -6.3), publico: true), ahora));
        }

        [Test] public void Huella_ConPrecio_LlevaIdFormaYCentimos()
        {
            var h = HuellaPrecio.De(Clinica(), ahora);
            StringAssert.Contains("fisio-sesion", h);
            StringAssert.Contains("4000", h);
            Assert.AreEqual(h, HuellaPrecio.De(Clinica(), ahora), "Estable.");
        }

        [Test] public void Huella_SoloCambiaLaFrescura_EsLaMisma()
        {
            Assert.AreEqual(HuellaPrecio.De(Clinica(), ahora), HuellaPrecio.De(Clinica(), ahora.AddDays(120)));
        }

        [Test] public void Huella_CambiaConElValorOLaForma()
        {
            Lugar Con(ValorPrecio v) => new Lugar("clinica", "C", "t", Plantilla.ServicioLocal, new Coordenada(36.78, -6.35), conceptos: new[]
                { new Concepto("fisio-sesion", "F", "S", "s", new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(v, "https://x", ahora))) });
            var a = HuellaPrecio.De(Con(ValorPrecio.Desde(4000)), ahora);
            Assert.AreNotEqual(a, HuellaPrecio.De(Con(ValorPrecio.Desde(4500)), ahora));
            Assert.AreNotEqual(a, HuellaPrecio.De(Con(ValorPrecio.Fijo(4000)), ahora));
            Assert.AreNotEqual(a, HuellaPrecio.De(Con(ValorPrecio.Rango(4000, 5000)), ahora));
        }

        [Test] public void Huella_NoDependeDelOrdenDeLosConceptos()
        {
            Concepto C(string id, int cent) => new Concepto(id, "A", id, "u",
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(cent), "https://x", ahora)));
            Lugar L(params Concepto[] c) => new Lugar("l", "L", "t", Plantilla.ServicioLocal, new Coordenada(36, -6), conceptos: c);
            Assert.AreEqual(HuellaPrecio.De(L(C("a", 100), C("b", 200)), ahora), HuellaPrecio.De(L(C("b", 200), C("a", 100)), ahora));
        }

        [Test] public void Huella_IncluyeLasVariantes()
        {
            Lugar L(int variante) => new Lugar("l", "L", "t", Plantilla.ServicioLocal, new Coordenada(36, -6), conceptos: new[]
            {
                new Concepto("c", "A", "C", "u", new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(100), "https://x", ahora)),
                    new[] { new Variante("c@bono", CondicionVariante.DeCliente("con-bono"),
                        new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(variante), "https://x", ahora))) }),
            });
            StringAssert.Contains("c/c@bono", HuellaPrecio.De(L(90), ahora));
            Assert.AreNotEqual(HuellaPrecio.De(L(90), ahora), HuellaPrecio.De(L(95), ahora));
        }

        [Test] public void Huella_ConAportesDeClientes_PasaDeVaciaAConPrecio()
        {
            Escuchar("barberia");
            var sin = HuellaPrecio.De(aportes.ConAportes(Barberia()), ahora);
            Assert.AreEqual("", sin);
            TresAportes("barberia", "corte", 1200);
            var con = HuellaPrecio.De(aportes.ConAportes(Barberia()), ahora);
            Assert.AreNotEqual("", con);
            StringAssert.Contains("1200", con);
        }

        [Test] public void Huella_MuyLarga_SeResumeEnUnHashDentroDelMaximo()
        {
            var muchos = Enumerable.Range(0, 200).Select(i => new Concepto("concepto-con-un-nombre-largo-" + i, "A", "c" + i, "u",
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(100 + i), "https://x", ahora)))).ToArray();
            var h = HuellaPrecio.De(new Lugar("l", "L", "t", Plantilla.ServicioLocal, new Coordenada(36, -6), conceptos: muchos), ahora);
            Assert.LessOrEqual(h.Length, HuellaPrecio.Maximo);
            StringAssert.StartsWith("h:", h);
        }

        // ── Activar y desactivar ──

        [Test] public void Activar_ConPrecio_GuardaConHuella()
        {
            Iniciar();
            servicio.Activar(Clinica());
            var e = almacen.Escrituras.Single(x => x.ruta == Ruta("clinica"));
            CollectionAssert.AreEquivalent(new[] { "lugarId", "huella", "nombre", "creado" }, e.campos.Keys);
            Assert.AreEqual("clinica", e.campos["lugarId"]);
            Assert.AreEqual("Clínica Areas", e.campos["nombre"]);
            Assert.AreEqual(HuellaPrecio.De(Clinica(), ahora), e.campos["huella"]);
            Assert.AreSame(HoraServidor.Ahora, e.campos["creado"]);
            Assert.True(servicio.Esta("clinica"));
            Assert.AreEqual(1, servicio.Vigilados.Count);
        }

        [Test] public void Activar_SinPrecio_HuellaVacia()
        {
            Iniciar();
            servicio.Activar(Barberia());
            Assert.AreEqual("", almacen.Escrituras.Single().campos["huella"]);
            Assert.True(servicio.Esta("barberia"));
        }

        [Test] public void Activar_UsaElPrecioQueSeVeConAportes()
        {
            Iniciar(); Escuchar("barberia");
            TresAportes("barberia", "corte", 1200);
            servicio.Activar(Barberia());
            StringAssert.Contains("1200", (string)almacen.Escrituras.Single().campos["huella"]);
        }

        [Test] public void Activar_SinSesion_PideCuentaYNoEscribe()
        {
            Iniciar(conSesion: false);
            servicio.Activar(Clinica());
            Assert.AreNotEqual(EntradaCuenta.Cerrada, cuentas.Entrada);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test] public void Activar_Negocio_NoHaceNada()
        {
            Iniciar("negocio");
            servicio.Activar(Clinica());
            Assert.IsEmpty(almacen.Escrituras);
            Assert.False(servicio.Esta("clinica"));
        }

        [Test] public void Activar_LugarPublico_NoHaceNada()
        {
            Iniciar();
            servicio.Activar(new Lugar("hospital", "Hospital", "Hospital", Plantilla.ServicioLocal, new Coordenada(36.7, -6.3), publico: true));
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test] public void Activar_YaVigilado_NoDuplica()
        {
            Iniciar();
            servicio.Activar(Clinica()); servicio.Activar(Clinica());
            Assert.AreEqual(1, almacen.Escrituras.Count);
        }

        [Test] public void Activar_Tope20_ElVeintiunoDisparaElLimite()
        {
            Iniciar();
            for (int i = 0; i < 20; i++)
                servicio.Activar(new Lugar("lugar-" + i, "L" + i, "t", Plantilla.ServicioLocal, new Coordenada(36, -6)));
            Assert.AreEqual(20, servicio.Vigilados.Count); Assert.AreEqual(0, limites);
            servicio.Activar(Clinica());
            Assert.AreEqual(1, limites);
            Assert.AreEqual(20, servicio.Vigilados.Count);
            Assert.False(servicio.Esta("clinica"));
            Assert.AreEqual(20, almacen.Escrituras.Count);
        }

        [Test] public void Desactivar_BorraElDocumentoYLaNotificacion()
        {
            Iniciar();
            servicio.Activar(Clinica());
            servicio.Desactivar("clinica");
            CollectionAssert.Contains(almacen.Borrados, Ruta("clinica"));
            CollectionAssert.Contains(notificaciones.Canceladas, ServicioVigilancia.IdNotificacion(Uid, "clinica"));
            Assert.False(servicio.Esta("clinica"));
        }

        [Test] public void LosVigiladosSeVanConLaSesion()
        {
            Iniciar();
            servicio.Activar(Clinica());
            auth.Poner(null);
            Assert.AreEqual(0, servicio.Vigilados.Count);
            Assert.False(servicio.Activo);
        }

        // ── Comprobar ──

        [Test] public async Task Comprobar_CambiaElPrecio_NotificaYActualizaLaHuella()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            var antes = (string)almacen.Escrituras.Single().campos["huella"];
            TresAportes("clinica", "fisio-sesion", 3000);
            await servicio.Comprobar();
            var n = notificaciones.Mostradas.Single();
            Assert.AreEqual("Cambió el precio en Clínica Areas", n.titulo);
            Assert.AreEqual("Toca", n.texto);
            Assert.AreEqual(ServicioVigilancia.IdNotificacion(Uid, "clinica"), n.id);
            Assert.AreEqual(ServicioVigilancia.Datos(Uid, "clinica"), n.datos);
            var actual = servicio.Vigilados.Single().Huella;
            Assert.AreNotEqual(antes, actual);
            StringAssert.Contains("3000", actual);
            Assert.IsEmpty(sinPermiso);
        }

        [Test] public async Task Comprobar_LugarSinPrecioQueRecibeAportes_DiceQueYaTienePrecio()
        {
            Iniciar(); Escuchar("barberia");
            servicio.Activar(Barberia());
            TresAportes("barberia", "corte", 1200);
            await servicio.Comprobar();
            Assert.AreEqual("ChemaBarber ya tiene precio", notificaciones.Mostradas.Single().titulo);
        }

        [Test] public async Task Comprobar_SoloCambiaLaFrescura_NoNotifica()
        {
            Iniciar(); Escuchar("clinica");
            TresAportes("clinica", "fisio-sesion", 3000);
            servicio.Activar(Clinica());
            ahora = ahora.AddDays(20); // los mismos aportes, más viejos
            await servicio.Comprobar();
            Assert.IsEmpty(notificaciones.Mostradas);
            Assert.AreEqual(1, almacen.LecturasServidor.Count);
        }

        [Test] public async Task Comprobar_SinCambios_NoNotificaNiEscribe()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            int escrituras = almacen.Escrituras.Count;
            await servicio.Comprobar();
            Assert.IsEmpty(notificaciones.Mostradas);
            Assert.AreEqual(escrituras, almacen.Escrituras.Count);
        }

        [Test] public async Task Comprobar_NoRepiteElMismoCambio()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            TresAportes("clinica", "fisio-sesion", 3000);
            await servicio.Comprobar();
            ahora = ahora.AddMinutes(20);
            await servicio.Comprobar();
            Assert.AreEqual(1, notificaciones.Mostradas.Count);
        }

        [Test] public async Task Comprobar_DosVecesEnCincoMinutos_UnaComprobacion()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            await servicio.Comprobar();
            ahora = ahora.AddMinutes(5);
            await servicio.Comprobar();
            Assert.AreEqual(1, almacen.LecturasServidor.Count);
            ahora = ahora.AddMinutes(11); // 16 minutos desde la primera
            await servicio.Comprobar();
            Assert.AreEqual(2, almacen.LecturasServidor.Count);
        }

        [Test] public async Task Comprobar_LeeDelServidorLaColeccionDeAportesDelLugar()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            await servicio.Comprobar();
            CollectionAssert.AreEqual(new[] { "lugares/clinica/aportes" }, almacen.LecturasServidor);
        }

        [Test] public async Task Comprobar_SinConexion_NoNotificaYSeReintentaAlVolver()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            TresAportes("clinica", "fisio-sesion", 3000);
            almacen.ResponderLecturaServidor = _ => Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.SinConexion);
            await servicio.Comprobar();
            Assert.IsEmpty(notificaciones.Mostradas);
            almacen.ResponderLecturaServidor = null;
            ahora = ahora.AddMinutes(1); // sin esperar los 15 minutos: no llegó a comprobar
            await servicio.Comprobar();
            Assert.AreEqual(1, notificaciones.Mostradas.Count);
        }

        [Test] public async Task Comprobar_SinPermiso_NoMuestraAvisaYDejaElPunto()
        {
            Iniciar(); Escuchar("clinica");
            servicio.Activar(Clinica());
            TresAportes("clinica", "fisio-sesion", 3000);
            notificaciones.Permiso = EstadoNotificaciones.Denegado;
            await servicio.Comprobar();
            Assert.IsEmpty(notificaciones.Mostradas);
            var cambios = sinPermiso.Single();
            Assert.AreEqual("clinica", cambios.Single().LugarId);
            Assert.AreEqual("Clínica Areas", cambios.Single().Nombre);
            Assert.False(cambios.Single().YaTienePrecio);
            Assert.AreEqual(1, servicio.CambiosSinAvisar);
            StringAssert.Contains("3000", servicio.Vigilados.Single().Huella, "La huella se pone al día igualmente.");
            servicio.VerCambios();
            Assert.AreEqual(0, servicio.CambiosSinAvisar);
        }

        [Test] public async Task Comprobar_Negocio_NoLeeNada()
        {
            Iniciar("negocio");
            await servicio.Comprobar();
            Assert.IsEmpty(almacen.LecturasServidor);
        }

        [Test] public async Task Comprobar_AntesDeLaSesion_QuedaPedidaParaCuandoLlegue()
        {
            Iniciar(conSesion: false);
            await servicio.Comprobar();
            Assert.IsEmpty(almacen.LecturasServidor);
            // Con vigilados ya guardados, al entrar se comprueba sola
            almacen.Poner(Ruta("clinica"), new Dictionary<string, object>
                { ["lugarId"] = "clinica", ["huella"] = "", ["nombre"] = "Clínica Areas", ["creado"] = ahora.AddDays(-1) });
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "cliente" });
            auth.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(1, almacen.LecturasServidor.Count);
            Assert.AreEqual("Clínica Areas ya tiene precio", notificaciones.Mostradas.Single().titulo, "Guardado sin precio y ahora lo tiene.");
        }

        [Test] public async Task Comprobar_MiraComoMuchoVeinteLugares()
        {
            Iniciar();
            for (int i = 0; i < 25; i++)
                almacen.Poner(Ruta("lugar-" + i), new Dictionary<string, object>
                    { ["lugarId"] = "lugar-" + i, ["huella"] = "", ["nombre"] = "L" + i, ["creado"] = ahora.AddMinutes(-i) });
            await servicio.Comprobar();
            Assert.LessOrEqual(almacen.LecturasServidor.Count, ServicioVigilancia.Maximo);
        }

        [Test] public async Task Comprobar_LugarDesconocido_NoFalla()
        {
            Iniciar();
            almacen.Poner(Ruta("ya-no-existe"), new Dictionary<string, object>
                { ["lugarId"] = "ya-no-existe", ["huella"] = "x", ["nombre"] = "Cerrado", ["creado"] = ahora.AddDays(-3) });
            await servicio.Comprobar();
            Assert.IsEmpty(notificaciones.Mostradas);
        }

        // ── Notificación tocada ──

        [Test] public void Revisar_NotificacionDeUnLugar_AbreSuFicha()
        {
            Iniciar();
            notificaciones.Abierta = ServicioVigilancia.Datos(Uid, "clinica");
            servicio.Revisar();
            CollectionAssert.AreEqual(new[] { "clinica" }, abiertos);
            Assert.IsNull(notificaciones.TomarAbierta(), "Se toma una sola vez.");
        }

        [Test] public void Revisar_NotificacionDeOtraCuenta_Se_Ignora()
        {
            Iniciar();
            notificaciones.Abierta = ServicioVigilancia.Datos("otra", "clinica");
            servicio.Revisar();
            Assert.IsEmpty(abiertos);
        }

        [Test] public void Revisar_DatosDeVisita_NoSonSuyosYNoAbren()
        {
            Iniciar();
            notificaciones.Abierta = ServicioVisitas.Datos(Uid, "clinica_20261202");
            Assert.DoesNotThrow(() => servicio.Revisar());
            Assert.IsEmpty(abiertos);
        }

        [Test] public void Revisar_SinOyente_QuedaParaTomarLugar()
        {
            Iniciar();
            servicio.AbrirLugar -= abiertos.Add;
            notificaciones.Abierta = ServicioVigilancia.Datos(Uid, "barberia");
            servicio.Revisar();
            Assert.AreEqual("barberia", servicio.TomarLugar());
            Assert.IsNull(servicio.TomarLugar());
        }

        [Test] public void Revisar_SesionQueLlegaDespues_AbreLaFichaCuandoLlega()
        {
            Iniciar(conSesion: false);
            notificaciones.Abierta = ServicioVigilancia.Datos(Uid, "clinica");
            servicio.Revisar();
            Assert.IsEmpty(abiertos, "Aún no hay sesión: espera.");
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "cliente" });
            auth.Poner(CuentasFalsas.Ana);
            CollectionAssert.AreEqual(new[] { "clinica" }, abiertos);
        }

        // ── Borrar la cuenta ──

        [Test] public void DocumentosDe_VigiladosVanDespuesDeFavoritosYAntesDelUsuario()
        {
            var rutas = ServicioCuentas.DocumentosDe(Uid, new[] { "f1" }, new[] { "v1" }, new[] { "clinica" });
            CollectionAssert.AreEqual(new[]
            {
                "usuarios/falsa/favoritos/f1", "usuarios/falsa/vigilados/clinica", "usuarios/falsa", "usuarios/falsa/visitas/v1",
            }, rutas);
        }

        [Test] public void Documentos_IncluyenTambienLosMalFormados()
        {
            Iniciar();
            almacen.Poner(Ruta("raro"), new Dictionary<string, object> { ["otra"] = "cosa" });
            servicio.Activar(Clinica());
            CollectionAssert.AreEquivalent(new[] { "raro", "clinica" }, servicio.Documentos);
            Assert.AreEqual(1, servicio.Vigilados.Count, "El mal formado no cuenta como vigilado.");
        }
    }
}
