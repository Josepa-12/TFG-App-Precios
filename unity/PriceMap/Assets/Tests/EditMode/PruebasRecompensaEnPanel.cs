using System.Collections;
using System.Reflection;
using NUnit.Framework;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PriceMap.Tests.EditMode
{
    public class PruebasRecompensaEnPanel
    {
        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaRecompensa vista;
        [SetUp] public void Crear()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 3;
            objeto = new GameObject("Recompensa en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true); raiz = doc.rootVisualElement;
            vista = new PantallaRecompensa(); raiz.Q("hueco-preguntas").Add(vista);
            Disponer();
        }
        [TearDown] public void Limpiar()
        {
            Object.DestroyImmediate(objeto); Object.DestroyImmediate(ajustes);
            textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; AccesibilidadPantalla.LectorForzado = null;
        }
        void AvanzarPanel()
        {
            Assert.IsNotNull(vista.panel, "La vista debe seguir conectada al panel");
            // En EditMode el UIDocument no recibe el bucle de actualización de los paneles de juego.
            var planificador = raiz.panel.GetType().GetProperty("scheduler", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(raiz.panel);
            planificador.GetType().GetMethod("UpdateScheduledEvents", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(planificador, null);
        }
        void Disponer() => raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);
        void Mostrar(int monedas = 10, int xp = 15, long antes = 0, bool pionero = false, bool pendiente = false, bool quieta = true, bool sola = false)
        {
            vista.Mostrar(new Recompensa(monedas, xp, pionero), Nivel.De(antes), Nivel.De(antes + xp), "ChemaBarber", pendiente, quieta, sola);
            Disponer();
        }
        [Test] public void Contenido_CentradoEnLaPantalla()
        {
            Mostrar(); Disponer();
            // Maqueta B: la moneda y los textos quedan en el centro del hueco sobre el botón, no pegados arriba.
            var hueco = vista.Contenido.worldBound; float arriba = vista.Moneda.worldBound.yMin - hueco.yMin;
            float abajo = hueco.yMax - vista.Barra.parent.worldBound.yMax;
            Assert.Greater(arriba, 100); Assert.That(arriba - abajo, Is.EqualTo(0).Within(40));
        }
        [Test] public void Confirmar()
        {
            Mostrar(); Assert.AreEqual("+10", vista.Moneda.text); Assert.AreEqual("¡Gracias!", vista.Titulo.text);
            Assert.AreEqual("Nivel 1", vista.NivelTexto.text); Assert.AreEqual("+15 XP · 15/150", vista.Xp.text);
            Assert.AreEqual(DisplayStyle.None, vista.Subes.style.display.value);
        }
        [Test] public void Pionero()
        {
            Mostrar(25, 30, pionero: true); Assert.AreEqual("¡Pionero!", vista.Titulo.text);
            Assert.AreEqual("Eres el primero en dar el precio de ChemaBarber", vista.Primero.text);
            StringAssert.Contains("¡Pionero!", vista.Anuncio);
        }
        [TestCase(null)] [TestCase("")] public void Pionero_SinLugar_SinTextoDelLugar(string lugar)
        {
            vista.Mostrar(new Recompensa(25, 30, true), Nivel.De(0), Nivel.De(30), lugar, false, true, false); Disponer();
            Assert.AreEqual("¡Pionero!", vista.Titulo.text);
            Assert.AreEqual(DisplayStyle.None, vista.Primero.style.display.value);
            CollectionAssert.DoesNotContain(vista.Etiquetas, vista.Primero);
        }
        [Test] public void SubirNivel()
        {
            Mostrar(antes: 140); Assert.AreEqual("¡Subes a nivel 2!", vista.Subes.text);
            Assert.AreEqual("+15 XP · 5/150", vista.Xp.text);
            Assert.That(vista.Barra.style.width.value.value, Is.EqualTo(100f * 5 / 150).Within(.01));
            StringAssert.Contains("¡Subes a nivel 2!", vista.Anuncio);
        }
        [Test] public void ConValoracion()
        {
            Mostrar(15, 25); Assert.AreEqual("+15", vista.Moneda.text); Assert.AreEqual("+25 XP · 25/150", vista.Xp.text);
        }
        [Test] public void SinConexion()
        {
            Mostrar(pendiente: true); Assert.AreEqual("Se sumará al enviarse", vista.NotaPendiente.text);
            Assert.AreEqual(DisplayStyle.Flex, vista.NotaPendiente.style.display.value);
        }
        [Test] public void ReducirAnimaciones_EstadoFinal()
        {
            Mostrar(); Assert.AreEqual(1, vista.Moneda.style.opacity.value);
            Assert.AreEqual(0, vista.Moneda.style.translate.value.y.value);
            Assert.AreEqual(10, vista.Barra.style.width.value.value);
            Assert.That(vista.Barra.resolvedStyle.width, Is.EqualTo(vista.Barra.parent.resolvedStyle.width * .1f).Within(1));
            Assert.AreEqual((Color)new Color32(47, 91, 234, 255), vista.Barra.resolvedStyle.backgroundColor);
        }
        [TestCase(false)] [TestCase(true)] public void Fuente200_SinSolapes(bool oscuro)
        {
            raiz.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", oscuro);
            EscalaFuente.Forzada = () => 2; Mostrar(25, 30, 140, true, true);
            EscalaFuente.Aplicar(vista, 2); Disponer();
            Assert.GreaterOrEqual(vista.Titulo.worldBound.yMin, vista.Moneda.worldBound.yMax);
            Assert.GreaterOrEqual(vista.Primero.worldBound.yMin, vista.Titulo.worldBound.yMax);
            Assert.GreaterOrEqual(vista.Xp.worldBound.yMin, vista.Primero.worldBound.yMax);
            Assert.GreaterOrEqual(vista.Subes.worldBound.yMin, vista.Barra.worldBound.yMax);
            Assert.LessOrEqual(vista.Contenido.worldBound.yMax, vista.Volver.worldBound.yMin);
            Assert.GreaterOrEqual(vista.Volver.worldBound.height, 48);
            vista.Contenido.ScrollTo(vista.NotaPendiente); Disponer();
            Assert.LessOrEqual(vista.NotaPendiente.worldBound.yMax, vista.Contenido.contentViewport.worldBound.yMax + 1);
        }
        [TestCase(1f, false)] [TestCase(1f, true)]
        [TestCase(2f, false)] [TestCase(2f, true)]
        public void Nivel4_CabeEnSuFilaCon360Dp(float escala, bool conReputacion)
        {
            EscalaFuente.Forzada = () => escala;
            vista.Mostrar(new Recompensa(10, 15, false), Nivel.De(528), Nivel.De(543),
                "Bar Cachón", false, true, false, conReputacion ? Reputacion.Fiable : (Reputacion?)null);
            EscalaFuente.Aplicar(vista, escala);
            Disponer();
            Assert.That(vista.worldBound.width, Is.EqualTo(360).Within(0.5f));
            Assert.AreEqual("Nivel 4", vista.NivelTexto.text);
            Assert.AreEqual(conReputacion ? DisplayStyle.Flex : DisplayStyle.None, vista.TarjetaReputacion.resolvedStyle.display);
            foreach (var etiqueta in new[] { vista.NivelTexto, vista.Xp })
            {
                // Mismo criterio de alto que RevisarTextos en la captura de PC.
                var caja = etiqueta.contentRect;
                var necesita = etiqueta.MeasureTextSize(etiqueta.text, caja.width + 1f,
                    VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                Assert.Greater(caja.height, 0, etiqueta.name);
                Assert.LessOrEqual(necesita.y, caja.height + 1f, etiqueta.name);
                Assert.GreaterOrEqual(etiqueta.worldBound.yMin, etiqueta.parent.worldBound.yMin - 0.5f);
                Assert.LessOrEqual(etiqueta.worldBound.yMax, etiqueta.parent.worldBound.yMax + 0.5f);
                Assert.LessOrEqual(etiqueta.worldBound.xMax, vista.worldBound.xMax + 0.5f);
                Assert.LessOrEqual(etiqueta.worldBound.yMax, vista.Barra.parent.worldBound.yMin + 0.5f);
            }
        }

        [UnityTest] public IEnumerator Sola_SeCierraALosCincoSegundos()
        {
            yield return null; // UIDocument termina de crear su árbol en el primer update de EditMode.
            raiz = objeto.GetComponent<UIDocument>().rootVisualElement;
            raiz.Q("hueco-preguntas").Add(vista);
            Mostrar(sola: true); double inicio = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - inicio < 4.7) { AvanzarPanel(); Assert.IsTrue(vista.Abierta); yield return null; }
            while (Time.realtimeSinceStartupAsDouble - inicio < 5.4) { AvanzarPanel(); yield return null; }
            Assert.IsFalse(vista.Abierta);
        }
        [UnityTest] public IEnumerator TalkBack_NoSeCierraSolo_YCancelarNoCierraDeNuevo()
        {
            yield return null; // UIDocument termina de crear su árbol en el primer update de EditMode.
            raiz = objeto.GetComponent<UIDocument>().rootVisualElement;
            raiz.Q("hueco-preguntas").Add(vista);
            AccesibilidadPantalla.LectorForzado = () => true;
            Mostrar(sola: true); double inicio = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - inicio < 5.4) { AvanzarPanel(); yield return null; }
            Assert.IsTrue(vista.Abierta); int cierres = 0; vista.Cerrada += () => cierres++;
            vista.Cerrar(); vista.Cerrar(); Assert.AreEqual(1, cierres);
        }
        [UnityTest] public IEnumerator Animacion_TerminaEnElValorFinal()
        {
            yield return null; // UIDocument termina de crear su árbol en el primer update de EditMode.
            raiz = objeto.GetComponent<UIDocument>().rootVisualElement;
            raiz.Q("hueco-preguntas").Add(vista);
            Mostrar(antes: 140, quieta: false); Assert.AreEqual(0, vista.Moneda.style.opacity.value);
            double inicio = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - inicio < .9) { AvanzarPanel(); yield return null; }
            Assert.AreEqual(1, vista.Moneda.style.opacity.value);
            Assert.That(vista.Barra.style.width.value.value, Is.EqualTo(100f * 5 / 150).Within(.01));
        }
    }
}
