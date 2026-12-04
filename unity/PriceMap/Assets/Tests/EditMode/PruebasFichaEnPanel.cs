using System;
using System.Collections.Generic;
using System.Linq;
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
        const string Sesion = "fisioterapia-sesion-de-fisioterapia";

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
            EscalaFuente.Forzada = null;
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        [TestCase(false, 1f)]
        [TestCase(false, 2f)]
        [TestCase(true, 1f)]
        [TestCase(true, 2f)]
        public void LaFichaTraspasaElTamanoDelMarcadorYConservaLasInsignias(bool oscuro, float fuente)
        {
            EscalaFuente.Forzada = () => fuente;
            raiz.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", oscuro);
            var a = pantalla.Capa.Marcadores.Single(m => m.Lugar.Id == "clinica-areas");
            var b = pantalla.Capa.Marcadores.Single(m => m.Lugar.Id == "chemabarber");
            Assert.IsTrue(a.TienePrecio);
            Assert.IsFalse(b.TienePrecio);
            a.CambiarOferta(true);
            a.PonerNumero(8); // un plan tiene como mucho 8 paradas: un solo dígito
            b.CambiarOferta(true);
            b.PonerNumero(2);

            void DisponerMarcadores()
            {
                // El mapa falso no proyecta; aquí interesa la geometría resuelta del panel.
                a.style.display = b.style.display = DisplayStyle.Flex;
                Disponer(); Disponer();
                EscalaFuente.Aplicar(raiz, fuente);
                Disponer();
            }
            void Medir(MarcadorLugar m, float lado, float punta, float opacidad)
            {
                // El panel de prueba va a 2,75 px por dp: el diseño ajusta a píxeles enteros (42 dp = 115,5 px)
                float tol = 0.5f / m.Punta.panel.scaledPixelsPerPoint + 0.01f;
                Assert.AreEqual(lado, m.Cuerpo.resolvedStyle.width, tol);
                Assert.AreEqual(lado, m.Cuerpo.resolvedStyle.height, tol);
                Assert.AreEqual(punta, m.Punta.resolvedStyle.height, tol);
                Assert.AreEqual(lado, m.ZonaDp.width);
                Assert.AreEqual(lado + punta, m.ZonaDp.height);
                Assert.AreEqual(opacidad, m.resolvedStyle.opacity, 0.01f);
                Assert.AreEqual(11f, m.Numero.resolvedStyle.fontSize, 0.01f);
                Assert.IsFalse(m.Numero.worldBound.Overlaps(m.EtiquetaOferta.worldBound));
                if (m.Insignia != null)
                {
                    Assert.IsFalse(m.Insignia.worldBound.Overlaps(m.Numero.worldBound));
                    Assert.IsFalse(m.Insignia.worldBound.Overlaps(m.EtiquetaOferta.worldBound));
                    if (!m.Seleccionado)
                    {
                        var cuerpo = m.Cuerpo.worldBound; var euro = m.Insignia.worldBound;
                        Assert.GreaterOrEqual(euro.xMin, cuerpo.xMin);
                        Assert.GreaterOrEqual(euro.yMin, cuerpo.yMin);
                        Assert.LessOrEqual(euro.xMax, cuerpo.xMax);
                        Assert.LessOrEqual(euro.yMax, cuerpo.yMax);
                    }
                }
            }

            DisponerMarcadores();
            Medir(a, 32f, 6f, 1f); Medir(b, 32f, 6f, 0.7f);
            pantalla.AbrirFicha(a.Lugar);
            DisponerMarcadores();
            Assert.AreSame(a, pantalla.Capa.Fijado);
            Medir(a, 42f, 8f, 1f); Medir(b, 32f, 6f, 0.7f);
            pantalla.AbrirFicha(b.Lugar);
            DisponerMarcadores();
            Assert.AreSame(b, pantalla.Capa.Fijado);
            Medir(a, 32f, 6f, 1f); Medir(b, 42f, 8f, 1f);
            pantalla.CerrarFicha();
            DisponerMarcadores();
            Assert.IsNull(pantalla.Capa.Fijado);
            Medir(a, 32f, 6f, 1f); Medir(b, 32f, 6f, 0.7f);
        }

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

        // «¿Es tu negocio? Reclámalo» es el mismo botón en cada ficha: con la fuente escalada, abrir otras fichas no lo agranda
        [Test]
        public void ElEnlaceDelNegocio_NoCreceAlAbrirOtrasFichas_ConLaFuenteEscalada()
        {
            EscalaFuente.Forzada = () => 2f;
            var propios = new List<Lugar>();
            foreach (var l in lugares.Lugares) if (!l.Publico && propios.Count < 3) propios.Add(l);
            if (propios.Count < 2) Assert.Ignore("Hacen falta dos lugares no públicos.");
            pantalla.AbrirFicha(propios[0]);
            Disponer(); Disponer();
            var boton = pantalla.Ficha.BotonNegocio;
            Assert.IsTrue(pantalla.Ficha.NegocioVisible);
            float tamano = boton.resolvedStyle.fontSize;
            Assert.Greater(tamano, 0f);

            for (int i = 1; i < propios.Count; i++)
            {
                pantalla.AbrirFicha(propios[i]);
                Disponer(); Disponer();
            }
            pantalla.AbrirFicha(propios[0]);
            Disponer(); Disponer();

            Assert.AreEqual(tamano, boton.resolvedStyle.fontSize, 0.01f, "Tras abrir otras fichas, la misma letra.");
            EscalaFuente.Forzada = () => 1f;
            pantalla.AbrirFicha(propios[1]);
            Disponer(); Disponer();
            EscalaFuente.Aplicar(raiz, 1f); // lo que hace la pantalla al cambiar la escala del sistema
            Disponer();
            Assert.Less(boton.resolvedStyle.fontSize, tamano, "Con la fuente a 1, la letra baja a su tamaño.");
        }
    }
}
