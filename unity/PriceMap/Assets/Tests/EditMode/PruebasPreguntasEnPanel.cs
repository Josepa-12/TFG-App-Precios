using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using PriceMap.Adaptadores.Firebase;
using PriceMap.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
namespace PriceMap.Tests.EditMode
{
    public class PruebasPreguntasEnPanel
    {
        class MapaFalso : IMapa
        {
            public int acercar, alejar;
            public void Centrar(Coordenada destino) { }
            public void Centrar(Coordenada destino, PuntoPantalla enPantalla) { }
            public void AplicarTema(Tema tema) { }
            public void Acercar() => acercar++;
            public void Alejar() => alejar++;
            public PuntoPantalla Proyectar(Coordenada punto) => PuntoPantalla.Ninguno;
            public IReadOnlyList<PuntoInteres> PuntosInteres { get; } = new PuntoInteres[0];
            public event System.Action PuntosInteresCambiados { add { } remove { } }
            public float DistanciaCamara => 900f;
            public float Giro => 0f;
            public Coordenada Centro => default;
            public void OrientarNorte() { }
            public event System.Action<PuntoPantalla> Toque { add { } remove { } }
            public event System.Action<PuntoPantalla> PulsacionLarga { add { } remove { } }
            public Coordenada? Desproyectar(PuntoPantalla punto) => null;
            public void MostrarRuta(IReadOnlyList<Coordenada> puntos, bool aproximada = false) { }
            public void QuitarRuta() { }
            public void Encuadrar(IReadOnlyList<Coordenada> puntos, RectPantalla libre) { }
        }
        class PreferenciasFalsas : IPreferencias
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
        static Coordenada Punto(double metros) => new Coordenada(metros / 111194.9266, 0);
        class SistemaClaro : ITemaSistema { public bool EsOscuro => false; }
        class Lugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(
                Enumerable.Range(0, 12).Select(i => new Lugar("lugar-" + i, "Sitio " + i, "Bar", Plantilla.Hosteleria, Punto(600))).ToArray());
        }
        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioVisitas visitas;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;
        Avisos avisos;
        ServicioNavegacion nav;
        SynchronizationContext anterior;
        DateTime ahora;
        [SetUp] public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            ahora = DateTime.UtcNow;
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Preguntas en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); avisos = new Avisos();
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen); auth.Poner(CuentasFalsas.Ana);
            var ubicacion = new ServicioUbicacion(new Gps(), prefs);
            var rutas = new ServicioRutas(new Rutas(), null, Task.Delay);
            nav = new ServicioNavegacion(ubicacion, rutas, Task.Delay, () => ahora);
            visitas = new ServicioVisitas(nav, cuentas, new VisitasAlmacen(almacen), prefs, () => ahora, avisos);
            var tema = new ServicioTema(prefs, new SistemaClaro());
            var lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
            pantalla.Inicializar(new MapaFalso(), tema, lugares, ahora, raiz, ubicacion: ubicacion, rutas: rutas, navegacion: nav, cuentas: cuentas);
            tema.Iniciar(); Disponer();
        }
        [TearDown] public void Limpiar()
        {
            Object.DestroyImmediate(objeto); visitas.Dispose(); nav.Terminar();
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }
        void Disponer()
        {
            typeof(PantallaMapa).GetMethod("ColocarBotonPreguntas", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pantalla, null);
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);
        }
        void Tocar(VisualElement e)
        {
            Disponer(); var punto = e.worldBound.center;
            foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                using (EventBase ev = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(ev);
                Disponer();
            }
        }
        string Poner(int i, double horas = 2)
        {
            var v = new Visita("lugar-" + i, ahora.AddHours(-horas), EstadoVisita.Pendiente);
            almacen.Poner("usuarios/falsa/visitas/" + v.Id, new Dictionary<string, object> { ["lugarId"] = v.LugarId, ["creado"] = v.Creado.Value, ["estado"] = "pendiente", ["aporteHecho"] = false });
            Disponer(); return v.Id;
        }
        [Test] public void Ninguna_DesactivadoSinPunto()
        {
            Assert.IsTrue(pantalla.BotonPreguntasVisible);
            Assert.IsFalse(pantalla.BotonPreguntas.enabledSelf);
            Assert.AreEqual(DisplayStyle.None, pantalla.BotonPreguntas.Numero.resolvedStyle.display);
            Assert.AreEqual(56f, pantalla.BotonPreguntas.worldBound.width, .1f);
            Tocar(pantalla.BotonPreguntas); Assert.IsFalse(pantalla.PreguntasAbiertas);
        }
        [Test] public void Una_ElToqueAbreSuPregunta()
        {
            string id = Poner(1); Tocar(pantalla.BotonPreguntas);
            Assert.AreEqual(id, visitas.PreguntaAbierta.Id); Assert.NotNull(pantalla.PreguntaVista);
            Assert.AreSame(pantalla.PreguntaVista, pantalla.Accesibilidad.Exclusivo);
            Assert.IsTrue(pantalla.ModalUbicacionAbierta);
            Assert.AreEqual("¿Qué tal en Sitio 1?", pantalla.PreguntaVista.Titulo.text);
            Assert.AreEqual(20f, pantalla.PreguntaVista.Titulo.resolvedStyle.fontSize, .1f);
        }
        [Test] public void Varias_ListaYToqueEnFila()
        {
            Poner(1); Poner(2); Poner(3); Tocar(pantalla.BotonPreguntas);
            Assert.AreEqual(3, pantalla.PendientesVista.Filas.Count);
            StringAssert.Contains("Sitio", pantalla.PendientesVista.Filas[0].anuncio);
            StringAssert.Contains("Bar", pantalla.PendientesVista.Filas[0].anuncio);
            Assert.AreSame(pantalla.PendientesVista, pantalla.Accesibilidad.Exclusivo);
            var f = pantalla.PendientesVista.Filas[1]; Tocar(f.boton);
            Assert.IsNull(pantalla.PendientesVista); Assert.AreEqual(f.id, visitas.PreguntaAbierta.Id);
        }
        [Test] public void MasDeNueve_NumeroLimitado()
        {
            for (int i = 0; i < 12; i++) Poner(i);
            Assert.AreEqual("9+", pantalla.BotonPreguntas.Numero.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.BotonPreguntas.Numero.resolvedStyle.display);
        }
        [Test] public void Atribucion_SubeConElBotonYZonaOcupada()
        {
            var buscador = (HojaBuscador)typeof(PantallaMapa).GetField("buscador", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(pantalla);
            var atribucion = raiz.Q<Label>("atribucion");
            float Llano() => buscador.AltoCapsula + HojaBuscador.MargenAbajo + 8f; // la cápsula oculta mide su mínimo
            Poner(1); Assert.IsTrue(pantalla.BotonPreguntasVisible);
            Assert.AreEqual(Llano() + BotonPendientes.Hueco, atribucion.style.bottom.value.value, .01f);
            pantalla.ZonasControles();
            CollectionAssert.Contains(pantalla.ZonasOcupadas, pantalla.BotonPreguntas.worldBound);
            pantalla.AbrirFicha(new Lugar("uno", "Uno", "Bar", Plantilla.Hosteleria, Punto(600))); Disponer();
            Assert.IsFalse(pantalla.BotonPreguntasVisible);
            Assert.AreEqual(Llano(), atribucion.style.bottom.value.value, .01f);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] public void Lista_SeCierraConAtrasVeloYX(int como)
        {
            Poner(1); Poner(2);
            var exclusivo = pantalla.Accesibilidad.Exclusivo;
            Tocar(pantalla.BotonPreguntas); Assert.NotNull(pantalla.PendientesVista);
            if (como == 0) pantalla.Atras();
            else if (como == 1)
            {
                var punto = new Vector2(10, 10);
                foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
                {
                    var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                    using (EventBase e = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(e);
                    Disponer();
                }
            }
            else Tocar(pantalla.PendientesVista.Cerrar);
            Assert.IsNull(pantalla.PendientesVista); Assert.IsNull(pantalla.PreguntaVista);
            Assert.AreSame(exclusivo, pantalla.Accesibilidad.Exclusivo);
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
            Assert.AreEqual(2, visitas.Pendientes.Count);
        }
        [Test] public void EligiendoRuta_OcultaElBoton()
        {
            Poner(1);
            pantalla.AbrirFicha(new Lugar("uno", "Uno", "Bar", Plantilla.Hosteleria, Punto(600))); Disponer();
            pantalla.Ir(); Disponer();
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.IsFalse(pantalla.BotonPreguntasVisible);
            Assert.AreEqual(DisplayStyle.None, pantalla.BotonPreguntas.resolvedStyle.display);
        }
        [Test] public void FilaCaducada_RefrescaLaLista()
        {
            string vieja = Poner(1, 23.5); Poner(2); Poner(3); Tocar(pantalla.BotonPreguntas);
            Assert.AreEqual(3, pantalla.PendientesVista.Filas.Count);
            ahora = ahora.AddHours(1); // caduca sin Revisar
            Tocar(pantalla.PendientesVista.Filas.First(f => f.id == vieja).boton);
            Assert.IsNull(pantalla.PreguntaVista);
            Assert.NotNull(pantalla.PendientesVista);
            Assert.AreEqual(2, pantalla.PendientesVista.Filas.Count);
            Assert.IsFalse(pantalla.PendientesVista.Filas.Any(f => f.id == vieja));
            Assert.AreSame(pantalla.PendientesVista, pantalla.Accesibilidad.Exclusivo);
        }
        [TestCase(false)] [TestCase(true)] public void MasTarde_CierraYConservaLaVisita(bool atras)
        {
            Poner(1); Tocar(pantalla.BotonPreguntas);
            if (atras) pantalla.Atras(); else Tocar(pantalla.PreguntaVista.MasTarde);
            Assert.IsNull(pantalla.PreguntaVista); Assert.IsNull(visitas.PreguntaAbierta); Assert.AreEqual(1, visitas.Pendientes.Count);
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
        }
        [Test] public void Notificacion_AbreYPliegaBuscador()
        {
            string id = Poner(1); pantalla.AbrirBuscadorConLector();
            avisos.Abierta = "visita|falsa|" + id; visitas.Revisar(); Disponer();
            Assert.NotNull(pantalla.PreguntaVista); Assert.IsFalse(pantalla.BuscadorAbierto);
        }
        [Test] public void Notificacion_SobrePerfil_RestauraSuModalAlCerrar()
        {
            string id = Poner(1); pantalla.TocarAvatar();
            Assert.IsTrue(pantalla.PerfilAbierto);
            var perfil = pantalla.Accesibilidad.Exclusivo;
            avisos.Abierta = "visita|falsa|" + id; visitas.Revisar(); Disponer();
            var contenedor = raiz.Q("raiz");
            Assert.Greater(contenedor.IndexOf(raiz.Q("hueco-preguntas")), contenedor.IndexOf(raiz.Q("hueco-perfil")));
            Assert.AreSame(pantalla.PreguntaVista, pantalla.Accesibilidad.Exclusivo);
            pantalla.Atras();
            Assert.IsTrue(pantalla.PerfilAbierto); Assert.AreSame(perfil, pantalla.Accesibilidad.Exclusivo);
        }
        [TestCase(false)] [TestCase(true)] public void NegocioOSinSesion_SinBoton(bool negocio)
        {
            auth.Poner(null);
            if (negocio) { almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "negocio" }); auth.Poner(CuentasFalsas.Ana); }
            Disponer(); Assert.IsFalse(pantalla.BotonPreguntasVisible); Assert.AreEqual(DisplayStyle.None, pantalla.BotonPreguntas.resolvedStyle.display);
        }
        [Test] public void FichaORuta_OcultaElBoton()
        {
            pantalla.AbrirFicha(new Lugar("uno", "Uno", "Bar", Plantilla.Hosteleria, Punto(600))); Disponer();
            Assert.IsFalse(pantalla.BotonPreguntasVisible); pantalla.CerrarFicha();
            nav.Empezar(new Ruta(new[] { Punto(0), Punto(600) }, 600, 120, null), Punto(600), "Destino", ModoViaje.APie);
            Disponer(); Assert.IsFalse(pantalla.BotonPreguntasVisible);
        }
        [Test] public void TalkBack_AnunciaCantidadYDesactivado()
        {
            Assert.AreEqual(PrepararInterfaz.TextosEs[ClavesTexto.PreguntasNinguna], pantalla.BotonPreguntas.Anuncio);
            Poner(1); Poner(2); Assert.AreEqual("Preguntas pendientes, 2", pantalla.BotonPreguntas.Anuncio);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), pantalla.BotonPreguntas.Anuncio);
        }
        [Test] public void ListaViva_SeActualizaYCierraAlCaducar()
        {
            Poner(1, 23); Poner(2); Tocar(pantalla.BotonPreguntas);
            ahora = ahora.AddHours(2); visitas.Revisar(); Assert.AreEqual(1, pantalla.PendientesVista.Filas.Count);
            ahora = ahora.AddHours(24); visitas.Revisar(); Assert.IsNull(pantalla.PendientesVista);
        }
        [Test] public void TocarFuera_EquivaleAMasTarde()
        {
            Poner(1); Tocar(pantalla.BotonPreguntas);
            var punto = new Vector2(10, 10);
            foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                using (EventBase e = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(e);
                Disponer();
            }
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual(1, visitas.Pendientes.Count);
        }
        [Test] public void BuscadorAbierto_OcultaElBoton()
        {
            Poner(1); pantalla.AbrirBuscadorConLector(); Disponer();
            Assert.IsFalse(pantalla.BotonPreguntasVisible);
            pantalla.AbrirPendientes(); Assert.IsNull(pantalla.PreguntaVista);
        }
        [Test] public void Salir_CierraLaListaYLaPregunta()
        {
            Poner(1); Poner(2); Tocar(pantalla.BotonPreguntas); auth.Poner(null);
            Assert.IsNull(pantalla.PendientesVista);
            auth.Poner(CuentasFalsas.Ana); visitas.AbrirPregunta(visitas.Pendientes[0].Id);
            Assert.NotNull(pantalla.PreguntaVista); auth.Poner(null); Assert.IsNull(pantalla.PreguntaVista);
        }
        [Test] public void Horas_UsanElDiaLocal()
        {
            var hoy = DateTime.Now.Date.AddHours(17).AddMinutes(30);
            Assert.AreEqual("Hoy, 17:30", HojaPregunta.Hora(new Visita("uno", hoy.ToUniversalTime())));
            Assert.AreEqual("Ayer, 17:30", HojaPregunta.Hora(new Visita("uno", hoy.AddDays(-1).ToUniversalTime())));
        }
        [Test] public void Texto200_ListaDesplazableYBotonesGrandes()
        {
            EscalaFuente.Forzada = () => 2f;
            for (int i = 0; i < 12; i++) Poner(i);
            Tocar(pantalla.BotonPreguntas); Disponer();
            var lista = pantalla.PendientesVista;
            Assert.LessOrEqual(lista.Lista.worldBound.yMax, raiz.worldBound.yMax + 1);
            Assert.AreEqual(12, lista.Filas.Count);
            Assert.Greater(lista.Filas.Last().boton.worldBound.yMax, lista.Lista.contentViewport.worldBound.yMax);
            foreach (var f in lista.Filas) Assert.GreaterOrEqual(f.boton.worldBound.height, 48);
            lista.Lista.ScrollTo(lista.Nota); Disponer();
            Assert.LessOrEqual(lista.Nota.worldBound.yMax, lista.Lista.contentViewport.worldBound.yMax + 1);
        }
    }
}
