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
        ServicioAportesLugares aportesLugares;
        SynchronizationContext anterior;
        DateTime ahora;
        [SetUp] public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null); sonidos.Sonados.Clear();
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
            aportesLugares = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, reloj: () => ahora);
            pantalla.Inicializar(new MapaFalso(), tema, lugares, ahora, raiz, ubicacion: ubicacion, rutas: rutas, navegacion: nav, cuentas: cuentas,
                aportesLugares: aportesLugares, sonidos: sonidos);
            tema.Iniciar(); Disponer();
        }
        [TearDown] public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            Object.DestroyImmediate(objeto); aportes?.Dispose(); aportes = null; visitas.Dispose(); nav.Terminar();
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
        readonly SonidosFalsos sonidos = new SonidosFalsos();
        ServicioAportes aportes;
        ServicioAportes AbrirPasos(int cantidad = 3, Func<int, Task> esperar = null)
        {
            var conceptos = cantidad == 0 ? Array.Empty<Concepto>() : cantidad == 1
                ? new[] { PruebasFlujoPregunta.Concepto(valor: ValorPrecio.Fijo(4000)) }
                : new[] { PruebasFlujoPregunta.Concepto(valor: ValorPrecio.Fijo(4000), variante: true), PruebasFlujoPregunta.Concepto("otra") };
            var lugar = new Lugar("lugar-1", "Sitio 1", "Clínica", default, default, conceptos: conceptos);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora, esperar);
            Poner(1); pantalla.AbrirPendientes(); Disponer(); return aportes;
        }
        void Pulsar(string texto) => Tocar(pantalla.PreguntaVista.Botones.First(b => b.anuncio == texto).boton);
        void LugarEnPanel(Lugar lugar)
        {
            var servicio = (ServicioLugares)typeof(PantallaMapa).GetField("lugaresPreguntas", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(pantalla);
            var indice = (Dictionary<string, Lugar>)typeof(ServicioLugares).GetField("porId", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(servicio);
            indice[lugar.Id] = lugar;
        }
        [Test] public void Pasos_TresOpciones_TituloCabeceraYTalkBack()
        {
            AbrirPasos();
            Assert.AreEqual("PASO 1 DE 3", pantalla.PreguntaVista.Cabecera.text);
            Assert.AreSame(pantalla.PreguntaVista.Titulo, pantalla.Accesibilidad.UltimoFoco);
            Pulsar("Sí, he ido");
            Assert.AreEqual("PASO 2 DE 3", pantalla.PreguntaVista.Cabecera.text);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Sesión · Con bono, desde " + FormatoPrecio.Euros(4000));
            Assert.AreEqual(pantalla.PreguntaVista.Titulo.text, pantalla.Accesibilidad.Recorrido()[0]);
            Pulsar("Sesión, " + FormatoPrecio.Euros(4000));
            Assert.AreEqual("¿Te costó " + FormatoPrecio.Euros(4000) + "?", pantalla.PreguntaVista.Titulo.text);
            Assert.AreEqual("PASO 3 DE 3", pantalla.PreguntaVista.Cabecera.text);
            Assert.AreSame(pantalla.PreguntaVista.Titulo, pantalla.Accesibilidad.UltimoFoco);
        }
        // ── Historia 4.6: tramos de gasto en hostelería ──
        static readonly string[] TextosTramo = { "Menos de 10 €", "10–20 €", "20–30 €", "30–50 €", "Más de 50 €" };
        ServicioAportes AbrirBar(Func<int, Task> esperar = null)
        {
            var lugar = new Lugar("lugar-1", "Bar Cachón", "Bar", Plantilla.Hosteleria, default,
                conceptos: new[] { PruebasFlujoPregunta.Concepto(valor: ValorPrecio.Fijo(4000)) });
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora, esperar);
            Poner(1); pantalla.AbrirPendientes(); Disponer(); return aportes;
        }
        async Task<HojaPregunta> AbrirValoracion()
        {
            AbrirBar(); aportes.HasIdo(true); await aportes.ElegirTramo(1); Disponer();
            return pantalla.PreguntaVista;
        }
        [Test] public async Task Valoracion_EntrarSinPuntuar()
        {
            var h = await AbrirValoracion();
            Assert.AreEqual("PASO 3 DE 3", h.Cabecera.text);
            Assert.AreEqual("¿Quieres valorar Sitio 1?", h.Titulo.text);
            Assert.AreEqual("Opcional. Puntúa solo lo que quieras.", h.Explicacion.text);
            CollectionAssert.AreEqual(new[] { "calidad", "servicio", "ambiente" }, h.Criterios.Select(c => c.id));
            Assert.AreEqual(15, h.Estrellas.Count); Assert.IsFalse(h.Estrellas.Any(e => e.Llena));
            Assert.IsFalse(h.Enviar.enabledSelf); Assert.AreEqual(2, h.Botones.Count);
        }
        [Test] public async Task Valoracion_ToquePuntua()
        {
            var h = await AbrirValoracion(); Tocar(h.Estrellas[3]);
            Assert.AreEqual(4, h.Puntuacion("calidad")); Assert.IsTrue(h.Enviar.enabledSelf);
            Assert.AreEqual(4, h.Estrellas.Count(e => e.Llena));
        }
        [Test] public void Sonidos_AbrirLaHoja_SuenaPreguntaUnaVez_YAlRepintarNo()
        {
            AbrirPasos(); Assert.AreEqual("pregunta", string.Join(",", sonidos.Sonados));
            Tocar(pantalla.PreguntaVista.Botones.First().boton); // el paso cambia y la hoja se repinta
            Assert.AreEqual(1, sonidos.Sonados.Count);
        }
        [Test] public async Task Sonidos_Recompensa_SuenaMonedasUnaVez()
        {
            var h = await AbrirValoracion(); Tocar(h.Estrellas[3]); Tocar(h.Estrellas[9]); sonidos.Sonados.Clear();
            Tocar(h.Enviar);
            Assert.IsNotNull(pantalla.RecompensaVista); Assert.AreEqual("monedas", string.Join(",", sonidos.Sonados));
            Assert.IsNotEmpty(pantalla.RecompensaVista.Titulo.text, "Tiene su cambio visible: el sonido no es la única señal.");
        }
        [Test] public async Task Valoracion_RepetirToqueQuita()
        {
            var h = await AbrirValoracion(); Tocar(h.Estrellas[3]); Tocar(h.Estrellas[3]);
            Assert.AreEqual(0, h.Puntuacion("calidad")); Assert.IsFalse(h.Enviar.enabledSelf);
        }
        [Test] public async Task Valoracion_EnviarSoloPuntuados()
        {
            var h = await AbrirValoracion(); Tocar(h.Estrellas[3]); Tocar(h.Estrellas[9]);
            Tocar(h.Enviar);
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
            // Tramo sin fila de gasto (distinto, +15/+20) y valoración (+5/+10): la pantalla enseña la suma
            Assert.AreEqual("+20", pantalla.RecompensaVista.Moneda.text);
            StringAssert.StartsWith("+30 XP", pantalla.RecompensaVista.Xp.text);
            var escritura = almacen.Escrituras.Single(e => e.ruta.StartsWith("lugares/") && e.ruta.Contains("/valoraciones/"));
            var criterios = (IDictionary<string, object>)escritura.campos["criterios"];
            CollectionAssert.AreEquivalent(new[] { "calidad", "servicio" }, criterios.Keys);
            Assert.AreEqual(4, criterios["calidad"]); Assert.AreEqual(5, criterios["servicio"]);
        }
        [Test] public async Task Valoracion_EnviandoBloqueaTambienGestos()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var h = await AbrirValoracion(); h.Puntuar("calidad", 4);
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            var envio = aportes.Valorar(new Dictionary<string, int> { ["calidad"] = 4 });
            Assert.IsTrue(h.Estrellas.All(e => !e.enabledSelf)); Assert.IsTrue(h.Botones.All(b => !b.boton.enabledSelf));
            Assert.AreEqual("Enviando…", h.Enviar.text);
            Gesto(h.Criterios[0].fila, "incremented"); Gesto(h.Criterios[0].fila, "decremented");
            Assert.AreEqual(4, h.Puntuacion("calidad"));
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
        }
        [Test] public async Task Valoracion_ErrorConservaYPermiteReintentar()
        {
            var h = await AbrirValoracion(); h.Puntuar("calidad", 4); h.Puntuar("servicio", 5);
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            Tocar(h.Enviar); Disponer();
            Assert.NotNull(h.ErrorEnvio); Assert.AreEqual(4, h.Puntuacion("calidad")); Assert.AreEqual(5, h.Puntuacion("servicio"));
            Assert.Less(h.Contenido.IndexOf(h.ErrorEnvio), h.Contenido.IndexOf(h.Criterios[0].fila));
            Assert.IsTrue(h.Estrellas.All(e => e.enabledSelf)); Assert.IsTrue(h.Botones.All(b => b.boton.enabledSelf));
            Assert.AreEqual(new[] { true, true, true, true, false }, h.Estrellas.Take(5).Select(e => e.Llena).ToArray());
            Assert.IsTrue(h.Estrellas.Skip(5).Take(5).All(e => e.Llena)); Assert.IsFalse(h.Estrellas.Skip(10).Any(e => e.Llena));
            Assert.IsTrue(h.Enviar.enabledSelf); Assert.AreEqual("Enviar valoración", h.Enviar.text);
            almacen.ResponderLote = null; Tocar(h.Enviar); Assert.IsNull(pantalla.PreguntaVista);
        }
        [Test] public async Task Valoracion_ErrorTalkBackEntreCriteriosYEnviar()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var h = await AbrirValoracion(); h.Puntuar("calidad", 4);
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            await aportes.Valorar(new Dictionary<string, int> { ["calidad"] = 4 }); Disponer();
            h = pantalla.PreguntaVista;
            CollectionAssert.AreEqual(new[] { h.Titulo.text, h.Explicacion.text, "Calidad", "Servicio", "Ambiente",
                "No se ha podido enviar. Inténtalo de nuevo.", "Enviar valoración", "Saltar" }, pantalla.Accesibilidad.Recorrido());
            Assert.AreSame(h.ErrorEnvio, pantalla.Accesibilidad.UltimoFoco);
        }
        [Test] public void Valoracion_OcioSinPrecioSinCabecera()
        {
            var lugar = new Lugar("lugar-1", "Parque", "Parque", Plantilla.Ocio, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora);
            Poner(1); pantalla.AbrirPendientes(); Disponer();
            Assert.AreEqual(PasoPregunta.HasIdo, aportes.Flujo.Paso); Assert.IsNull(pantalla.PreguntaVista.Cabecera);
        }
        [TestCase(true)] [TestCase(false)] public async Task Valoracion_SaltarOAtrasNoEscribe(bool android)
        {
            var h = await AbrirValoracion(); h.Puntuar("calidad", 4); int antes = almacen.Escrituras.Count;
            if (android) pantalla.Atras(); else Tocar(h.MasTarde);
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual(antes, almacen.Escrituras.Count);
            Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
        }
        [TestCase(false)] [TestCase(true)] public async Task Valoracion_OcioConPrecioOPionero(bool pionero)
        {
            var lugar = new Lugar("lugar-1", "Parque", "Parque", Plantilla.Ocio, default,
                conceptos: pionero ? null : new[] { PruebasFlujoPregunta.Concepto(valor: ValorPrecio.Fijo(4000)) });
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true);
            if (pionero) { aportes.ElegirSugerido(aportes.Flujo.Sugeridos[0].Id); await aportes.EnviarOtro(1400); }
            else await aportes.Confirmar();
            var h = pantalla.PreguntaVista;
            Assert.AreEqual(pionero ? "PASO 4 DE 4" : "PASO 3 DE 3", h.Cabecera.text);
            CollectionAssert.AreEqual(new[] { "Instalaciones", "Atención", "Calidad-precio" }, h.Criterios.Select(c => HojaPregunta.NombreCriterio(c.id)));
            aportes.Saltar(); Assert.AreEqual(pionero ? "¡Pionero!" : "¡Gracias!", pantalla.RecompensaVista.Titulo.text);
        }
        [Test] public async Task Valoracion_TalkBackOrdenLimitesYFoco()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var h = await AbrirValoracion(); var a = pantalla.Accesibilidad; var fila = h.Criterios[0].fila;
            CollectionAssert.AreEqual(new[] { h.Titulo.text, h.Explicacion.text, "Calidad", "Servicio", "Ambiente", "Enviar valoración", "Saltar" }, a.Recorrido());
            a.PedirFoco(fila); var nodo = a.NodoDe(fila);
            Assert.AreEqual(UnityEngine.Accessibility.AccessibilityRole.Slider, nodo.role); Assert.AreEqual("Sin puntuar", nodo.value);
            Gesto(fila, "incremented"); Assert.AreEqual("1 de 5 estrellas", nodo.value);
            Assert.AreSame(nodo, a.NodoDe(fila)); Assert.AreSame(fila, a.UltimoFoco);
            for (int i = 0; i < 6; i++) Gesto(fila, "incremented"); Assert.AreEqual(5, h.Puntuacion("calidad"));
            for (int i = 0; i < 6; i++) Gesto(fila, "decremented"); Assert.AreEqual("Sin puntuar", nodo.value);
        }
        [Test] public async Task Valoracion200_TodoAlcanzableYEstrellas48()
        {
            ajustes.scale = 3f; EscalaFuente.Forzada = () => 2f;
            var h = await AbrirValoracion(); EscalaFuente.Aplicar(h, 2f); Disponer();
            foreach (var e in h.Estrellas)
            {
                Assert.GreaterOrEqual(e.worldBound.width, 47.99f); Assert.GreaterOrEqual(e.worldBound.height, 47.99f);
                Assert.LessOrEqual(e.worldBound.xMax, h.Contenido.contentViewport.worldBound.xMax + 1);
            }
            h.Contenido.ScrollTo(h.MasTarde); Disponer();
            Assert.LessOrEqual(h.MasTarde.worldBound.yMax, h.Contenido.contentViewport.worldBound.yMax + 1);
        }
        [Test] public void Tramos_PasoDosDeTres_TituloTextoYCincoTramos_TalkBack()
        {
            AbrirBar();
            Assert.AreEqual("PASO 1 DE 3", pantalla.PreguntaVista.Cabecera.text);
            Pulsar("Sí, he ido");
            var vista = pantalla.PreguntaVista;
            Assert.AreEqual(PasoPregunta.Tramo, aportes.Flujo.Paso);
            Assert.AreEqual("PASO 2 DE 3", vista.Cabecera.text);
            Assert.AreEqual("¿Cuánto gastaste por persona en Sitio 1?", vista.Titulo.text);
            Assert.AreEqual("Aproximado, con bebida incluida.", vista.Explicacion.text);
            CollectionAssert.AreEqual(TextosTramo, vista.Tramos.Select(b => b.text));
            Assert.IsTrue(vista.Tramos.All(b => b.ClassListContains("pregunta-opcion") && b.enabledSelf));
            Assert.IsNull(vista.TextoEnviando); Assert.IsNull(vista.ErrorEnvio);
            Assert.NotNull(vista.Botones.FirstOrDefault(b => b.anuncio == "‹ Atrás").boton); Assert.NotNull(vista.MasTarde);
            var recorrido = pantalla.Accesibilidad.Recorrido();
            Assert.AreEqual(vista.Titulo.text, recorrido[0]);
            CollectionAssert.Contains(recorrido, "Aproximado, con bebida incluida.");
            foreach (var t in TextosTramo) CollectionAssert.Contains(recorrido, t);
            Assert.AreSame(vista.Titulo, pantalla.Accesibilidad.UltimoFoco);
        }
        // ── Historia 4.7, parte 1: el paso Pionero no rompe la hoja (la pintura es de la 4.7b) ──
        [Test] public void Pionero_HojaNoFalla_AtrasYMasTarde_YReglaDesde10()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes(); Disponer();
            Pulsar("Sí, he ido");
            var vista = pantalla.PreguntaVista;
            Assert.AreEqual(PasoPregunta.Pionero, aportes.Flujo.Paso);
            Assert.AreEqual("PASO 2 DE 3", pantalla.PreguntaVista.Cabecera.text);
            Assert.AreEqual("¿Qué pagaste en ChemaBarber?", vista.Titulo.text);
            Assert.AreEqual("Aún no tiene precio: serás el primero en aportarlo.", vista.Explicacion.text);
            Assert.AreEqual(3, vista.Sugeridos.Count);
            Assert.AreEqual("Corte de pelo", vista.Sugeridos[0].Q<Label>(className: "pregunta-opcion-nombre").text);
            Assert.AreEqual("por servicio", vista.Sugeridos[0].Q<Label>(className: "pregunta-opcion-precio").text);
            Assert.AreSame(vista.Sugeridos[0], vista.Botones.First(b => b.anuncio == "Corte de pelo, por servicio").boton);
            Assert.NotNull(vista.MasTarde);
            Assert.NotNull(vista.Botones.FirstOrDefault(b => b.anuncio == "‹ Atrás").boton);
            Tocar(vista.Sugeridos[1]);
            Assert.AreEqual(PasoPregunta.OtroPrecio, aportes.Flujo.Paso);
            Assert.AreEqual("arreglo-de-barba", aportes.Flujo.SugeridoElegido.Id);
            Pulsar("‹ Atrás");
            Tocar(vista.Sugeridos[0]); Disponer();
            Assert.AreEqual(PasoPregunta.OtroPrecio, aportes.Flujo.Paso);
            Assert.AreEqual("PASO 3 DE 3", pantalla.PreguntaVista.Cabecera.text);
            Assert.AreEqual(1000, pantalla.PreguntaVista.Valor); Assert.AreEqual("Corte de pelo · por servicio", pantalla.PreguntaVista.Explicacion.text);
            Pulsar("‹ Atrás"); Assert.AreEqual(PasoPregunta.Pionero, aportes.Flujo.Paso);
            Pulsar("‹ Atrás"); Assert.AreEqual(PasoPregunta.HasIdo, aportes.Flujo.Paso);
        }
        [Test] public async Task Pionero_EnviarMuestraRecompensaConLugar()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); aportes.ElegirSugerido("corte-de-pelo");
            await aportes.EnviarOtro(1400); Disponer();
            Assert.IsNull(pantalla.PreguntaVista);
            Assert.AreEqual("¡Pionero!", pantalla.RecompensaVista.Titulo.text);
            Assert.AreEqual("Eres el primero en dar el precio de ChemaBarber", pantalla.RecompensaVista.Primero.text);
        }
        // 4.11: si otro cliente ya dio ese precio, no es pionero de verdad: la recompensa sale sin «¡Pionero!»
        [Test] public async Task Pionero_Tardio_RecompensaSinPionero()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            var publicos = new[] { AportePrecio.Fijo("corte-de-pelo", 1200, ahora.AddMinutes(-5)) };
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson(), aportesPublicos: _ => publicos);
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); aportes.ElegirSugerido("corte-de-pelo");
            await aportes.EnviarOtro(1400); Disponer();
            Assert.IsNull(pantalla.PreguntaVista);
            Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
        }
        [Test] public void Pionero_HasIdo_MuestraPasoUnoDeTres()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes();
            Assert.AreEqual("PASO 1 DE 3", pantalla.PreguntaVista.Cabecera.text);
        }
        [Test] public void Pionero_UnoSolo_UsaSugeridoPorDefecto()
        {
            var lugar = new Lugar("lugar-1", "Servicio genérico", "Tipo no catalogado", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); Disponer();
            Assert.AreEqual(1, pantalla.PreguntaVista.Sugeridos.Count);
            Assert.AreEqual("Servicio", pantalla.PreguntaVista.Sugeridos[0].Q<Label>(className: "pregunta-opcion-nombre").text);
            Assert.AreEqual("por servicio", pantalla.PreguntaVista.Sugeridos[0].Q<Label>(className: "pregunta-opcion-precio").text);
        }
        [Test] public async Task Pionero_ErrorDeEnvio_MantienePrecioYError()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); aportes.ElegirSugerido("corte-de-pelo");
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            await aportes.EnviarOtro(1400); Disponer();
            Assert.NotNull(pantalla.PreguntaVista); Assert.AreEqual(PasoPregunta.OtroPrecio, aportes.Flujo.Paso);
            Assert.NotNull(pantalla.PreguntaVista.ErrorEnvio);
        }
        [Test] public void Pastillas_EnPioneroUsanElSugeridoElegido()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                catalogo: new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            AportePublico("corte-de-pelo", 1250); AportePublico("arreglo-de-barba", 800);
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); aportes.ElegirSugerido("corte-de-pelo"); Disponer();
            Assert.AreEqual(PasoPregunta.OtroPrecio, aportes.Flujo.Paso);
            CollectionAssert.AreEqual(new[] { 1250 }, ImportesPastillas(pantalla.PreguntaVista));
        }
        [Test] public void Tramos_OtraPlantillaSinCambios()
        {
            AbrirPasos(); Pulsar("Sí, he ido");
            Assert.AreEqual(PasoPregunta.QueUsaste, aportes.Flujo.Paso); Assert.AreEqual(0, pantalla.PreguntaVista.Tramos.Count);
        }
        [TestCase(2, 2000, 3000)] [TestCase(4, 5000, null)] [TestCase(0, 0, 1000)]
        public void Tramos_ToqueEnvia_CierraConRecompensa(int indice, int min, int? max)
        {
            AbrirBar(); Pulsar("Sí, he ido");
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Tocar(pantalla.PreguntaVista.Tramos[indice]);
            var vista = pantalla.PreguntaVista;
            Assert.IsTrue(aportes.Enviando);
            Assert.IsTrue(vista.Tramos.All(b => !b.enabledSelf)); Assert.IsTrue(vista.Botones.All(b => !b.boton.enabledSelf));
            Assert.IsTrue(vista.Tramos[indice].ClassListContains("pregunta-tramo-marcado"));
            Assert.AreEqual(1, vista.Tramos.Count(b => b.ClassListContains("pregunta-tramo-marcado")));
            Assert.AreEqual("Enviando…", vista.TextoEnviando.text);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual(PasoPregunta.Valorar, aportes.Flujo.Paso); Assert.IsNotNull(pantalla.PreguntaVista);
            Pulsar("Saltar");
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
            var publico = almacen.Escrituras.First(e => e.ruta.StartsWith("lugares/"));
            Assert.AreEqual("tramo", publico.campos["forma"]); Assert.AreEqual("gasto-persona", publico.campos["conceptoId"]);
            Assert.AreEqual(min, publico.campos["minCent"]); Assert.AreEqual(max, publico.campos["maxCent"]);
            Assert.False(publico.campos.ContainsKey("importeCent"));
        }
        [TestCase(true)] [TestCase(false)] public async Task Tramos_ErrorCaducadaORed(bool caducada)
        {
            AbrirBar(); Pulsar("Sí, he ido");
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(caducada ? ErroresServidor.SinPermiso : ErroresServidor.SinConexion));
            await aportes.ElegirTramo(1); Disponer();
            var vista = pantalla.PreguntaVista;
            if (caducada) { Assert.AreEqual("Esta visita ya no admite respuestas", vista.Titulo.text); return; }
            Assert.AreEqual("No se ha podido enviar. Inténtalo de nuevo.", vista.ErrorEnvio.text);
            Assert.AreSame(vista.ErrorEnvio, pantalla.Accesibilidad.UltimoFoco);
            Assert.Less(vista.Contenido.IndexOf(vista.ErrorEnvio), vista.Contenido.IndexOf(vista.Tramos[0]));
            Assert.IsTrue(vista.Tramos.All(b => b.enabledSelf && !b.ClassListContains("pregunta-tramo-marcado")));
            Assert.IsNull(vista.TextoEnviando);
        }
        [TestCase(true)] [TestCase(false)] public void Tramos_AtrasVuelveAHasIdo(bool android)
        {
            AbrirBar(); Pulsar("Sí, he ido");
            if (android) pantalla.Atras(); else Pulsar("‹ Atrás");
            Assert.AreEqual(PasoPregunta.HasIdo, aportes.Flujo.Paso); Assert.AreEqual("PASO 1 DE 3", pantalla.PreguntaVista.Cabecera.text);
        }
        [Test] public void Tramos200_UltimoAlcanzable()
        {
            EscalaFuente.Forzada = () => 2f; AbrirBar(); Pulsar("Sí, he ido"); Disponer();
            var vista = pantalla.PreguntaVista; var ultimo = vista.Tramos.Last();
            vista.Contenido.ScrollTo(ultimo); Disponer();
            Assert.LessOrEqual(ultimo.worldBound.yMax, vista.Contenido.contentViewport.worldBound.yMax + 1f);
            Assert.GreaterOrEqual(ultimo.worldBound.height, 48);
        }
        [Test] public void UnaOpcion_SaltaSeleccion()
        {
            AbrirPasos(1); Pulsar("Sí, he ido");
            Assert.AreEqual("PASO 2 DE 2", pantalla.PreguntaVista.Cabecera.text);
        }
        [TestCase(true)] [TestCase(false)] public void Gracias_CierraYToast(bool si)
        {
            AbrirPasos(0); Assert.IsNull(pantalla.PreguntaVista.Cabecera);
            Visita respondida = null; aportes.PreguntaRespondida += v => respondida = v;
            Pulsar(si ? "Sí, he ido" : "No he ido");
            Assert.NotNull(respondida);
            Assert.IsNull(pantalla.PreguntaVista); Assert.IsNull(aportes.Flujo);
            Assert.AreEqual(si ? "¡Gracias por tu respuesta!" : "Gracias por avisar", pantalla.Toast.Texto.text);
            Assert.IsTrue(pantalla.Toast.Visible); Assert.AreEqual(3000, Toast.DuracionMs);
            Assert.IsNull(pantalla.RecompensaVista);
        }
        [Test] public async Task Confirmar_DesactivaHastaCerrarConRecompensa()
        {
            AbrirPasos(1); Pulsar("Sí, he ido");
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            var envio = aportes.Confirmar(); Disponer();
            Assert.IsTrue(pantalla.PreguntaVista.Botones.All(b => !b.boton.enabledSelf));
            Assert.IsTrue(pantalla.PreguntaVista.Botones.Any(b => b.anuncio == "Enviando…"));
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
        }
        [Test] public async Task Recompensa_XpInicialAntesDelLote_YAtrasRestauraMapa()
        {
            using var progreso = new ServicioProgreso(cuentas, almacen);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 140L });
            AbrirPasos(1); aportes.HasIdo(true); await aportes.Confirmar(); Disponer();
            Assert.AreEqual(155, progreso.Xp);
            var r = pantalla.RecompensaVista;
            Assert.AreEqual("¡Subes a nivel 2!", r.Subes.text);
            Assert.AreEqual("+15 XP · 5/150", r.Xp.text);
            Assert.IsTrue(pantalla.Atras()); Assert.IsNull(pantalla.RecompensaVista);
            Assert.IsFalse(pantalla.PreguntasAbiertas); Assert.IsFalse(pantalla.ModalUbicacionAbierta);
        }
        [Test] public async Task Recompensa_XpQueLlegaConLaPreguntaAbierta_CuentaComoAntes()
        {
            using var progreso = new ServicioProgreso(cuentas, almacen);
            AbrirPasos(1); Assert.AreEqual(0, progreso.Xp); // abierta en frío: el progreso aún no tiene la XP
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 140L });
            Assert.AreEqual(140, progreso.Xp);
            aportes.HasIdo(true); await aportes.Confirmar(); Disponer();
            Assert.AreEqual("¡Subes a nivel 2!", pantalla.RecompensaVista.Subes.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.RecompensaVista.Subes.style.display.value);
        }
        // 5.4, de extremo a extremo: el flujo real de la pregunta decide si la recompensa sube la reputación
        [TestCase(4L, true)] [TestCase(3L, false)]
        public async Task Recompensa_Reputacion_FlujoReal_AscenderSoloAlCruzarElUmbral(long aportesAntes, bool asciende)
        {
            using var progreso = new ServicioProgreso(cuentas, almacen);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 40L, ["aportes"] = aportesAntes });
            AbrirPasos(1); aportes.HasIdo(true); await aportes.Confirmar(); Disponer();
            var r = pantalla.RecompensaVista;
            Assert.IsNotNull(r);
            if (asciende)
            {
                Assert.AreEqual(Reputacion.Fiable, r.Asciende);
                Assert.AreNotEqual(DisplayStyle.None, r.TarjetaReputacion.style.display.value);
            }
            else
            {
                Assert.IsNull(r.Asciende);
                Assert.AreEqual(DisplayStyle.None, r.TarjetaReputacion.style.display.value);
            }
        }
        class SinAnimaciones : IAccesibilidadSistema { public bool AnimacionesQuitadas => true; }
        [Test] public async Task Recompensa_ReducirAnimaciones_QuietaEnSuValorFinal()
        {
            typeof(PantallaMapa).GetField("accesibilidadSistema", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pantalla, new SinAnimaciones());
            AbrirPasos(1); aportes.HasIdo(true); await aportes.Confirmar(); Disponer();
            var r = pantalla.RecompensaVista;
            Assert.AreEqual(1, r.Moneda.style.opacity.value); Assert.AreEqual(0, r.Moneda.style.translate.value.y.value);
            Assert.That(r.Barra.style.width.value.value, Is.EqualTo(100f * 15 / 150).Within(.01));
        }
        [Test] public async Task Recompensa_TalkBackExclusiva_AnuncioFocoYBoton()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            string anuncio = null;
            void Anunciar(string texto) => anuncio = texto;
            AccesibilidadPantalla.Anunciado += Anunciar;
            try
            {
                AbrirPasos(1); aportes.HasIdo(true); await aportes.Confirmar(); Disponer();
                var r = pantalla.RecompensaVista;
                Assert.AreEqual("Has ganado 10 monedas y 15 puntos de experiencia", anuncio);
                Assert.AreSame(r, pantalla.Accesibilidad.Exclusivo);
                Assert.AreSame(r.Titulo, pantalla.Accesibilidad.UltimoFoco);
                CollectionAssert.AreEqual(r.Etiquetas.Select(t => t.text).Concat(new[] { "Volver al mapa" }), pantalla.Accesibilidad.Recorrido());
                Tocar(r.Volver); Assert.IsNull(pantalla.RecompensaVista);
                Assert.IsFalse(pantalla.ModalUbicacionAbierta);
            }
            finally { AccesibilidadPantalla.Anunciado -= Anunciar; }
        }
        // ── Historia 4.9, parte 1: avisos del aporte sin conexión ──
        async Task<TaskCompletionSource<Resultado<bool>>> EnviarSinConexion()
        {
            AbrirPasos(1, _ => Task.CompletedTask); Pulsar("Sí, he ido");
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            await aportes.Confirmar(); Disponer();
            return respuesta;
        }
        [Test] public async Task SinConexion_RecompensaPendiente_YHojaCerrada()
        {
            await EnviarSinConexion();
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("Se sumará al enviarse", pantalla.RecompensaVista.NotaPendiente.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.RecompensaVista.NotaPendiente.style.display.value);
            Assert.AreEqual(1, aportes.Pendientes.Count);
        }
        [Test] public async Task SinConexion_PioneroMuestraRecompensaPendiente()
        {
            var lugar = new Lugar("lugar-1", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);
            LugarEnPanel(lugar);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora,
                _ => Task.CompletedTask, new PriceMap.Adaptadores.Datos.CatalogoConceptosJson());
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Poner(1); pantalla.AbrirPendientes(); aportes.HasIdo(true); aportes.ElegirSugerido("corte-de-pelo");
            await aportes.EnviarOtro(1400); Disponer();
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("Se sumará al enviarse", pantalla.RecompensaVista.NotaPendiente.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.RecompensaVista.NotaPendiente.style.display.value);
        }
        [TestCase("ok", "Tu precio ya está publicado")]
        [TestCase(ErroresServidor.SinPermiso, "No se pudo publicar tu precio: la visita ha caducado")]
        [TestCase(ErroresServidor.Desconocido, "No se pudo enviar tu precio. Puedes repetirlo desde €")]
        public async Task SinConexion_AlResolverse_AvisoConLaHojaCerrada(string salida, string texto)
        {
            var respuesta = await EnviarSinConexion();
            pantalla.RecompensaVista.Cerrar();
            respuesta.SetResult(salida == "ok" ? Resultado<bool>.Exito(true) : Resultado<bool>.Fallo(salida)); Disponer();
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual(texto, pantalla.Toast.Texto.text);
            Assert.IsTrue(pantalla.Toast.Visible); Assert.AreEqual(0, aportes.Pendientes.Count);
            // Otro fallo: la visita vuelve al botón €
            Assert.AreEqual(salida == ErroresServidor.Desconocido ? 1 : 0, visitas.Pendientes.Count);
        }
        async Task<TaskCompletionSource<Resultado<bool>>> TramoSinConexion()
        {
            AbrirBar(_ => Task.CompletedTask); Pulsar("Sí, he ido");
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            await aportes.ElegirTramo(1); Disponer();
            Assert.AreEqual(PasoPregunta.Valorar, aportes.Flujo.Paso);
            return respuesta;
        }
        [Test] public async Task SinConexion_BarSaltarValoracion_RecompensaPendiente()
        {
            await TramoSinConexion(); Pulsar("Saltar");
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("Se sumará al enviarse", pantalla.RecompensaVista.NotaPendiente.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.RecompensaVista.NotaPendiente.style.display.value);
        }
        [Test] public async Task SinConexion_BarPublicadoAlValorar_LuegoGraciasNormal()
        {
            var respuesta = await TramoSinConexion();
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.AreEqual("Tu precio ya está publicado", pantalla.Toast.Texto.text);
            Assert.IsNotNull(pantalla.PreguntaVista); Assert.AreEqual(PasoPregunta.Valorar, aportes.Flujo.Paso);
            Pulsar("Saltar");
            Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual("¡Gracias!", pantalla.RecompensaVista.Titulo.text);
        }
        [Test] public async Task SinConexion_AvisoConOtraPreguntaAbierta()
        {
            var respuesta = await EnviarSinConexion();
            Assert.IsNotNull(pantalla.RecompensaVista);
            var otra = Poner(2); Assert.IsTrue(visitas.AbrirPregunta(otra)); Disponer();
            Assert.IsNotNull(pantalla.PreguntaVista);
            Assert.IsNull(pantalla.RecompensaVista); Assert.AreSame(pantalla.PreguntaVista, pantalla.Accesibilidad.Exclusivo);
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.AreEqual("Tu precio ya está publicado", pantalla.Toast.Texto.text); Assert.IsTrue(pantalla.Toast.Visible);
            Assert.IsNotNull(pantalla.PreguntaVista); Assert.AreEqual(otra, pantalla.PreguntaVista.VisitaId);
        }
        [Test] public async Task SinConexion_RechazoConLaRecompensaAbierta_LaCierraYAvisa()
        {
            var respuesta = await EnviarSinConexion();
            Assert.IsNotNull(pantalla.RecompensaVista);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); Disponer();
            Assert.IsNull(pantalla.RecompensaVista);
            Assert.AreEqual("No se pudo publicar tu precio: la visita ha caducado", pantalla.Toast.Texto.text); Assert.IsTrue(pantalla.Toast.Visible);
        }
        [Test] public async Task SinConexion_PublicadoConLaRecompensaAbierta_ToastEncima()
        {
            var respuesta = await EnviarSinConexion();
            var r = pantalla.RecompensaVista; Assert.IsNotNull(r);
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.AreEqual("Tu precio ya está publicado", pantalla.Toast.Texto.text); Assert.IsTrue(pantalla.Toast.Visible);
            var zona = raiz.Q("zona-segura-toast"); var padre = zona.parent;
            Assert.Greater(padre.IndexOf(zona), padre.IndexOf(raiz.Q("hueco-preguntas")));
            r.Cerrar();
            Assert.AreEqual(padre.IndexOf(raiz.Q("hueco-explicacion")) - 1, padre.IndexOf(zona));
        }
        [Test] public async Task SinConexion_CambioDeCuenta_SinAviso()
        {
            var respuesta = await EnviarSinConexion();
            pantalla.RecompensaVista.Cerrar(); auth.Poner(null); pantalla.Toast.Ocultar(); auth.Poner(CuentasFalsas.Ana);
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.IsFalse(pantalla.Toast.Visible);
            Assert.AreEqual(0, aportes.Pendientes.Count);
        }
        [TestCase(true)] [TestCase(false)] public async Task Error_CaducadaORed(bool caducada)
        {
            AbrirPasos(1); Pulsar("Sí, he ido");
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(caducada ? ErroresServidor.SinPermiso : ErroresServidor.SinConexion));
            await aportes.Confirmar(); Disponer();
            if (caducada)
            {
                Assert.AreEqual("Esta visita ya no admite respuestas", pantalla.PreguntaVista.Titulo.text);
                Assert.AreEqual(1, pantalla.PreguntaVista.Botones.Count); Pulsar("Cerrar"); Assert.IsNull(pantalla.PreguntaVista);
            }
            else
            {
                var error = pantalla.PreguntaVista.TextosPaso.Single(t => t.text == "No se ha podido enviar. Inténtalo de nuevo.");
                Assert.AreSame(error, pantalla.Accesibilidad.UltimoFoco);
                Assert.IsTrue(pantalla.PreguntaVista.Botones.All(b => b.boton.enabledSelf));
            }
        }
        [Test] public async Task Caducada_AndroidCierra()
        {
            AbrirPasos(1); Pulsar("Sí, he ido");
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            await aportes.Confirmar();
            Assert.IsNull(visitas.PreguntaAbierta); Assert.NotNull(pantalla.PreguntaVista);
            pantalla.Atras(); Assert.IsNull(pantalla.PreguntaVista);
        }
        [TestCase(false)] [TestCase(true)] public void LugarDesconocido_ErrorYCerrar_ConservaPendiente(bool android)
        {
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => null, () => ahora);
            string id = Poner(99); visitas.AbrirPregunta(id); Disponer();
            Assert.IsNull(aportes.Flujo); Assert.AreEqual(ErroresServidor.NoEncontrado, aportes.Error);
            Assert.AreEqual(Textos.T(ClavesTexto.PreguntaError), pantalla.PreguntaVista.Titulo.text);
            Assert.IsNull(pantalla.PreguntaVista.Fecha);
            Assert.AreEqual(1, pantalla.PreguntaVista.Botones.Count);
            Assert.AreSame(pantalla.PreguntaVista.MasTarde, pantalla.PreguntaVista.Botones[0].boton);
            Assert.AreEqual("Cerrar", pantalla.PreguntaVista.MasTarde.text);
            if (android) pantalla.Atras(); else Pulsar("Cerrar");
            Assert.IsNull(pantalla.PreguntaVista); Assert.IsNull(visitas.PreguntaAbierta);
            Assert.IsNull(aportes.Error); Assert.IsNull(aportes.Flujo);
            Assert.AreEqual(id, visitas.Pendientes.Single().Id);
        }
        [Test] public async Task OtraVisitaAbiertaAlConfirmar_RecreaTituloYFecha()
        {
            AbrirPasos(1); string segunda = Poner(2, 5);
            var anterior = pantalla.PreguntaVista;
            aportes.PreguntaRespondida += _ => visitas.AbrirPregunta(segunda);
            Pulsar("Sí, he ido"); await aportes.Confirmar(); Disponer();
            Assert.AreEqual(segunda, visitas.PreguntaAbierta.Id);
            Assert.AreNotSame(anterior, pantalla.PreguntaVista);
            Assert.AreEqual(segunda, pantalla.PreguntaVista.VisitaId);
            Assert.AreEqual("¿Has ido a Sitio 2?", pantalla.PreguntaVista.Titulo.text);
            Assert.AreEqual(Textos.Formatear(Textos.T(ClavesTexto.PreguntaVisita), HojaPregunta.Hora(visitas.PreguntaAbierta, true)), pantalla.PreguntaVista.Fecha.text);
        }
        [TestCase(true)] [TestCase(false)] public void Atras_DesdePrecioVuelveASeleccion(bool android)
        {
            AbrirPasos(); Pulsar("Sí, he ido"); Pulsar("Sesión, " + FormatoPrecio.Euros(4000));
            if (android) pantalla.Atras(); else Pulsar("‹ Atrás");
            Assert.AreEqual(PasoPregunta.QueUsaste, aportes.Flujo.Paso);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] public void Aplazar_DesdeCadaPaso(int paso)
        {
            AbrirPasos(); if (paso > 0) Pulsar("Sí, he ido");
            if (paso > 1) Pulsar("Sesión, " + FormatoPrecio.Euros(4000));
            if (paso > 2) Pulsar("No, fueron…");
            Pulsar("Más tarde"); Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual(1, visitas.Pendientes.Count);
        }
        [Test] public void Android_PrimerPasoAplaza()
        { AbrirPasos(); pantalla.Atras(); Assert.IsNull(pantalla.PreguntaVista); Assert.AreEqual(1, visitas.Pendientes.Count); }
        [TestCase(6, 1)] [TestCase(8, 0)] public void Pendientes_SieteDias(int dias, int cantidad)
        { Poner(1, dias * 24); Assert.AreEqual(cantidad, visitas.Pendientes.Count); }
        [Test] public void SinPrecio_EmpiezaEnDiezEuros()
        {
            var lugar = new Lugar("lugar-1", "Sitio 1", "Clínica", default, default, conceptos: new[] {
                new Concepto("sin", "", "Consulta", "", new FuentesPrecio(default)), PruebasFlujoPregunta.Concepto() });
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora);
            Poner(1); pantalla.AbrirPendientes(); Pulsar("Sí, he ido"); Pulsar("Consulta, sin precio aún");
            Assert.AreEqual("¿Cuánto te costó?", pantalla.PreguntaVista.Titulo.text);
            Assert.AreEqual("Consulta", pantalla.PreguntaVista.Explicacion.text);
            Assert.AreEqual(1000, pantalla.PreguntaVista.Valor);
            Assert.AreEqual(FormatoPrecio.Euros(1000), pantalla.PreguntaVista.Numero.text);
            Assert.AreEqual(4, pantalla.PreguntaVista.Botones.Count);
            Assert.AreEqual("PASO 3 DE 3", pantalla.PreguntaVista.Cabecera.text);
        }
        HojaPregunta AbrirOtro()
        {
            AbrirPasos(1); aportes.HasIdo(true); aportes.OtroPrecio(); Disponer(); return pantalla.PreguntaVista;
        }
        void DedoPrecio(EventType tipo, Vector2 punto)
        {
            var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
            using (EventBase e = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema)
                : tipo == EventType.MouseDrag ? PointerMoveEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema))
                raiz.panel.visualTree.SendEvent(e);
            Disponer();
        }
        void ArrastrarPrecio(HojaPregunta h, float desplazamientoDerecha)
        {
            Disponer(); var punto = h.Regla.worldBound.center;
            DedoPrecio(EventType.MouseDown, punto);
            DedoPrecio(EventType.MouseDrag, punto + new Vector2(desplazamientoDerecha, 0));
            DedoPrecio(EventType.MouseUp, punto + new Vector2(desplazamientoDerecha, 0));
        }
        [Test] public void Otro_EntradaYAccesibilidad()
        {
            var h = AbrirOtro(); Assert.AreEqual(4000, h.Valor); Assert.AreEqual(4000, h.Regla.Valor);
            Assert.AreEqual(FormatoPrecio.Euros(4000), h.Numero.text);
            Assert.AreSame(h.Titulo, pantalla.Accesibilidad.UltimoFoco);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Escribir el precio, 40 euros");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Enviar precio");
            Tocar(h.Numero); Assert.AreEqual(DisplayStyle.Flex, h.Campo.style.display.value);
            Assert.AreEqual(TouchScreenKeyboardType.DecimalPad, h.Campo.keyboardType);
        }
        [Test] public void Otro_ArrastrarTresMarcas_NoMueveHoja()
        {
            var h = AbrirOtro(); var antes = h.Contenido.worldBound; var scroll = h.Contenido.scrollOffset;
            ArrastrarPrecio(h, 72); Assert.AreEqual(3700, h.Valor); Assert.AreEqual(FormatoPrecio.Euros(3700), h.Numero.text);
            Assert.AreEqual(antes, h.Contenido.worldBound); Assert.AreEqual(scroll, h.Contenido.scrollOffset);
            Assert.IsNull(raiz.panel.GetCapturingElement(UnityEngine.UIElements.PointerId.touchPointerIdBase));
        }
        [Test] public void Otro_CentimosRedondeanAlEmpezarArrastre()
        {
            var h = AbrirOtro(); h.EditarPrecio(); h.Campo.value = "14,50"; h.TerminarEdicion();
            ArrastrarPrecio(h, 1); Assert.AreEqual(1500, h.Valor);
        }
        [Test] public void Otro_ToqueSinMovimientoConservaCentimos()
        {
            var h = AbrirOtro(); h.EditarPrecio(); h.Campo.value = "14,50"; h.TerminarEdicion();
            int cambios = 0; h.Regla.Cambiado += _ => cambios++;
            Tocar(h.Regla); Assert.AreEqual(1450, h.Valor);
            ArrastrarPrecio(h, 0); Assert.AreEqual(1450, h.Valor);
            Assert.AreEqual(0, cambios);
        }
        [Test] public void Otro_CampoVacioSinAvisoConservaUltimoValido()
        {
            var h = AbrirOtro(); Tocar(h.Numero); h.Campo.value = "14,5"; h.Campo.value = "";
            Assert.AreEqual(Textos.T(ClavesTexto.PreguntaAyudaEscribir), h.Aviso.text);
            Assert.IsFalse(h.Aviso.ClassListContains("pregunta-aviso"));
            Assert.IsFalse(h.Campo.ClassListContains("pregunta-campo-error"));
            Assert.IsFalse(h.Enviar.enabledSelf);
            Tocar(h.Titulo);
            Assert.AreEqual(FormatoPrecio.Euros(1450), h.Numero.text);
            Assert.IsTrue(h.Enviar.enabledSelf);
            Assert.AreEqual(Textos.T(ClavesTexto.PreguntaAyuda), h.Aviso.text);
        }
        // ── Historia 4.10, parte 3: pastillas con precios ya aportados ──
        int siguienteAporte;
        void AportePublico(string concepto, int cent, double diasAtras = 1, string lugar = "lugar-1") =>
            almacen.Poner(AportesPublicosAlmacen.Coleccion(lugar) + "/p" + (siguienteAporte++), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent,
                ["creado"] = ahora.AddDays(-diasAtras),
            });
        static int[] ImportesPastillas(HojaPregunta h) => h.Aportados.Select(p => p.ImporteCent).ToArray();
        [Test] public void Pastillas_TocarPoneImporteSinEnviar()
        {
            AportePublico("sesion", 1450); AportePublico("sesion", 1450, 2); AportePublico("sesion", 1500);
            var h = AbrirOtro();
            CollectionAssert.AreEqual(new[] { 1450, 1500 }, ImportesPastillas(h));
            Assert.AreEqual(2, h.Pastillas.Count);
            Assert.AreEqual(FormatoPrecio.Euros(1450), h.Pastillas[0].Q<Label>("importe").text);
            Assert.AreEqual(DisplayStyle.Flex, h.RotuloPastillas.style.display.value);
            Assert.AreEqual("Lo que pagaron otros clientes", h.RotuloPastillas.text);
            int i = h.Contenido.IndexOf(h.Aviso);
            Assert.AreEqual(i + 1, h.Contenido.IndexOf(h.RotuloPastillas), "Tras el texto de ayuda.");
            Assert.AreEqual(i + 2, h.Contenido.IndexOf(h.FilaPastillas));
            Assert.AreEqual(i + 3, h.Contenido.IndexOf(h.Regla), "Antes de la regla.");
            Assert.GreaterOrEqual(h.Pastillas[0].worldBound.height, 44f - .5f);
            h.EditarPrecio(); h.Campo.value = "12"; h.TerminarEdicion(); Assert.AreEqual(1200, h.Valor);
            Assert.IsFalse(h.PastillaElegida(0));
            int escrituras = almacen.Escrituras.Count;
            Tocar(h.Pastillas[0]);
            Assert.AreEqual(1450, h.Valor); Assert.AreEqual(1450, h.Regla.Valor);
            Assert.AreEqual(FormatoPrecio.Euros(1450), h.Numero.text);
            Assert.IsTrue(h.PastillaElegida(0)); Assert.IsTrue(h.Pastillas[0].ClassListContains("pregunta-pastilla--elegida"));
            Assert.IsFalse(h.Pastillas[1].ClassListContains("pregunta-pastilla--elegida"));
            Assert.AreEqual(DisplayStyle.Flex, h.Pastillas[0].Q("marca").style.display.value);
            Assert.AreEqual(DisplayStyle.None, h.Pastillas[1].Q("marca").style.display.value);
            Assert.IsTrue(h.Enviar.enabledSelf);
            Assert.AreEqual(PasoPregunta.OtroPrecio, aportes.Flujo.Paso, "Tocar no envía.");
            Assert.AreEqual(escrituras, almacen.Escrituras.Count, "Nada escrito.");
            ArrastrarPrecio(h, 48); Assert.AreNotEqual(1450, h.Valor); Assert.IsFalse(h.PastillaElegida(0), "Mover la regla la desmarca.");
        }
        [Test] public void Pastillas_LaDelValorActualSaleMarcada()
        {
            AportePublico("sesion", 4000); AportePublico("sesion", 3800); AportePublico("sesion", 3800);
            var h = AbrirOtro();
            CollectionAssert.AreEqual(new[] { 3800, 4000 }, ImportesPastillas(h));
            Assert.IsTrue(h.PastillaElegida(1)); Assert.IsFalse(h.PastillaElegida(0));
        }
        [Test] public void Pastillas_EscribiendoTerminaLaEdicion()
        {
            AportePublico("sesion", 1450);
            var h = AbrirOtro(); Tocar(h.Numero); h.Campo.value = "12";
            Assert.IsTrue(h.Editando); Assert.AreEqual(1200, h.Valor);
            Tocar(h.Pastillas[0]);
            Assert.IsFalse(h.Editando); Assert.AreEqual(1450, h.Valor); Assert.AreEqual(FormatoPrecio.Euros(1450), h.Numero.text);
            h.EditarPrecio(); h.Campo.value = "13"; Assert.IsFalse(h.PastillaElegida(0), "Escribir otro importe la desmarca.");
        }
        [Test] public void Pastillas_SoloLosDeEsaVariante()
        {
            AportePublico("sesion@con-bono", 3000); AportePublico("sesion", 4100);
            var h = AbrirOtro();
            CollectionAssert.AreEqual(new[] { 4100 }, ImportesPastillas(h));
        }
        [Test] public void Pastillas_FueraDeVentanaYTramosNoSalen()
        {
            AportePublico("sesion", 4100, 200);
            almacen.Poner(AportesPublicosAlmacen.Coleccion("lugar-1") + "/tramo", new Dictionary<string, object>
            {
                ["lugarId"] = "lugar-1", ["conceptoId"] = "sesion", ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = 2000,
                ["creado"] = ahora.AddDays(-1),
            });
            var h = AbrirOtro();
            Assert.IsEmpty(h.Pastillas);
        }
        [Test] public void Pastillas_LlegaUnAporteConElPasoAbierto_ValorYEdicionIntactos()
        {
            AportePublico("sesion", 1450);
            var h = AbrirOtro(); var campo = h.Campo; var regla = h.Regla; var primera = h.Pastillas[0];
            Tocar(h.Numero); h.Campo.value = "13";
            AportePublico("sesion", 1600); AportePublico("sesion", 1600); Disponer();
            Assert.AreSame(h, pantalla.PreguntaVista);
            CollectionAssert.AreEqual(new[] { 1600, 1450 }, ImportesPastillas(h));
            Assert.AreSame(primera, h.Pastillas[0], "Se reutilizan los botones.");
            Assert.AreEqual(FormatoPrecio.Euros(1600), h.Pastillas[0].Q<Label>("importe").text);
            Assert.AreSame(campo, h.Campo); Assert.AreSame(regla, h.Regla);
            Assert.IsTrue(h.Editando); Assert.AreEqual("13", h.Campo.value); Assert.AreEqual(1300, h.Valor);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), FormatoPrecio.Hablado(1450), "TalkBack ya tiene la pastilla nueva.");
        }
        [Test] public void Pastillas_LugarNoVisibleSeEscuchaMientrasLaHojaEstaAbierta()
        {
            var h = AbrirOtro();
            CollectionAssert.Contains(aportesLugares.Escuchados, "lugar-1");
            Assert.IsEmpty(h.Pastillas);
            AportePublico("sesion", 1450); Disponer();
            CollectionAssert.AreEqual(new[] { 1450 }, ImportesPastillas(h));
            Assert.AreEqual(DisplayStyle.Flex, h.FilaPastillas.style.display.value);
            aportes.MasTarde(); Disponer();
            Assert.IsNull(pantalla.PreguntaVista);
            typeof(PantallaMapa).GetMethod("ActualizarAportes", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pantalla, null);
            CollectionAssert.DoesNotContain(aportesLugares.Escuchados, "lugar-1", "Al cerrarla, vuelve la lista normal.");
        }
        [Test] public void Pastillas_SinAportesNiServicio_PasoComoAntes()
        {
            var h = AbrirOtro();
            Assert.IsEmpty(h.Pastillas);
            Assert.AreEqual(DisplayStyle.None, h.RotuloPastillas.style.display.value);
            Assert.AreEqual(DisplayStyle.None, h.FilaPastillas.style.display.value);
            CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Lo que pagaron otros clientes");
            h.ConAportes(() => throw new InvalidOperationException("escucha rota"), () => ahora);
            Assert.IsFalse(h.RefrescarPastillas()); Assert.IsEmpty(h.Pastillas);
            h.ConAportes(null, null);
            Assert.IsFalse(h.RefrescarPastillas()); Assert.IsEmpty(h.Pastillas);
        }
        [Test] public void Pastillas_TalkBackTrasLaAyudaConImporteYEstado()
        {
            AportePublico("sesion", 1450); AportePublico("sesion", 1450); AportePublico("sesion", 1500);
            var h = AbrirOtro();
            var r = pantalla.Accesibilidad.RecorridoConEstado();
            int ayuda = r.FindIndex(x => x.etiqueta == h.Aviso.text);
            int rotulo = r.FindIndex(x => x.etiqueta == "Lo que pagaron otros clientes");
            int primera = r.FindIndex(x => x.etiqueta == FormatoPrecio.Hablado(1450));
            int segunda = r.FindIndex(x => x.etiqueta == FormatoPrecio.Hablado(1500));
            int regla = r.FindIndex(x => x.etiqueta == Textos.T(ClavesTexto.PrecioEtiqueta));
            Assert.That(ayuda >= 0 && rotulo == ayuda + 1 && primera == rotulo + 1 && segunda == primera + 1 && regla > segunda,
                string.Join(" | ", r.Select(x => x.etiqueta)));
            Assert.IsFalse(r[primera].seleccionada);
            Tocar(h.Pastillas[0]);
            r = pantalla.Accesibilidad.RecorridoConEstado();
            Assert.IsTrue(r[primera].seleccionada); Assert.IsFalse(r[segunda].seleccionada);
        }
        [Test] public void Otro_TalkBackReleeNumeroYAviso()
        {
            var lectorAnterior = AccesibilidadPantalla.LectorForzado;
            try
            {
                AccesibilidadPantalla.LectorForzado = () => true;
                var h = AbrirOtro();
                if (UnityEngine.Accessibility.AssistiveSupport.activeHierarchy == null)
                    Assert.Ignore("En este editor no se puede activar una jerarquía de accesibilidad.");
                var numero = pantalla.Accesibilidad.NodoDe(h.Numero);
                var aviso = pantalla.Accesibilidad.NodoDe(h.Aviso);
                Assert.NotNull(numero); Assert.NotNull(aviso);
                ArrastrarPrecio(h, 72);
                Assert.AreEqual("Escribir el precio, 37 euros", numero.label);
                h.EditarPrecio(); h.Campo.value = "0";
                Assert.AreEqual("Escribe un precio mayor que 0", pantalla.Accesibilidad.NodoDe(h.Aviso).label);
            }
            finally { AccesibilidadPantalla.LectorForzado = lectorAnterior; }
        }
        HojaPregunta AbrirOtroConLector()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            return AbrirOtro();
        }
        void Gesto(VisualElement elemento, string evento)
        {
            var nodo = pantalla.Accesibilidad.NodoDe(elemento);
            Assert.NotNull(nodo);
            var campo = nodo.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Single(f => typeof(Delegate).IsAssignableFrom(f.FieldType) && f.Name.Equals(evento, StringComparison.OrdinalIgnoreCase));
            var accion = (Delegate)campo.GetValue(nodo);
            Assert.NotNull(accion); accion.DynamicInvoke();
        }
        [Test] public void Otro_TalkBackNodoAjustable()
        {
            var h = AbrirOtroConLector(); var nodo = pantalla.Accesibilidad.NodoDe(h.Regla);
            Assert.AreEqual(UnityEngine.Accessibility.AccessibilityRole.Slider, nodo.role);
            Assert.AreEqual("Precio", nodo.label); Assert.AreEqual("40 euros", nodo.value);
        }
        [Test] public void Otro_TalkBackSubirReleeSinMoverFoco()
        {
            var h = AbrirOtroConLector(); var a = pantalla.Accesibilidad;
            a.PedirFoco(h.Regla); var nodo = a.NodoDe(h.Regla);
            Gesto(h.Regla, "incremented");
            Assert.AreEqual(4100, h.Valor); Assert.AreEqual("41 euros", nodo.value);
            Assert.AreSame(nodo, a.NodoDe(h.Regla)); Assert.AreSame(h.Regla, a.UltimoFoco);
        }
        [TestCase("1", "decremented", 100)]
        [TestCase("14,50", "incremented", 1500)]
        [TestCase("14,50", "decremented", 1400)]
        [TestCase("0,50", "incremented", 100)]
        [TestCase("0,50", "decremented", 100)]
        [TestCase("100000", "incremented", 10000000)]
        public void Otro_TalkBackRedondeoYLimites(string precio, string gesto, int esperado)
        {
            var h = AbrirOtroConLector(); h.EditarPrecio(); h.Campo.value = precio; h.TerminarEdicion();
            Gesto(h.Regla, gesto); Assert.AreEqual(esperado, h.Valor);
            Assert.AreEqual(FormatoPrecio.Hablado(esperado), pantalla.Accesibilidad.NodoDe(h.Regla).value);
        }
        [TestCase("14,50", "14 euros con 50 c\u00e9ntimos")]
        [TestCase("1", "1 euro")]
        [TestCase("14,01", "14 euros con 1 c\u00e9ntimo")]
        [TestCase("14", "14 euros")]
        [TestCase("0,50", "50 céntimos")]
        [TestCase("0,01", "1 céntimo")]
        public void Otro_TalkBackPrecioHablado(string precio, string hablado)
        {
            var h = AbrirOtroConLector(); h.EditarPrecio(); h.Campo.value = precio; h.TerminarEdicion();
            Assert.AreEqual(hablado, pantalla.Accesibilidad.NodoDe(h.Regla).value);
            Assert.AreEqual("Escribir el precio, " + hablado, pantalla.Accesibilidad.NodoDe(h.Numero).label);
        }
        [Test] public void Otro_TalkBackAbrirCampoConFocoYValor()
        {
            var h = AbrirOtroConLector(); Gesto(h.Numero, "invoked");
            Assert.IsTrue(h.Editando); Assert.AreSame(h.Campo, pantalla.Accesibilidad.Enfocado);
            Assert.IsNull(pantalla.Accesibilidad.NodoDe(h.Numero)); Assert.IsNull(pantalla.Accesibilidad.NodoDe(h.Regla));
            var campo = pantalla.Accesibilidad.NodoDe(h.Campo);
            Assert.AreEqual("Precio", campo.label); Assert.AreEqual("40", campo.value);
            h.Campo.value = ""; Assert.AreEqual("vac\u00edo", campo.value);
            h.Campo.value = "14,50"; Assert.AreEqual("14,50", campo.value);
        }
        [Test] public void Otro_TalkBackHechoDevuelveFoco()
        {
            var h = AbrirOtroConLector(); Gesto(h.Numero, "invoked");
            using (var e = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return })) h.Campo.SendEvent(e);
            Assert.IsFalse(h.Editando); Assert.AreSame(h.Numero, pantalla.Accesibilidad.Enfocado);
            Assert.NotNull(pantalla.Accesibilidad.NodoDe(h.Regla)); Assert.NotNull(pantalla.Accesibilidad.NodoDe(h.Numero));
            Assert.IsNull(pantalla.Accesibilidad.NodoDe(h.Campo));
        }
        [Test] public void Otro_TalkBackAvisosSoloAlAparecerOCambiar()
        {
            var h = AbrirOtroConLector(); var anuncios = new List<string>();
            AccesibilidadPantalla.AnuncioPedido += anuncios.Add;
            try
            {
                h.EditarPrecio(); h.Campo.value = "0"; h.Campo.value = "abc";
                h.Campo.value = "200000"; h.Campo.value = "300000";
                h.Campo.value = "14"; h.Campo.value = "0"; h.Campo.value = ""; h.TerminarEdicion();
                CollectionAssert.AreEqual(new[] { "Escribe un precio mayor que 0", "Ese precio es demasiado alto", "Escribe un precio mayor que 0" }, anuncios);
            }
            finally { AccesibilidadPantalla.AnuncioPedido -= anuncios.Add; }
        }
        [Test] public async Task Otro_TalkBackEnviandoNoAjustaNiActivaBotones()
        {
            var h = AbrirOtroConLector(); int envios = 0;
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderLote = () => { envios++; return respuesta.Task; };
            Gesto(h.Enviar, "invoked"); Assert.IsTrue(aportes.Enviando);
            Gesto(h.Regla, "incremented"); Gesto(h.Regla, "decremented");
            foreach (var b in h.Botones) Assert.IsFalse(b.boton.enabledInHierarchy, b.anuncio);
            foreach (var b in h.Botones.ToArray()) Gesto(b.boton, "invoked");
            Assert.AreEqual(4000, h.Valor); Assert.AreEqual(1, envios);
            Assert.IsFalse(h.Editando); Assert.AreSame(h, pantalla.PreguntaVista);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            for (int i = 0; i < 100 && pantalla.PreguntaVista != null; i++) await Task.Delay(10);
            Assert.IsNull(pantalla.PreguntaVista);
        }
        [Test] public void Otro_TalkBackMasTardeConCampoNoDejaFocoEnHojaQuitada()
        {
            var h = AbrirOtroConLector(); Gesto(h.Numero, "invoked"); Assert.IsTrue(h.Editando);
            Gesto(h.MasTarde, "invoked");
            Assert.AreNotSame(h, pantalla.PreguntaVista);
            h.TerminarEdicion(); // por si el campo no perdió el foco al quitar la hoja
            var enfocado = pantalla.Accesibilidad.Enfocado;
            Assert.IsFalse(enfocado != null && (enfocado == h || h.Contains(enfocado)));
        }
        [Test] public async Task Otro_TalkBackOrdenConYSinError()
        {
            var h = AbrirOtroConLector();
            void Comprobar()
            {
                var esperado = new List<string> { h.Botones[0].anuncio, h.MasTarde.text, h.Cabecera.text, h.Titulo.text,
                    h.Explicacion.text, h.AnuncioNumero, h.Aviso.text, "Precio" };
                if (h.ErrorEnvio != null) esperado.Add(h.ErrorEnvio.text);
                esperado.Add(h.Enviar.text);
                CollectionAssert.AreEqual(esperado, pantalla.Accesibilidad.Recorrido());
            }
            Comprobar();
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            await aportes.EnviarOtro(h.Valor); Comprobar();
        }
        [TestCase("3", 120, 100)] [TestCase("100000", -120, 10000000)]
        public void Otro_Limites(string texto, float desplazamiento, int esperado)
        {
            var h = AbrirOtro(); h.EditarPrecio(); h.Campo.value = texto; h.TerminarEdicion();
            ArrastrarPrecio(h, desplazamiento); Assert.AreEqual(esperado, h.Valor);
        }
        [Test] public void Otro_EscribirCentimosYHecho()
        {
            var h = AbrirOtro(); Tocar(h.Numero); Assert.IsTrue(TecladoAndroid.Pasados); h.Campo.value = "14,5";
            Assert.AreEqual(1450, h.Regla.Valor);
            using (var e = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return })) h.Campo.SendEvent(e);
            Assert.AreEqual(FormatoPrecio.Euros(1450), h.Numero.text); Assert.AreEqual(DisplayStyle.None, h.Campo.style.display.value);
            Assert.IsFalse(TecladoAndroid.Pasados);
        }
        [TestCase("0", "Escribe un precio mayor que 0")]
        [TestCase("abc", "Escribe un precio mayor que 0")]
        [TestCase("200000", "Ese precio es demasiado alto")]
        public void Otro_AvisoYUltimoValido(string texto, string aviso)
        {
            var h = AbrirOtro(); h.EditarPrecio(); Assert.IsTrue(TecladoAndroid.Pasados); h.Campo.value = "14,5"; h.Campo.value = texto;
            Assert.AreEqual(aviso, h.Aviso.text); Assert.IsFalse(h.Enviar.enabledSelf);
            Assert.IsTrue(h.Campo.ClassListContains("pregunta-campo-error"));
            Tocar(h.Titulo); Assert.AreEqual(FormatoPrecio.Euros(1450), h.Numero.text);
            Assert.AreEqual(DisplayStyle.None, h.Campo.style.display.value);
            Assert.IsFalse(TecladoAndroid.Pasados);
            Assert.IsTrue(h.Enviar.enabledSelf);
            Assert.AreEqual(Textos.T(ClavesTexto.PreguntaAyuda), h.Aviso.text);
            Assert.IsFalse(h.Campo.ClassListContains("pregunta-campo-error"));
        }
        [Test] public async Task Otro_EnviarConservaValorYBloqueaHastaGracias()
        {
            var h = AbrirOtro(); ArrastrarPrecio(h, 72);
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Tocar(h.Enviar); Disponer(); Assert.IsTrue(aportes.Enviando); Assert.AreEqual(3700, h.Valor);
            Assert.IsFalse(h.Regla.enabledSelf); Assert.IsFalse(h.Campo.enabledSelf);
            Assert.IsTrue(h.Botones.All(b => !b.boton.enabledSelf)); Assert.AreEqual("Enviando\u2026", h.Enviar.text);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            for (int i = 0; i < 100 && pantalla.PreguntaVista != null; i++) await Task.Delay(10);
            Assert.IsNull(pantalla.PreguntaVista); Assert.IsNotNull(pantalla.RecompensaVista);
            Assert.AreEqual(3700, almacen.Escrituras.Single(e => e.ruta.StartsWith("lugares/lugar-1/aportes/")).campos["importeCent"]);
        }
        [Test] public async Task Otro_ErrorConservaYPermiteReintentar()
        {
            var h = AbrirOtro(); ArrastrarPrecio(h, 72);
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            await aportes.EnviarOtro(h.Valor); Disponer();
            Assert.AreEqual(3700, h.Valor); Assert.NotNull(h.ErrorEnvio); Assert.IsTrue(h.Enviar.enabledSelf); Assert.IsTrue(h.Regla.enabledSelf);
            Assert.IsTrue(h.Campo.enabledSelf); Assert.IsTrue(h.Numero.enabledSelf);
            almacen.ResponderLote = null; Tocar(h.Enviar); Assert.IsNull(pantalla.PreguntaVista);
        }
        [Test] public void Otro_SubirBajarUnEuroYLimites()
        {
            var h = AbrirOtro(); h.EditarPrecio(); h.Campo.value = "14,5"; h.TerminarEdicion();
            h.Regla.Subir(); Assert.AreEqual(1500, h.Valor); h.Regla.Bajar(); Assert.AreEqual(1400, h.Valor);
            h.Regla.Valor = ParametrosNegocio.AporteMaximoCent; h.Regla.Subir(); Assert.AreEqual(ParametrosNegocio.AporteMaximoCent, h.Valor);
            h.Regla.Valor = 100; h.Regla.Bajar(); Assert.AreEqual(100, h.Valor);
        }
        [Test] public void Otro_FuenteDobleEnviarAlcanzable()
        {
            var h = AbrirOtro(); EscalaFuente.Forzada = () => 2f; EscalaFuente.Aplicar(h, 2f); Disponer();
            h.Contenido.ScrollTo(h.Enviar); Disponer();
            Assert.LessOrEqual(h.Enviar.worldBound.yMax, h.Contenido.contentViewport.worldBound.yMax + 1);
            Assert.GreaterOrEqual(h.Enviar.worldBound.yMin, h.Contenido.contentViewport.worldBound.yMin - 1);
            Assert.AreEqual(88, h.Numero.resolvedStyle.fontSize);
        }
        [Test] public void Otro_AtrasReinicia()
        {
            var h = AbrirOtro(); ArrastrarPrecio(h, 72); pantalla.Atras(); aportes.OtroPrecio();
            Assert.AreEqual(4000, pantalla.PreguntaVista.Valor);
        }

        [Test] public void ServicioCreadoConHojaAbierta_SeEngancha()
        {
            Poner(1); pantalla.AbrirPendientes();
            var lugar = PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto());
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora);
            Disponer(); Pulsar("Sí, he ido"); Assert.AreEqual(PasoPregunta.TeCosto, aportes.Flujo.Paso);
            Assert.AreEqual("PASO 2 DE 2", pantalla.PreguntaVista.Cabecera.text);
        }
        [Test] public void Opciones200_FinalAlcanzable()
        {
            EscalaFuente.Forzada = () => 2f; AbrirPasos(); Pulsar("Sí, he ido"); Disponer();
            var vista = pantalla.PreguntaVista; var ultimo = vista.Botones.Last().boton;
            vista.Contenido.ScrollTo(ultimo); Disponer();
            Assert.LessOrEqual(ultimo.worldBound.yMax, vista.Contenido.contentViewport.worldBound.yMax + 1);
            Assert.GreaterOrEqual(ultimo.worldBound.height, 48);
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
            Assert.AreEqual("¿Has ido a Sitio 1?", pantalla.PreguntaVista.Titulo.text);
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
            Assert.AreEqual(atribucion.style.bottom, raiz.Q("boton-creditos").style.bottom);
            pantalla.ZonasControles();
            CollectionAssert.Contains(pantalla.ZonasOcupadas, pantalla.BotonPreguntas.worldBound);
            pantalla.AbrirFicha(new Lugar("uno", "Uno", "Bar", Plantilla.Hosteleria, Punto(600))); Disponer();
            Assert.IsFalse(pantalla.BotonPreguntasVisible);
            Assert.AreEqual(Llano(), atribucion.style.bottom.value.value, .01f);
            Assert.AreEqual(atribucion.style.bottom, raiz.Q("boton-creditos").style.bottom);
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
            string vieja = Poner(1, 167.5); Poner(2); Poner(3); Tocar(pantalla.BotonPreguntas);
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
            Poner(1, 167); Poner(2); Tocar(pantalla.BotonPreguntas);
            ahora = ahora.AddHours(2); visitas.Revisar(); Assert.AreEqual(1, pantalla.PendientesVista.Filas.Count);
            ahora = ahora.AddHours(168); visitas.Revisar(); Assert.IsNull(pantalla.PendientesVista);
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
            var culturaAnterior = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ar-SA");
                var antigua = hoy.AddDays(-3);
                Assert.AreEqual(antigua.ToString("dd/MM/yyyy, HH:mm", System.Globalization.CultureInfo.GetCultureInfo("es-ES")),
                    HojaPregunta.Hora(new Visita("uno", antigua.ToUniversalTime())));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = culturaAnterior; }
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
