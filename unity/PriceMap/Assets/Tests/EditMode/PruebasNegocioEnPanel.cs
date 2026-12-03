using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 8.1c, en un panel del tamaño del móvil: el enlace «¿Es tu negocio?» de la ficha, la hoja de reclamar con cada
    /// resultado, el cierre por cambios de sesión o de ficha, Atrás y TalkBack.
    /// </summary>
    public class PruebasNegocioEnPanel
    {
        sealed class MapaFalso : IMapa
        {
            public void Centrar(Coordenada destino) { }
            public void Centrar(Coordenada destino, PuntoPantalla enPantalla) { }
            public void AplicarTema(Tema tema) { }
            public void Acercar() { }
            public void Alejar() { }
            public PuntoPantalla Proyectar(Coordenada punto) => PuntoPantalla.Ninguno;
            public IReadOnlyList<PuntoInteres> PuntosInteres { get; } = new PuntoInteres[0];
            public event Action PuntosInteresCambiados { add { } remove { } }
            public float DistanciaCamara => 900f;
            public float Giro => 0f;
            public Coordenada Centro => default;
            public void OrientarNorte() { }
            public event Action<PuntoPantalla> Toque { add { } remove { } }
            public event Action<PuntoPantalla> PulsacionLarga { add { } remove { } }
            public Coordenada? Desproyectar(PuntoPantalla punto) => null;
            public void MostrarRuta(IReadOnlyList<Coordenada> puntos, bool aproximada = false) { }
            public void QuitarRuta() { }
            public void Encuadrar(IReadOnlyList<Coordenada> puntos, RectPantalla libre) { }
        }

        sealed class PreferenciasFalsas : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        sealed class SistemaClaro : ITemaSistema { public bool EsOscuro => false; }

        sealed class Lugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), conceptos: new[]
                {
                    Concepto("cafe", "Café"), Concepto("tostada", "Tostada"), Concepto("cerveza", "Cerveza"),
                }),
                new Lugar("sin-precios", "Sin precios", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0)),
            });
            static Concepto Concepto(string id, string nombre) =>
                new Concepto(id, "", nombre, "unidad", PruebasFlujoPregunta.Fuente(ValorPrecio.Fijo(1400)));
        }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;

        ServicioNegocio servicio;
        ServicioLugares lugares;
        SynchronizationContext anterior;

        [SetUp]
        public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Negocio en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            servicio?.Dispose(); servicio = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Arranca la pantalla: con sesión del tipo dicho (null: sin sesión)
        void Montar(string tipo = "negocio", Func<int, Task> esperar = null)
        {
            if (tipo != null)
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
                auth.Poner(CuentasFalsas.Ana);
            }
            almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "ana@example.com" });
            servicio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas);
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Tocar(VisualElement e, Vector2? en = null)
        {
            Disponer(); var punto = en ?? e.worldBound.center;
            foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                using (EventBase ev = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(ev);
                Disponer();
            }
        }

        [Test] public void Enlace_AlPie_ConZonaTactil()
        {
            Montar(); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.IsTrue(pantalla.Ficha.NegocioVisible);
            Assert.AreSame(pantalla.Ficha.BotonNegocio, pantalla.Ficha.Contenido.Children().Last());
            Assert.GreaterOrEqual(pantalla.Ficha.BotonNegocio.worldBound.height, 43.5f);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "¿Es tu negocio? Reclámalo");
        }
        [TestCase("verificada", "otro", false)]
        [TestCase("verificada", "falsa", false)]
        [TestCase("pendiente", "falsa", true)]
        [TestCase("pendiente", "otro", false)]
        public void Propiedad_EnlaceYRevision(string estado, string uid, bool revision)
        {
            Montar(); almacen.Poner("propiedad/bar-la-plaza", new Dictionary<string, object> { ["uid"] = uid, ["estado"] = estado });
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.AreEqual(estado == "pendiente" && uid != "falsa", pantalla.Ficha.NegocioVisible);
            Assert.AreEqual(revision, pantalla.Ficha.EstadoNegocio.style.display != DisplayStyle.None);
            if (revision) CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Tu solicitud está en revisión");
        }
        [Test] public void PublicoYPunto_NoOfrecenReclamar()
        {
            Montar();
            pantalla.Ficha.Abrir(new Lugar("publico", "Parque", "Parque", Plantilla.Ocio, default, publico: true), DateTime.UtcNow);
            Assert.IsFalse(pantalla.Ficha.NegocioVisible);
            pantalla.Ficha.AbrirPunto(new Coordenada(1, 2), false);
            Assert.IsFalse(pantalla.Ficha.NegocioVisible);
        }
        [Test] public void SinSesion_PideCuenta_YContinua()
        {
            Montar(null); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); pantalla.Ficha.TocarNegocio();
            Assert.IsNull(pantalla.ReclamarVista); Assert.AreNotEqual(EntradaCuenta.Cerrada, cuentas.Entrada);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(CuentasFalsas.Ana); Disponer();
            Assert.AreEqual(PasoReclamar.Reclamar, pantalla.ReclamarVista.Paso);
        }
        [Test] public void Cliente_CerrarSesion_CierraHoja()
        {
            Montar("cliente"); var h = AbrirHoja(); Assert.AreEqual(PasoReclamar.Cliente, h.Paso);
            h.PulsarPrincipal(); Assert.IsNull(auth.Usuario); Assert.IsNull(pantalla.ReclamarVista);
        }
        [Test] public void Coincide_Verificada_OcultaEnlace()
        {
            Montar(); var h = AbrirHoja(); h.PulsarPrincipal();
            Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
            Assert.AreEqual("Ya puedes gestionar Bar La Plaza.", h.Detalle.text);
            Assert.IsFalse(pantalla.Ficha.NegocioVisible);
        }
        [Test] public void NoCoincide_Enmascara_YEsperaRevision()
        {
            Montar(); almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "contacto@local.es" });
            var h = AbrirHoja(); h.PulsarPrincipal();
            Assert.AreEqual(PasoReclamar.Distinto, h.Paso); StringAssert.Contains("c***@local.es", h.Detalle.text.Replace("​", ""));
            Assert.IsFalse(pantalla.Ficha.NegocioVisible); h.PulsarSecundario();
            Assert.IsNull(pantalla.ReclamarVista); Assert.IsTrue(pantalla.FichaAbierta);
        }
        [Test] public void SinContacto_RevisionManual()
        {
            Montar(); almacen.Poner("contactosLugares/bar-la-plaza", null);
            var h = AbrirHoja(); h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.SinContacto, h.Paso);
        }
        [Test] public void SinVerificar_EnviaUnaVez_RecargaYPromueve()
        {
            Montar(); auth.Poner(new UsuarioCuenta("falsa", null, "ana@example.com"));
            int enviados = 0;
            auth.ResponderVerificacion = (_, __) => { enviados++; return Task.FromResult(Resultado<bool>.Exito(true)); };
            var h = AbrirHoja(); h.PulsarPrincipal();
            Assert.AreEqual(PasoReclamar.Confirmar, h.Paso); Assert.AreEqual(1, enviados);
            h.PulsarPrincipal(); Assert.AreSame(h, pantalla.ReclamarVista); Assert.AreEqual(1, enviados);
            h.PulsarSecundario(); Assert.AreEqual(2, enviados);
            auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, u.Correo, correoVerificado: true);
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
        }
        [Test] public void Reclamar_RecargaAntesDeDecidir()
        {
            Montar(); auth.Poner(new UsuarioCuenta("falsa", null, "ana@example.com"));
            auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, u.Correo, correoVerificado: true);
            var h = AbrirHoja(); h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
        }
        [Test] public void OtroCorreo_Valida_Cambia_ReenviaAlNuevo_YPromueve()
        {
            Montar(); almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "nuevo@local.es" });
            var h = AbrirHoja(); h.PulsarPrincipal(); h.PulsarPrincipal();
            h.Correo.value = "incorrecto"; h.PulsarPrincipal(); Assert.IsNotEmpty(h.ErrorCorreo.text);
            h.Correo.value = "nuevo@local.es";
            auth.ResponderVerificacion = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.InicioReciente));
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Correo, h.Paso);
            Assert.AreEqual("Por seguridad, vuelve a entrar con tu cuenta y repite este paso.", pantalla.Toast.Texto.text);
            string enviado = null;
            auth.ResponderVerificacion = (correo, _) => { enviado = correo; return Task.FromResult(Resultado<bool>.Exito(true)); };
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Confirmar, h.Paso); StringAssert.Contains("nuevo@local.es", h.Detalle.text.Replace("​", ""));
            h.PulsarSecundario(); Assert.AreEqual("nuevo@local.es", enviado); Assert.AreEqual("CambiarCorreo", auth.Ultima);
            auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, "nuevo@local.es", correoVerificado: true);
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
        }
        [Test] public void YaReclamado_NoRevelaDueno()
        {
            Montar(); var h = AbrirHoja();
            almacen.Poner("propiedad/bar-la-plaza", new Dictionary<string, object> { ["uid"] = "otro", ["estado"] = "verificada" });
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Reclamado, h.Paso);
            StringAssert.DoesNotContain("otro", h.Detalle.text);
        }
        [Test] public void SinConexion_EnlaceVisible_YReintenta()
        {
            Montar(); almacen.ResponderDocumentoServidor = _ => Resultado<Documento>.Fallo(ErroresServidor.SinConexion);
            var h = AbrirHoja(); Assert.IsTrue(pantalla.Ficha.NegocioVisible);
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.SinConexion, h.Paso);
            almacen.ResponderDocumentoServidor = null;
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
        }
        [Test] public void OtroFallo_Toast_YHojaSigue()
        {
            Montar(); var h = AbrirHoja();
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            h.PulsarPrincipal(); Assert.AreSame(h, pantalla.ReclamarVista); Assert.IsTrue(pantalla.Toast.Visible); Assert.IsFalse(h.Ocupada);
        }
        [Test] public void NoPermitido_Cierra()
        {
            Montar(); var h = AbrirHoja();
            var confirmar = new TaskCompletionSource<Resultado<bool>>(); auth.ResponderConfirmar = (_, __) => confirmar.Task;
            var borrando = cuentas.BorrarCuenta("clave");
            Assert.AreSame(h, pantalla.ReclamarVista, "Borrar la cuenta no cierra la hoja por sí solo.");
            Assert.AreEqual(EstadoReclamo.NoPermitido, servicio.Reclamar("bar-la-plaza").GetAwaiter().GetResult().Estado);
            h.PulsarPrincipal(); Assert.IsNull(pantalla.ReclamarVista);
            confirmar.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); borrando.GetAwaiter().GetResult();
        }
        [Test] public void CerrarFicha_CierraLaHoja()
        {
            Montar(); var antes = pantalla.Accesibilidad.Exclusivo; AbrirHoja();
            pantalla.CerrarFicha();
            Assert.IsNull(pantalla.ReclamarVista); Assert.IsFalse(pantalla.ModalUbicacionAbierta);
            Assert.AreSame(antes, pantalla.Accesibilidad.Exclusivo);
        }
        [Test] public void AbrirOtraFicha_CierraLaHoja()
        {
            Montar(); var antes = pantalla.Accesibilidad.Exclusivo; AbrirHoja();
            pantalla.AbrirFicha(lugares.Buscar("sin-precios")); Disponer();
            Assert.IsNull(pantalla.ReclamarVista); Assert.IsFalse(pantalla.ModalUbicacionAbierta);
            Assert.AreSame(antes, pantalla.Accesibilidad.Exclusivo);
        }
        [Test] public void HojaCerradaEnVuelo_RefrescaElEnlaceDeLaFicha()
        {
            Montar(); var h = AbrirHoja(); var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderLote = () => respuesta.Task;
            h.PulsarPrincipal(); pantalla.Atras(); Assert.IsTrue(pantalla.Ficha.NegocioVisible);
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.IsFalse(pantalla.Ficha.NegocioVisible, "La propiedad ya es verificada: sin «Reclámalo».");
        }
        [Test] public void RecargaSinConexion_MuestraSinConexion_YReintenta()
        {
            Montar(); auth.Poner(new UsuarioCuenta("falsa", null, "ana@example.com"));
            var h = AbrirHoja();
            auth.FalloRecarga = ErroresCuenta.SinConexion;
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.SinConexion, h.Paso); Assert.IsFalse(pantalla.Toast.Visible);
            auth.FalloRecarga = null; auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, u.Correo, correoVerificado: true);
            h.PulsarPrincipal(); Assert.AreEqual(PasoReclamar.Verificada, h.Paso);
        }
        [Test] public void SesionCambia_Cierra_YRefrescaFicha()
        {
            Montar(); var h = AbrirHoja(); h.PulsarPrincipal(); cuentas.CerrarSesion();
            Assert.IsNull(pantalla.ReclamarVista); Assert.IsTrue(pantalla.Ficha.NegocioVisible);
        }
        [Test] public void RespuestaTardia_NoReabreNiAnuncia()
        {
            Montar(); var h = AbrirHoja(); var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderLote = () => respuesta.Task;
            h.PulsarPrincipal(); Assert.IsTrue(h.Ocupada); h.PulsarPrincipal();
            pantalla.Atras(); respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.IsNull(pantalla.ReclamarVista); Assert.IsFalse(pantalla.Toast.Visible);
        }
        [Test] public void TalkBack_Modal_Foco_Orden_Atras()
        {
            Montar(); var h = AbrirHoja(); Disponer();
            Assert.AreSame(h.Titulo, pantalla.Accesibilidad.UltimoFoco);
            CollectionAssert.AreEqual(new[] { h.Titulo.text, h.Detalle.text, h.Principal.text, h.Secundario.text, "Cerrar" }, pantalla.Accesibilidad.Recorrido());
            Assert.AreSame(raiz.Q("hueco-negocio"), h.parent);
            Assert.IsTrue(pantalla.Atras()); Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreSame(pantalla.Ficha.BotonNegocio, pantalla.Accesibilidad.UltimoFoco);
        }
        [Test] public void Fuente200_TextosYBotones_NoSeSolapan()
        {
            Montar(); EscalaFuente.Forzada = () => 2f;
            almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "contacto@local-de-prueba.es" });
            var h = AbrirHoja(); h.PulsarPrincipal();
            EscalaFuente.Aplicar(raiz, 2f); Disponer();
            Assert.LessOrEqual(h.Titulo.worldBound.yMax, h.Detalle.worldBound.yMin + 1);
            Assert.LessOrEqual(h.Detalle.worldBound.yMax, h.Principal.worldBound.yMin + 1);
            Assert.GreaterOrEqual(h.Principal.worldBound.height, 47.5f);
            Assert.GreaterOrEqual(h.Secundario.worldBound.height, 47.5f);
            pantalla.Atras(); Disponer();
            Assert.AreEqual(DisplayStyle.Flex, pantalla.Ficha.EstadoNegocio.style.display.value);
            Assert.LessOrEqual(pantalla.Ficha.EstadoNegocio.worldBound.yMax, pantalla.Ficha.Contenido.worldBound.yMin + 1);
        }
        [Test] public void Correo_PermiteSaltosDeLineaYNoCambiaLoQueSeLee()
        {
            var t = HojaReclamar.PermitirSaltos("i***@local-de-prueba.es");
            StringAssert.Contains("@​", t); StringAssert.Contains("-​", t);
            Assert.AreEqual("i***@local-de-prueba.es", t.Replace("​", ""));
            Assert.IsNull(HojaReclamar.PermitirSaltos(null));
        }
        HojaReclamar AbrirHoja()
        {
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            pantalla.Ficha.TocarNegocio(); Disponer();
            Assert.IsNotNull(pantalla.ReclamarVista);
            return pantalla.ReclamarVista;
        }
    }
}
