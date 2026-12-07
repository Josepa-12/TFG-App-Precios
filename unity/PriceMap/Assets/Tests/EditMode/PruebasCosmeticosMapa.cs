using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Lo equipado en la tienda, en el mapa (historia 5.2): una prueba por fila de la matriz. El marcador de la posición en
    /// un panel del tamaño del móvil (colores resueltos de la hoja de estilos), la línea de la ruta en el MapaVectorial real
    /// (colores, trazos, aproximada, alternativas, tema y zoom) y la pantalla con el progreso real sobre un almacén en
    /// memoria (equipar, otro dispositivo, sesión, negocio, «Cómo llegar» y navegando sin quitar ni recalcular la ruta).
    /// </summary>
    public class PruebasCosmeticosMapa
    {
        [TestCase(0f, 0)] [TestCase(2.49f, 0)] [TestCase(2.5f, 1)]
        [TestCase(90f, 18)] [TestCase(180f, 36)] [TestCase(270f, 54)]
        [TestCase(359f, 0)] [TestCase(-5f, 71)] [TestCase(720f, 0)]
        [TestCase(-2.500001f, 0)]
        public void Coche_RumboMasCercano(float rumbo, int indice) => Assert.AreEqual(indice, ImagenCoche.Indice(rumbo));

        [Test] public void Coche_AtlasSinCompresion_YResolucionTriple()
        {
            var textura = Resources.Load<Texture2D>("CocheAtlas");
            Assert.NotNull(textura);
            Assert.AreEqual(3072, textura.width); Assert.AreEqual(1536, textura.height);
            var importador = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(textura));
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importador.textureCompression);
            Assert.False(importador.mipmapEnabled);
        }

        [TestCase(false)] [TestCase(true)]
        public void Coche_Navegacion_SinRumbo_SinSenal_YVolverAlPunto(bool sinSenal)
        {
            var m = new MarcadorPosicion();
            var mapa = new MapaFalso();
            m.PonerAspecto(CatalogoCosmeticos.PosicionCoche);
            m.Actualizar(mapa, Cabildo, null, 1, Screen.width, Screen.height, true, null, sinSenal);
            Assert.True(m.CocheVisible); Assert.False(m.FlechaVisible); Assert.False(m.ConoVisible);
            Assert.AreEqual(DisplayStyle.None, m.Disco.style.display.value);
            Assert.AreEqual(DisplayStyle.None, m.Punto.style.display.value);
            Assert.AreEqual(0, m.Coche.Fotograma);
            if (sinSenal) Assert.AreEqual(MarcadorPosicion.OpacidadSinSenal, m.style.opacity.value);
            var posicion = m.Posicion;
            m.Actualizar(mapa, Cabildo, null, 1, Screen.width, Screen.height, true, 92, sinSenal);
            Assert.AreEqual(18, m.Coche.Fotograma); Assert.AreEqual(posicion, m.Posicion);
            m.Actualizar(mapa, Cabildo, null, 1, Screen.width, Screen.height);
            Assert.False(m.CocheVisible); Assert.AreEqual(DisplayStyle.Flex, m.Punto.style.display.value);
            m.PonerAspecto(CatalogoCosmeticos.PosicionClasica);
            m.Actualizar(mapa, Cabildo, null, 1, Screen.width, Screen.height, true);
            Assert.True(m.FlechaVisible); Assert.False(m.CocheVisible);
        }

        static readonly DateTime Ahora = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        static readonly Coordenada Cabildo = new Coordenada(36.7779, -6.3528);
        static readonly Coordenada Destino = new Coordenada(36.78060, -6.34945);
        static readonly string RutaUsuario = ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid);
        const double MetrosPorGrado = Coordenada.RadioTierraMetros * Math.PI / 180.0;

        static string T(string clave) => PrepararInterfaz.TextosEs[clave];

        /// <summary>Punto a esos metros al norte y al este del Cabildo.</summary>
        static Coordenada M(double norte, double este) =>
            new Coordenada(Cabildo.Latitud + norte / MetrosPorGrado,
                Cabildo.Longitud + este / (MetrosPorGrado * Math.Cos(Cabildo.Latitud * Math.PI / 180.0)));

        static Ruta RutaEle() =>
            new Ruta(new[] { M(0, 0), M(450, 0), M(450, 150) }, 600, 360, new[]
            {
                new Maniobra(TipoManiobra.Salida, "Diríjase al norte por Calle Ancha.", M(0, 0), 450),
                new Maniobra(TipoManiobra.Derecha, "Gire a la derecha hacia Calle Regina.", M(450, 0), 150),
                new Maniobra(TipoManiobra.Llegada, "Ha llegado a su destino.", M(450, 150), 0),
            });

        static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        static void Igual(Color esperado, Color real, string mensaje = "")
        {
            Assert.AreEqual(esperado.r, real.r, .01f, mensaje + " (r)");
            Assert.AreEqual(esperado.g, real.g, .01f, mensaje + " (g)");
            Assert.AreEqual(esperado.b, real.b, .01f, mensaje + " (b)");
            Assert.AreEqual(esperado.a, real.a, .01f, mensaje + " (a)");
        }

        static readonly Color Dorado = Hex("#E3B23C"), DoradoBorde = Hex("#A87A12"), Neon = Hex("#22D3EE");
        static readonly Color DoradoCono = new Color(227f / 255f, 178f / 255f, 60f / 255f, .28f);
        static readonly Color NeonCono = new Color(34f / 255f, 211f / 255f, 238f / 255f, .28f);
        static readonly Color NeonBrillo = new Color(34f / 255f, 211f / 255f, 238f / 255f, .25f);

        // ───────────────────────── Falsos ─────────────────────────

        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        sealed class SistemaClaro : ITemaSistema { public bool EsOscuro => false; }

        sealed class AccesibilidadFalsa : IAccesibilidadSistema { public bool AnimacionesQuitadas { get; set; } }

        /// <summary>Mapa falso: todo cae en el centro de la pantalla; anota la ruta que se dibuja y su aspecto.</summary>
        sealed class MapaFalso : IMapa
        {
            public void Centrar(Coordenada destino) { }
            public void Centrar(Coordenada destino, PuntoPantalla enPantalla) { }
            public void AplicarTema(Tema tema) { }
            public void Acercar() { }
            public void Alejar() { }
            public PuntoPantalla Proyectar(Coordenada punto) => new PuntoPantalla(Screen.width / 2f, Screen.height / 2f, 300f);
            public IReadOnlyList<PuntoInteres> PuntosInteres => Array.Empty<PuntoInteres>();
            public event Action PuntosInteresCambiados { add { } remove { } }
            public float DistanciaCamara => 900f;
            public float Giro { get; set; }
            public Coordenada Centro => default;
            public void OrientarNorte() { }
            public event Action<PuntoPantalla> Toque { add { } remove { } }
            public event Action<PuntoPantalla> PulsacionLarga { add { } remove { } }
            public Coordenada? Desproyectar(PuntoPantalla punto) => null;
            public int Dibujadas, Quitadas;
            public IReadOnlyList<Coordenada> Linea;
            public void MostrarRuta(IReadOnlyList<Coordenada> puntos, bool aproximada = false) { Dibujadas++; Linea = puntos; }
            public void QuitarRuta() { Quitadas++; Linea = null; }
            public void Encuadrar(IReadOnlyList<Coordenada> puntos, RectPantalla libre) { }
            public void Seguir(Coordenada posicion, float giro, float inclinacion, float distancia, PuntoPantalla enPantalla, bool animado) { }
            public void DejarDeSeguir() { }
            public event Action GestoUsuario { add { } remove { } }
            public string Aspecto = "(sin poner)";
            public void PonerAspectoRuta(string id) => Aspecto = id;
        }

        sealed class UbicacionFalsa : IUbicacion
        {
            public EstadoUbicacion Estado { get; set; } = EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; set; }
            public float? Rumbo { get; set; }
            public event Action Cambiado { add { } remove { } }
            public int Lecturas => 1;
            public void PedirPermiso() { }
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() { }
            public bool RutaActiva { get; private set; }
            public bool RutaSoloPrimerPlano => false;
            public Resultado<bool> IniciarRuta(string texto) { RutaActiva = true; return Resultado<bool>.Exito(true); }
            public void ActualizarNotificacion(string texto) { }
            public void TerminarRuta() => RutaActiva = false;
        }

        sealed class Peticion
        {
            public ModoViaje Modo;
            public TaskCompletionSource<Resultado<Ruta>> Tcs;
            public void Responder(Ruta ruta) => Tcs.TrySetResult(Resultado<Ruta>.Exito(ruta));
        }

        sealed class RutasFalsas : IRutas
        {
            public readonly List<Peticion> Peticiones = new List<Peticion>();

            public Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo, CancellationToken ct)
            {
                var p = new Peticion { Modo = modo, Tcs = new TaskCompletionSource<Resultado<Ruta>>() };
                Peticiones.Add(p);
                ct.Register(() => p.Tcs.TrySetCanceled());
                return p.Tcs.Task;
            }

            public Peticion De(ModoViaje modo) => Peticiones.Last(p => p.Modo == modo);
        }

        static Task Nunca(TimeSpan duracion, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<bool>();
            ct.Register(() => tcs.TrySetCanceled());
            return tcs.Task;
        }

        SynchronizationContext contextoAntes;

        [SetUp]
        public void Preparar()
        {
            contextoAntes = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // las continuaciones corren al responder
            Textos.Forzados = T;
        }

        [TearDown]
        public void Limpiar()
        {
            progreso?.Dispose();
            progreso = null;
            if (objeto != null) Object.DestroyImmediate(objeto);
            objeto = null;
            if (objetoPanel != null) Object.DestroyImmediate(objetoPanel);
            objetoPanel = null;
            if (ajustesPanel != null) Object.DestroyImmediate(ajustesPanel);
            ajustesPanel = null;
            if (textura != null) { textura.Release(); Object.DestroyImmediate(textura); }
            textura = null;
            if (objMapa != null) Object.DestroyImmediate(objMapa);
            objMapa = null;
            if (objCamara != null)
            {
                Object.DestroyImmediate(objCamara);
                Geo.LatitudOrigen = latAntes; Geo.LongitudOrigen = lonAntes;
            }
            objCamara = null;
            Textos.Forzados = null;
            AccesibilidadPantalla.LectorForzado = null;
            SynchronizationContext.SetSynchronizationContext(contextoAntes);
        }

        // ───────────────────────── Marcador de la posición en un panel ─────────────────────────

        GameObject objetoPanel;
        PanelSettings ajustesPanel;
        RenderTexture textura;
        VisualElement raizPanel;

        MarcadorPosicion MarcadorEnPanel(string aspecto)
        {
            textura = new RenderTexture(1080, 2400, 0);
            ajustesPanel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustesPanel.targetTexture = textura;
            ajustesPanel.scaleMode = PanelScaleMode.ConstantPixelSize;
            ajustesPanel.scale = 2.75f;
            objetoPanel = new GameObject("Panel del móvil");
            objetoPanel.SetActive(false);
            var documento = objetoPanel.AddComponent<UIDocument>();
            documento.panelSettings = ajustesPanel;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objetoPanel.SetActive(true);
            raizPanel = documento.rootVisualElement;
            var m = new MarcadorPosicion();
            raizPanel.Q("capa-posicion").Add(m);
            m.PonerAspecto(aspecto);
            return m;
        }

        void Disponer() => raizPanel.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raizPanel.panel, null);

        void Oscuro(bool oscuro) { raizPanel.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", oscuro); Disponer(); }

        [TestCase(false)] [TestCase(true)]
        public void Coche_EnPanel_TamanoCentroImagenYGiro(bool oscuro)
        {
            var m = MarcadorEnPanel(CatalogoCosmeticos.PosicionCoche);
            Assert.IsNull(m.Coche.image, "Equipar sin mostrar no carga la imagen.");
            Poner(m, false);
            Assert.IsNull(m.Coche.image, "A pie tampoco se carga.");
            m.Actualizar(new MapaFalso { Giro = 90f }, Cabildo, null, 1f, 4000f, 4000f, true, 90f);
            Oscuro(oscuro);
            Assert.AreEqual(0, m.Coche.Fotograma);
            Assert.NotNull(m.Coche.image);
            Assert.AreEqual(75.56f, m.Coche.resolvedStyle.width, .5f);
            Assert.AreEqual(75.56f, m.Coche.resolvedStyle.height, .5f);
            var origen = m.LocalToWorld(Vector2.zero);
            Assert.AreEqual(origen.x, m.Coche.worldBound.center.x, .5f);
            Assert.AreEqual(origen.y, m.Coche.worldBound.center.y, .5f);
        }

        [TestCase(0f, 0f, 5f / 6f)]
        [TestCase(90f, .5f, 4f / 6f)]
        [TestCase(355f, 11f / 12f, 0f)]
        public void Coche_UvDelRumbo(float rumbo, float x, float y)
        {
            var imagen = new ImagenCoche { Rumbo = rumbo };
            Assert.IsNull(imagen.image);
            Assert.AreEqual(x, imagen.uv.x, .00001f);
            Assert.AreEqual(y, imagen.uv.y, .00001f);
            Assert.AreEqual(1f / 12f, imagen.uv.width, .00001f);
            Assert.AreEqual(1f / 6f, imagen.uv.height, .00001f);
        }

        static void Poner(MarcadorPosicion m, bool flecha, bool atenuado = false) =>
            m.Actualizar(new MapaFalso(), Cabildo, 30f, 1f, 4000f, 4000f, flecha, 0f, atenuado);

        [Test]
        public void PosicionDorada_APie_CirculoYConoDorados()
        {
            var m = MarcadorEnPanel(CatalogoCosmeticos.PosicionDorada);
            Poner(m, flecha: false);
            Disponer();
            Assert.IsTrue(m.Visible && m.ConoVisible);
            Assert.AreEqual(CatalogoCosmeticos.PosicionDorada, m.Aspecto);
            Assert.IsTrue(m.ClassListContains(MarcadorPosicion.ClaseDorada));
            Igual(Dorado, m.Punto.resolvedStyle.backgroundColor, "Círculo dorado.");
            Igual(Color.white, m.Punto.resolvedStyle.borderTopColor, "Con su borde blanco.");
            Igual(DoradoCono, m.Cono.resolvedStyle.color, "Cono dorado al 28 %.");
            Assert.AreEqual(DisplayStyle.None, m.Halo.resolvedStyle.display, "Sin halo.");
        }

        [Test]
        public void PosicionNeon_EnCoche_FlechaNeonConHaloSobreElDiscoBlanco()
        {
            var m = MarcadorEnPanel(CatalogoCosmeticos.PosicionNeon);
            Poner(m, flecha: true);
            Disponer();
            Assert.IsTrue(m.FlechaVisible);
            Igual(Neon, m.Flecha.resolvedStyle.color, "Flecha neón.");
            Igual(Color.white, m.Disco.resolvedStyle.backgroundColor, "El disco blanco sigue.");
            Assert.AreEqual(DisplayStyle.Flex, m.Halo.resolvedStyle.display, "Con halo.");
            Igual(NeonBrillo, m.Halo.resolvedStyle.backgroundColor, "Halo --color-cosmetico-neon-brillo.");
            Assert.AreEqual(60f, m.Halo.resolvedStyle.width, .5f, "El halo rodea el disco de 48.");
            Assert.Greater(m.Halo.resolvedStyle.width, m.Disco.resolvedStyle.width);
            Assert.AreEqual(1f, m.Halo.resolvedStyle.opacity, 1e-3f);

            // Sin señal en coche: el halo se atenúa con el disco
            Poner(m, flecha: true, atenuado: true);
            Disponer();
            Assert.AreEqual(MarcadorPosicion.OpacidadDiscoSinSenal, m.Halo.resolvedStyle.opacity, 1e-3f, "Halo al 70 %, como el disco.");
            Assert.AreEqual(MarcadorPosicion.OpacidadDiscoSinSenal, m.Disco.resolvedStyle.opacity, 1e-3f);
            Poner(m, flecha: true);
            Disponer();
            Assert.AreEqual(1f, m.Halo.resolvedStyle.opacity, 1e-3f, "Con señal, entero.");

            // A pie: el halo baja a 40 y el círculo y el cono, neón
            Poner(m, flecha: false);
            Disponer();
            Assert.AreEqual(40f, m.Halo.resolvedStyle.width, .5f);
            Igual(Neon, m.Punto.resolvedStyle.backgroundColor, "Círculo neón.");
            Igual(NeonCono, m.Cono.resolvedStyle.color, "Cono neón.");
            Assert.IsTrue(m.IndexOf(m.Halo) < m.IndexOf(m.Punto) && m.IndexOf(m.Halo) < m.IndexOf(m.Disco), "El halo, debajo.");
        }

        [Test]
        public void SinSenal_PosicionDorada_AtenuadoComoHoyYSigueDorada()
        {
            var m = MarcadorEnPanel(CatalogoCosmeticos.PosicionDorada);
            Poner(m, flecha: true, atenuado: true);
            Disponer();
            Assert.IsTrue(m.ClassListContains(MarcadorPosicion.ClaseSinSenal));
            Assert.AreEqual(MarcadorPosicion.OpacidadDiscoSinSenal, m.Disco.resolvedStyle.opacity, 1e-3f, "El disco al 70 %.");
            Assert.AreEqual(1f, m.resolvedStyle.opacity, 1e-3f);
            Igual(Dorado, m.Flecha.resolvedStyle.color, "Sin señal la flecha sigue dorada.");

            Poner(m, flecha: false, atenuado: true);
            Disponer();
            Assert.AreEqual(MarcadorPosicion.OpacidadSinSenal, m.resolvedStyle.opacity, 1e-3f, "A pie, todo al 40 %.");
            Igual(Dorado, m.Punto.resolvedStyle.backgroundColor, "Sigue dorada.");
        }

        [Test]
        public void CambioDeTema_PosicionIgualEnLosDosTemas_YLaClasicaComoHoy()
        {
            var m = MarcadorEnPanel(CatalogoCosmeticos.PosicionDorada);
            Poner(m, flecha: true);
            Oscuro(true);
            Igual(Dorado, m.Flecha.resolvedStyle.color, "Dorada también en oscuro.");
            m.PonerAspecto(CatalogoCosmeticos.PosicionClasica);
            Disponer();
            Igual(Hex("#4C7DFF"), m.Flecha.resolvedStyle.color, "La clásica, la del tema oscuro.");
            Assert.IsFalse(m.ClassListContains(MarcadorPosicion.ClaseDorada));
            m.PonerAspecto("posicion/arcoiris");
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, m.Aspecto, "Lo desconocido, la clásica.");
        }

        // ───────────────────────── Línea de la ruta en el MapaVectorial real ─────────────────────────

        GameObject objCamara, objMapa;
        CamaraMapa camara;
        double latAntes, lonAntes;

        MapaVectorial MapaReal()
        {
            latAntes = Geo.LatitudOrigen; lonAntes = Geo.LongitudOrigen;
            Geo.LatitudOrigen = Cabildo.Latitud; Geo.LongitudOrigen = Cabildo.Longitud;
            objCamara = new GameObject("Cámara de prueba", typeof(Camera));
            camara = objCamara.AddComponent<CamaraMapa>();
            camara.distancia = 300f;
            objMapa = new GameObject("Mapa de prueba");
            var real = objMapa.AddComponent<MapaVectorial>();
            real.sombras = false; // Update no toca QualitySettings
            return real;
        }

        // La esquina cae a mitad de un trazo (400 m), lejos de sus extremos
        static readonly Coordenada[] Linea = { M(0, 0), M(400, 0), M(400, 150) };

        static void FotogramaDe(MapaVectorial m) =>
            typeof(MapaVectorial).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, null);

        static Mesh Malla(MapaVectorial m, string pieza) =>
            m.ObjetoRuta.transform.Find(pieza).GetComponent<MeshFilter>().sharedMesh;

        static List<Vector3> Mundo(IEnumerable<Coordenada> puntos) => puntos.Select(c => Geo.ALocal(c.Latitud, c.Longitud)).ToList();

        [Test]
        public void RutaContinua_UnionesYExtremosConDiscosDe32Lados()
        {
            var real = MapaReal();
            ((IMapa)real).MostrarRuta(Linea);
            var malla = Malla(real, "Borde de la ruta");
            int puntos = Mundo(Linea).Count;
            int tramos = puntos - 1;
            // Una cinta de 4 vértices por tramo y un disco (centro + 32) en cada punto
            Assert.AreEqual(4 * tramos + 33 * puntos, malla.vertexCount, "Discos de 32 lados en la ruta.");
            var v = malla.vertices;
            float r = real.AnchoRuta / 2f;
            for (int i = 1; i <= MapaVectorial.LadosDiscoRuta; i++)
                Assert.AreEqual(r, Vector3.Distance(v[0], v[i]), r * 0.01f, "Cada vértice del primer disco a ancho/2.");
        }

        [Test]
        public void RutaDorada_LineaDoradaConBordeDoradoOscuro_SinRehacerla()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.MostrarRuta(Linea);
            var antes = real.ObjetoRuta;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDorada);
            Assert.AreEqual(CatalogoCosmeticos.RutaDorada, real.AspectoRuta);
            Igual(Dorado, real.MaterialRuta.color, "Relleno dorado.");
            Igual(DoradoBorde, real.MaterialBordeRuta.color, "Borde dorado oscuro.");
            Assert.AreSame(antes, real.ObjetoRuta, "Solo cambia el color.");
            Assert.AreEqual(9f, real.AnchoRuta, 1e-3f, "El mismo ancho.");
            Igual(PaletaMapa.RutaDorada, Dorado, "PaletaMapa, como --color-cosmetico-dorado.");
            Igual(PaletaMapa.RutaDoradaBorde, DoradoBorde, "PaletaMapa, como --color-cosmetico-dorado-borde.");

            puerto.PonerAspectoRuta(null);
            Igual(Hex("#2F5BEA"), real.MaterialRuta.color, "Sin cosmético, la clásica.");
        }

        [Test]
        public void RutaDiscontinua_TrazosDelColorDeLaRutaCadaUnoConSuBorde()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.MostrarRuta(Linea);
            var antes = real.ObjetoRuta;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDiscontinua);
            Assert.IsTrue(real.RutaDiscontinua);
            Assert.AreNotSame(antes, real.ObjetoRuta, "La forma se rehace con los mismos puntos.");
            Assert.AreEqual(2, real.ObjetoRuta.transform.childCount, "Borde y relleno.");
            Igual(Hex("#2F5BEA"), real.MaterialRuta.color, "Del color de la ruta.");
            Igual(Hex("#1E3FB0"), real.MaterialBordeRuta.color, "Con el borde de la clásica.");

            float ancho = real.AnchoRuta;
            Assert.AreEqual(9f, ancho, 1e-3f, "Mantiene el ancho.");
            var puntos = Mundo(Linea);
            float periodo = (MapaVectorial.TrazoRuta + MapaVectorial.HuecoRuta) * ancho;
            float total = 0f;
            for (int i = 1; i < puntos.Count; i++) total += Vector3.Distance(puntos[i - 1], puntos[i]);
            float fase = Mathf.Repeat(total - MapaVectorial.TrazoRuta * ancho, periodo); // contados desde el final
            var bordes = MapaVectorial.Trozos(puntos, periodo, fase, MapaVectorial.TrazoRuta * ancho);
            Assert.Greater(bordes.Count, 25, "550 m en trazos de 18 m.");
            // Cada tramo de un trazo, una cinta de 4 vértices; solo las uniones de dentro (las esquinas) llevan disco (33: 32 lados y el centro):
            // los extremos son de corte recto
            int esperados = bordes.Sum(t => 4 * (t.Count - 1) + 33 * (t.Count - 2));
            Assert.AreEqual(1, bordes.Count(t => t.Count > 2), "Un trazo dobla la esquina.");
            Assert.AreEqual(esperados, Malla(real, "Borde de la ruta").vertexCount, "Sin extremos redondos en los trazos.");
            var penultimo = bordes[bordes.Count - 2];
            var ultimo = bordes[bordes.Count - 1];
            Assert.AreEqual(1.17f * ancho, Vector3.Distance(penultimo[0], penultimo[penultimo.Count - 1]), .05f, "Trazo ≈ 1,17 anchos.");
            Assert.AreEqual(.83f * ancho, Vector3.Distance(penultimo[penultimo.Count - 1], ultimo[0]), .05f, "Hueco ≈ 0,83 anchos.");
            Assert.AreEqual(0f, Vector3.Distance(puntos[puntos.Count - 1], ultimo[ultimo.Count - 1]), .01f, "El último trazo acaba en el destino.");
            var rellenos = MapaVectorial.Trozos(puntos, periodo, fase + ancho * .11f, MapaVectorial.TrazoRuta * ancho - ancho * .22f);
            var rellenoUltimo = rellenos[rellenos.Count - 1];
            Assert.AreEqual(ancho * .11f, Vector3.Distance(ultimo[0], rellenoUltimo[0]), .01f, "El borde también en los extremos.");
            Assert.AreEqual(ancho * .11f, Vector3.Distance(puntos[puntos.Count - 1], rellenoUltimo[rellenoUltimo.Count - 1]), .01f,
                "El final de la ruta conserva su borde.");
        }

        [Test]
        public void Trozos_CortaPorMetrosYDoblaLasEsquinas()
        {
            var puntos = new List<Vector3> { Vector3.zero, new Vector3(5, 0, 0), new Vector3(5, 0, 20) };
            var trozos = MapaVectorial.Trozos(puntos, 10f, 0f, 6f);
            Assert.AreEqual(3, trozos.Count, "25 m: trazos en 0, 10 y 20.");
            Assert.AreEqual(3, trozos[0].Count, "El primero dobla la esquina.");
            void Cerca(Vector3 esperado, Vector3 real, string mensaje = null) =>
                Assert.AreEqual(0f, Vector3.Distance(esperado, real), 1e-4f, mensaje ?? esperado.ToString());
            Cerca(new Vector3(5, 0, 0), trozos[0][1]);
            Cerca(new Vector3(5, 0, 1), trozos[0][2]);
            Cerca(new Vector3(5, 0, 5), trozos[1][0]);
            Cerca(new Vector3(5, 0, 11), trozos[1][1]);
            Cerca(new Vector3(5, 0, 15), trozos[2][0]);
            Cerca(new Vector3(5, 0, 20), trozos[2][1], "El último acaba con la línea.");
            Assert.IsEmpty(MapaVectorial.Trozos(new List<Vector3> { Vector3.zero }, 10f, 0f, 6f));
        }

        [Test]
        public void ComoLlegar_LaElegidaYaDorada_LasAlternativasComoHoy()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDorada); // antes de dibujar nada
            puerto.MostrarAlternativas(new IReadOnlyList<Coordenada>[] { new[] { M(0, 0), M(0, 200), M(450, 150) } });
            puerto.MostrarRuta(Linea);
            Igual(Dorado, real.MaterialRuta.color, "La elegida, dorada.");
            Igual(DoradoBorde, real.MaterialBordeRuta.color);
            Igual(Hex("#8FA6E8"), real.MaterialAlternativa.color, "Las alternativas, como hoy.");
            Igual(Hex("#5F78C9"), real.MaterialBordeAlternativa.color);
            Assert.AreEqual(1970 + MapaVectorial.ColaEligiendo, real.MaterialRuta.renderQueue, "Encima de los edificios mientras se elige.");
        }

        [Test]
        public void Aproximada_ConRutaDoradaODiscontinua_ColoresSuaves()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDorada);
            puerto.MostrarRuta(Linea, aproximada: true);
            Igual(Hex("#8FA3E6"), real.MaterialRuta.color, "Los colores suaves de la aproximada.");
            Igual(Hex("#5F78C9"), real.MaterialBordeRuta.color);
            int continua = Malla(real, "Borde de la ruta").vertexCount;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDiscontinua);
            Igual(Hex("#8FA3E6"), real.MaterialRuta.color, "También con la discontinua.");
            Assert.IsTrue(real.RutaAproximada);
            Assert.AreEqual(continua, Malla(real, "Borde de la ruta").vertexCount, "La aproximada, continua como hoy.");
            puerto.MostrarRuta(Linea, aproximada: true); // dibujada ya con la discontinua puesta
            Assert.AreEqual(continua, Malla(real, "Borde de la ruta").vertexCount, "Continua también al dibujarla.");
            Assert.AreEqual(4 * 2 + (1 + MapaVectorial.LadosDiscoRuta) * 3, continua, "Una cinta con extremos y esquina redondos.");
        }

        [Test]
        public void Discontinua_AlQuitarla_VuelveLaLineaContinua()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.MostrarRuta(Linea);
            int clasica = Malla(real, "Borde de la ruta").vertexCount;
            foreach (var otra in new[] { CatalogoCosmeticos.RutaClasica, CatalogoCosmeticos.RutaDorada })
            {
                puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDiscontinua);
                Assert.AreNotEqual(clasica, Malla(real, "Borde de la ruta").vertexCount, "A trazos.");
                puerto.PonerAspectoRuta(otra);
                Assert.IsFalse(real.RutaDiscontinua, otra);
                Assert.AreEqual(clasica, Malla(real, "Borde de la ruta").vertexCount, otra + ": la misma línea que en clásica.");
            }
        }

        [Test]
        public void Discontinua_AlAvanzar_LosTrazosSeQuedanQuietosEnLaCalle()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDiscontinua);
            puerto.MostrarRuta(new[] { M(0, 0), M(300, 0) });
            var antes = Malla(real, "Borde de la ruta").vertices;
            // Navegando, la línea empieza en el usuario: 7,3 m más adelante (no es un múltiplo del periodo)
            puerto.MostrarRuta(new[] { M(7.3, 0), M(300, 0) });
            var despues = Malla(real, "Borde de la ruta").vertices;
            Assert.AreEqual(0, despues.Length % 4, "Trazos rectos: cintas de 4 vértices.");
            Assert.Greater(despues.Length, 40);
            // Fuera el primero (puede quedar recortado por el usuario), los demás, en el mismo sitio
            for (int i = 4; i < despues.Length; i++)
                Assert.IsTrue(antes.Any(v => Vector3.Distance(v, despues[i]) < .02f), $"El vértice {i} ({despues[i]}) se ha movido.");
            var fin = Geo.ALocal(M(300, 0).Latitud, M(300, 0).Longitud);
            Assert.IsTrue(despues.Skip(despues.Length - 4).Any(v => Mathf.Abs(Vector3.Distance(new Vector3(v.x, 0, v.z), new Vector3(fin.x, 0, fin.z)) - 4.5f) < .05f),
                "El último trazo acaba en el destino (a medio ancho de él, de corte recto).");
        }

        [Test]
        public void CambioDeTema_RutaDorada_RecoloreaComoHoy()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDorada);
            puerto.MostrarRuta(Linea);
            puerto.AplicarTema(Tema.Oscuro);
            FotogramaDe(real);
            Igual(Dorado, real.MaterialRuta.color, "Dorada en los dos temas.");
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaClasica);
            Igual(Hex("#4C7DFF"), real.MaterialRuta.color, "La clásica, la del tema oscuro.");
            Igual(Hex("#2F5BEA"), real.MaterialBordeRuta.color);
        }

        [Test]
        public void Discontinua_AlAlejar_SeRehaceConTrazosProporcionalesAlAncho()
        {
            var real = MapaReal();
            IMapa puerto = real;
            puerto.PonerAspectoRuta(CatalogoCosmeticos.RutaDiscontinua);
            puerto.MostrarRuta(Linea);
            FotogramaDe(real);
            int cerca = Malla(real, "Borde de la ruta").vertexCount;
            camara.distancia = 4000f;
            FotogramaDe(real);
            Assert.Greater(real.AnchoRuta, 9f, "Al alejar, más ancha.");
            Assert.IsTrue(real.RutaDiscontinua);
            Assert.Less(Malla(real, "Borde de la ruta").vertexCount, cerca, "Trazos más largos: menos trazos.");
        }

        // ───────────────────────── La pantalla con el progreso real ─────────────────────────

        GameObject objeto;
        PantallaMapa pantalla;
        MapaFalso mapa;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioProgreso progreso;
        RutasFalsas valhalla;
        ServicioNavegacion nav;
        DateTime reloj;

        static ServicioLugares lugares;
        static ServicioLugares Lugares()
        {
            if (lugares != null) return lugares;
            var l = new ServicioLugares(new RepositorioLugaresJson());
            Assert.IsTrue(l.Cargar().Ok);
            return lugares = l;
        }

        static Lugar Areas => Lugares().Lugares.First(l => l.Id == "clinica-areas");

        MarcadorPosicion Marcador => pantalla.MarcadorPosicion;

        static Dictionary<string, object> Todo => new Dictionary<string, object>
        {
            [CatalogoCosmeticos.PosicionDorada] = Ahora, [CatalogoCosmeticos.PosicionNeon] = Ahora,
            [CatalogoCosmeticos.PosicionCoche] = Ahora,
            [CatalogoCosmeticos.RutaDorada] = Ahora, [CatalogoCosmeticos.RutaDiscontinua] = Ahora,
        };

        // El documento de la cuenta cambia en el servidor (equipar en otro dispositivo, un rechazo…)
        void Documento(string posicion, string ruta, string tipo = "cliente", bool comprado = true)
        {
            var campos = new Dictionary<string, object> { ["tipo"] = tipo, ["monedas"] = 0L, ["xp"] = 40L };
            if (comprado) campos["compras"] = Todo;
            campos["equipados"] = new Dictionary<string, object> { ["posicion"] = posicion, ["ruta"] = ruta };
            almacen.Poner(RutaUsuario, campos);
        }

        void CrearPantalla(string posicion = CatalogoCosmeticos.PosicionClasica, string ruta = CatalogoCosmeticos.RutaClasica,
            string tipo = "cliente", bool comprado = true)
        {
            reloj = Ahora;
            almacen = new AlmacenEnMemoria();
            auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), (_, __) => Task.CompletedTask, almacen);
            Documento(posicion, ruta, tipo, comprado);
            auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas, almacen);

            var gps = new UbicacionFalsa { Posicion = M(0, 0), Rumbo = 30f };
            var prefs = new Preferencias();
            var ubicacion = new ServicioUbicacion(gps, prefs);
            valhalla = new RutasFalsas();
            var rutas = new ServicioRutas(valhalla, null, Nunca, () => reloj);
            nav = new ServicioNavegacion(ubicacion, rutas, Nunca, () => reloj);

            objeto = new GameObject("Pantalla de prueba");
            pantalla = objeto.AddComponent<PantallaMapa>();
            var arbol = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml").Instantiate();
            var tema = new ServicioTema(prefs, new SistemaClaro());
            var filtro = new ServicioFiltro(prefs);
            mapa = new MapaFalso();
            pantalla.Inicializar(mapa, tema, Lugares(), Ahora, arbol, filtro, ubicacion, new AccesibilidadFalsa(),
                rutas: rutas, navegacion: nav, cuentas: cuentas);
            pantalla.RelojCamara = () => reloj;
            tema.Iniciar();
            filtro.Iniciar();
        }

        void Fotograma() => pantalla.ActualizarCapas(.5f);

        // Ficha de Clínica Areas, Ir en coche y llegan las rutas: «Cómo llegar» abierta
        void ComoLlegar()
        {
            pantalla.AbrirFicha(Areas);
            pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
            pantalla.Ficha.Acciones.PulsarIr();
            valhalla.De(ModoViaje.Coche).Responder(RutaEle());
            Assert.IsTrue(pantalla.EligiendoRuta);
        }

        [Test]
        public void EquiparConElMapaDelante_SeVeAlMomento()
        {
            CrearPantalla();
            Fotograma();
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaClasica, mapa.Aspecto, "Al abrir, la que lleva.");

            Assert.IsTrue(progreso.Equipar(CatalogoCosmeticos.PosicionDorada), "Desde la tienda.");
            Assert.AreEqual(CatalogoCosmeticos.PosicionDorada, Marcador.Aspecto, "Al momento.");
            Assert.IsTrue(Marcador.ClassListContains(MarcadorPosicion.ClaseDorada));

            Documento(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaDorada); // otro dispositivo
            Assert.AreEqual(CatalogoCosmeticos.PosicionNeon, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaDorada, mapa.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaDorada, pantalla.CosmeticoRuta);
        }

        [Test]
        public void AlAbrir_ConLoEquipado_YaPuesto()
        {
            CrearPantalla(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaDiscontinua);
            Assert.AreEqual(CatalogoCosmeticos.PosicionNeon, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaDiscontinua, mapa.Aspecto);
        }

        [TestCase(CatalogoCosmeticos.PosicionDorada)] [TestCase(CatalogoCosmeticos.PosicionCoche)]
        public void CerrarSesion_Clasicas_YAlVolverLasSuyas(string posicion)
        {
            CrearPantalla(posicion, CatalogoCosmeticos.RutaDorada);
            Assert.AreEqual(posicion, Marcador.Aspecto);
            auth.Poner(null);
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, Marcador.Aspecto, "Sin sesión, la clásica.");
            Assert.AreEqual(CatalogoCosmeticos.RutaClasica, mapa.Aspecto);
            auth.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(posicion, Marcador.Aspecto, "Otra vez con sesión, lo suyo.");
            Assert.AreEqual(CatalogoCosmeticos.RutaDorada, mapa.Aspecto);
        }

        [TestCase(CatalogoCosmeticos.PosicionDorada)] [TestCase(CatalogoCosmeticos.PosicionCoche)]
        public void Negocio_Clasicas(string posicion)
        {
            CrearPantalla(posicion, CatalogoCosmeticos.RutaDorada, tipo: "negocio");
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaClasica, mapa.Aspecto);
        }

        [TestCase(CatalogoCosmeticos.PosicionNeon)] [TestCase(CatalogoCosmeticos.PosicionCoche)]
        public void NoComprado_Clasicas(string posicion)
        {
            CrearPantalla(posicion, CatalogoCosmeticos.RutaDiscontinua, comprado: false);
            Assert.IsEmpty(progreso.Compras, "El caso sin comprar no debe recibir las compras del fixture.");
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaClasica, mapa.Aspecto);
        }

        [Test]
        public void ComoLlegar_RutaDorada_LaElegidaYaLaLleva()
        {
            CrearPantalla(ruta: CatalogoCosmeticos.RutaDorada);
            ComoLlegar();
            Assert.IsNotNull(mapa.Linea, "La elegida ya está dibujada.");
            Assert.AreEqual(CatalogoCosmeticos.RutaDorada, mapa.Aspecto, "Antes de «Iniciar», con el cosmético.");
        }

        [Test]
        public void Navegando_EquipaLaDiscontinuaDesdeOtroDispositivo_SinQuitarNiRecalcularLaRuta()
        {
            CrearPantalla(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
            ComoLlegar();
            pantalla.Iniciar();
            Assert.IsTrue(pantalla.Navegando);
            Fotograma();
            Assert.IsTrue(Marcador.FlechaVisible, "En coche, la flecha.");
            Assert.AreEqual(CatalogoCosmeticos.PosicionDorada, Marcador.Aspecto, "Dorada.");
            int dibujadas = mapa.Dibujadas, quitadas = mapa.Quitadas, peticiones = valhalla.Peticiones.Count;
            var linea = mapa.Linea;
            var ruta = nav.Ruta;

            Documento(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaDiscontinua);
            Assert.AreEqual(CatalogoCosmeticos.RutaDiscontinua, mapa.Aspecto, "La línea pasa a trazos.");
            Assert.AreEqual(dibujadas, mapa.Dibujadas, "Sin volver a dibujar la ruta.");
            Assert.AreEqual(quitadas, mapa.Quitadas, "Sin quitarla.");
            Assert.AreSame(linea, mapa.Linea);
            Assert.AreEqual(peticiones, valhalla.Peticiones.Count, "Sin recalcular.");
            Assert.AreSame(ruta, nav.Ruta);
            Assert.IsTrue(pantalla.Navegando);
        }

        [Test]
        public void SinProgreso_Clasicas()
        {
            // Sin cuenta (pantallas de antes): el marcador y la ruta, clásicos
            reloj = Ahora;
            var prefs = new Preferencias();
            var ubicacion = new ServicioUbicacion(new UbicacionFalsa { Posicion = M(0, 0) }, prefs);
            objeto = new GameObject("Pantalla de prueba");
            pantalla = objeto.AddComponent<PantallaMapa>();
            mapa = new MapaFalso();
            pantalla.Inicializar(mapa, new ServicioTema(prefs, new SistemaClaro()), Lugares(), Ahora,
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml").Instantiate(), null, ubicacion, new AccesibilidadFalsa());
            Assert.AreEqual(CatalogoCosmeticos.PosicionClasica, Marcador.Aspecto);
            Assert.AreEqual(CatalogoCosmeticos.RutaClasica, mapa.Aspecto);
        }
    }
}
