using System.IO;
using System.Reflection;
using NUnit.Framework;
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
    public class PruebasCosmeticosConstantes
    {
        [Test]
        public void TokensGenerados_EstanActualizados()
        {
            var uss = File.ReadAllText(Path.Combine(Application.dataPath, "UI/Estilos/Tokens.uss"));
            Assert.AreEqual(uss, GenerarTokensCosmeticos.Aplicar(uss),
                "Actualizar con PriceMap/Actualizar tokens de cosméticos; no editar estos valores en USS.");
        }

        [Test]
        public void Discontinua_TiendaYMapaCompartenTrazoHuecoYRelleno()
        {
            Assert.AreEqual(1.17f, MapaVectorial.TrazoRuta);
            Assert.AreEqual(0.83f, MapaVectorial.HuecoRuta);
            Assert.AreEqual(0.78f, MapaVectorial.ProporcionRellenoRuta);
            Assert.AreEqual(MapaVectorial.TrazoRuta, VistaPreviaCosmetico.TrazoRuta);
            Assert.AreEqual(MapaVectorial.HuecoRuta, VistaPreviaCosmetico.HuecoRuta);
            Assert.AreEqual(MapaVectorial.ProporcionRellenoRuta, VistaPreviaCosmetico.ProporcionRellenoRuta);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ColoresResueltos_TiendaYMapaCoinciden(bool oscuro)
        {
            GameObject objeto = null;
            PanelSettings ajustes = null;
            RenderTexture textura = null;
            try
            {
                textura = new RenderTexture(1080, 2400, 0);
                ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
                ajustes.targetTexture = textura;
                objeto = new GameObject("Comparación de cosméticos");
                objeto.SetActive(false);
                var documento = objeto.AddComponent<UIDocument>();
                documento.panelSettings = ajustes;
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
                objeto.SetActive(true);
                var raiz = documento.rootVisualElement.Q(className: "pm-raiz");
                raiz.EnableInClassList("tema-oscuro", oscuro);
                var marcador = new MarcadorPosicion();
                raiz.Add(marcador);
                var vista = new VistaPreviaCosmetico(CatalogoCosmeticos.De(CatalogoCosmeticos.RutaDorada));
                raiz.Add(vista);

                void Resolver() => raiz.panel.GetType().GetMethod("ValidateLayout",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);
                Color Leer(string nombre)
                {
                    Assert.IsTrue(vista.customStyle.TryGetValue(new CustomStyleProperty<Color>(nombre), out var color), nombre);
                    return color;
                }

                Resolver();
                Assert.AreEqual(PaletaMapa.RutaDorada, vista.ColorPrincipal);
                Assert.AreEqual(PaletaMapa.RutaDoradaBorde, Leer("--vista-dorado-borde"));
                var paleta = PaletaMapa.De(oscuro ? TemaMapa.Oscuro : TemaMapa.Claro);
                vista.Cosmetico = CatalogoCosmeticos.De(CatalogoCosmeticos.RutaDiscontinua);
                Resolver();
                Assert.AreEqual(paleta.ruta, vista.ColorPrincipal);
                Assert.AreEqual(paleta.rutaBorde, Leer("--vista-ruta-borde"));

                foreach (var id in new[] { CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.PosicionNeon })
                {
                    vista.Cosmetico = CatalogoCosmeticos.De(id);
                    marcador.PonerAspecto(id);
                    Resolver();
                    Assert.AreEqual(marcador.Punto.resolvedStyle.backgroundColor, vista.ColorPrincipal, id);
                    Assert.AreEqual(marcador.Flecha.resolvedStyle.color, vista.ColorPrincipal, id);
                    if (id == CatalogoCosmeticos.PosicionNeon)
                        Assert.AreEqual(marcador.Halo.resolvedStyle.backgroundColor, Leer("--vista-neon-brillo"));
                }
            }
            finally
            {
                if (objeto != null) Object.DestroyImmediate(objeto);
                if (ajustes != null) Object.DestroyImmediate(ajustes);
                if (textura != null) { textura.Release(); Object.DestroyImmediate(textura); }
            }
        }
    }
}
