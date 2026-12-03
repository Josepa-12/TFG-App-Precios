using System;
using System.Collections;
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
    /// <summary>Historia 8.2a, en un panel: los locales dados de alta ponen y quitan su marcador (y su entrada de TalkBack).</summary>
    public class PruebasAltasEnPanel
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

        sealed class UnBar : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
                { new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(36.78, -6.35)) });
        }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioLugares lugares;
        SynchronizationContext anterior;

        [SetUp] public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Altas en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            lugares = new ServicioLugares(new UnBar()); lugares.Cargar();
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz);
        }

        [TearDown] public void Limpiar()
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Cuántas entradas de TalkBack tiene ese elemento (campo privado «marcas» de AccesibilidadPantalla)
        int MarcasDe(VisualElement e)
        {
            var campo = typeof(AccesibilidadPantalla).GetField("marcas", BindingFlags.Instance | BindingFlags.NonPublic);
            int n = 0;
            foreach (var marca in (IEnumerable)campo.GetValue(pantalla.Accesibilidad))
                if (ReferenceEquals(marca.GetType().GetField("elemento").GetValue(marca), e)) n++;
            return n;
        }

        static Lugar Alta(string nombre = "Bar Nuevo") =>
            new Lugar("alta-" + new string('a', 20), nombre, "Bar", Plantilla.Hosteleria, new Coordenada(36.78, -6.35));

        [Test] public void Alta_PoneMarcadorSinPrecio_YLoRegistraEnTalkBack()
        {
            Assert.AreEqual(1, pantalla.Capa.Marcadores.Count);
            lugares.PonerAltas(new[] { Alta() });
            Assert.AreEqual(2, pantalla.Capa.Marcadores.Count);
            var m = pantalla.Capa.Marcadores.Single(x => x.Lugar.Id == Alta().Id);
            Assert.IsFalse(m.TienePrecio); Assert.AreSame(pantalla.Capa.Contenedor, m.parent);
            Assert.AreEqual(1, MarcasDe(m.Cuerpo));
        }

        [Test] public void Cambio_NoDuplicaElMarcador()
        {
            lugares.PonerAltas(new[] { Alta() });
            lugares.PonerAltas(new[] { Alta("Otro nombre") });
            Assert.AreEqual(2, pantalla.Capa.Marcadores.Count);
        }

        [Test] public void Baja_QuitaMarcadorYEntradaDeTalkBack()
        {
            lugares.PonerAltas(new[] { Alta() });
            var m = pantalla.Capa.Marcadores.Single(x => x.Lugar.Id == Alta().Id);
            lugares.PonerAltas(null);
            Assert.AreEqual(1, pantalla.Capa.Marcadores.Count); Assert.IsNull(m.parent); Assert.AreEqual(0, MarcasDe(m.Cuerpo));
            Assert.AreEqual("bar-la-plaza", pantalla.Capa.Marcadores[0].Lugar.Id, "el empaquetado no se toca");
        }

        [Test] public void AlDestruir_SeDesuscribe()
        {
            Object.DestroyImmediate(objeto);
            lugares.PonerAltas(new[] { Alta() }); // no debe tocar una pantalla destruida
            Assert.AreEqual(2, lugares.Lugares.Count);
            objeto = new GameObject("vacío"); // para el TearDown
        }
    }
}
