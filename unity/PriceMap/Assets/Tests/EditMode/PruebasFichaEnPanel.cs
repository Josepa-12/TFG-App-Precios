using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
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
    /// Historia 4.10, parte 2, en un panel del tamaño del móvil: al llegar aportes con la ficha desplazada, el contenido
    /// se repinta y, ya dispuesto, sigue en el mismo sitio.
    /// </summary>
    public class PruebasFichaEnPanel
    {
        static readonly DateTime Ahora = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        const string Sesion = "fisioterapia/sesion-de-fisioterapia";

        class MapaFalso : IMapa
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

        class PreferenciasFalsas : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        class SistemaClaro : ITemaSistema { public bool EsOscuro => false; }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        AlmacenEnMemoria almacen;
        ServicioLugares lugares;

        [SetUp]
        public void Crear()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Ficha en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas();
            lugares = new ServicioLugares(new RepositorioLugaresJson());
            Assert.IsTrue(lugares.Cargar().Ok);
            almacen = new AlmacenEnMemoria();
            var servicio = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, new CatalogoConceptosJson(),
                () => PrepararInterfaz.TextosEs[ClavesTexto.FichaGastoPersona], () => PrepararInterfaz.TextosEs[ClavesTexto.FichaGastoUnidad], () => Ahora);
            var tema = new ServicioTema(prefs, new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, Ahora, raiz, aportesLugares: servicio);
            tema.Iniciar();
            Disponer();
        }

        [TearDown]
        public void Limpiar()
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null;
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        [Test]
        public void ConLaFichaDesplazadaLlegarAportesNoLaMueve()
        {
            pantalla.AbrirFicha(lugares.Buscar("clinica-areas"));
            Disponer(); Disponer();
            var contenido = pantalla.Ficha.Contenido;
            float alto = contenido.verticalScroller.highValue;
            if (!(alto > 100f)) Assert.Ignore("En este panel la ficha de Clínica Areas no llega a desplazarse.");
            contenido.scrollOffset = new Vector2(0f, alto * 0.6f);
            Disponer();
            var antes = contenido.scrollOffset;
            Assert.Greater(antes.y, 0f);

            for (int i = 0; i < 3; i++)
                almacen.Poner(AportesPublicosAlmacen.Coleccion("clinica-areas") + "/a" + i, new Dictionary<string, object>
                    { ["lugarId"] = "clinica-areas", ["conceptoId"] = Sesion, ["forma"] = "fijo", ["importeCent"] = 3000, ["creado"] = Ahora.AddDays(-1) });
            Disponer(); Disponer();

            Assert.AreEqual("Según lo que pagaron 3 clientes", pantalla.Ficha.Fila(Sesion).Origen.text, "Repintada.");
            Assert.AreEqual(antes, contenido.scrollOffset, "Tras la disposición, en el mismo sitio.");
            Assert.IsTrue(pantalla.FichaAbierta);
        }
    }
}
