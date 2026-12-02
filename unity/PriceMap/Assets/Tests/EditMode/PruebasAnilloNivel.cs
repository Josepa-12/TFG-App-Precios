using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Anillo de nivel en el avatar (historia 4.11, parte 3): el anillo solo (una prueba por fila de la matriz, con reloj
    /// manual), la cápsula y el perfil en un panel del tamaño del Redmi (claro, oscuro, 200 %) y la pantalla del mapa con
    /// el progreso de la cuenta (en PruebasCuentas, prefijo Anillo_).
    /// </summary>
    public class PruebasAnilloNivel
    {
        double ahora;
        Label insignia;
        AnilloNivel anillo;

        [SetUp] public void Crear()
        {
            ahora = 10;
            insignia = new Label();
            anillo = new AnilloNivel(insignia) { Reloj = () => ahora };
        }

        void Esperar(double segundos) { ahora += segundos; anillo.Avanzar(); }

        [Test] public void Cliente_Xp93_Nivel1Al62()
        {
            anillo.Poner(Nivel.De(93), sinAnimar: false);
            Assert.AreEqual(1, anillo.Numero);
            Assert.AreEqual(.62f, anillo.Fraccion, .001f);
            Assert.AreEqual("1", insignia.text);
            Assert.IsFalse(anillo.Animando, "La primera vez no se anima: ya está donde toca.");
            Assert.AreEqual(DisplayStyle.Flex, anillo.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, insignia.style.display.value);
        }

        [Test] public void NivelAlto_Xp543_Nivel4Al62()
        {
            anillo.Poner(Nivel.De(543), false);
            Assert.AreEqual(4, anillo.Numero);
            Assert.AreEqual(.62f, anillo.Fraccion, .001f);
            Assert.AreEqual("4", insignia.text);
        }

        [Test] public void GanaXp_93a108_AvanzaA72En06s()
        {
            anillo.Poner(Nivel.De(93), false);
            anillo.Poner(Nivel.De(108), false);
            Assert.IsTrue(anillo.Animando);
            Assert.AreEqual(.62f, anillo.Fraccion, .001f, "Empieza donde estaba.");
            Esperar(.3);
            Assert.Greater(anillo.Fraccion, .62f);
            Assert.Less(anillo.Fraccion, .72f);
            Esperar(.3);
            Assert.AreEqual(.72f, anillo.Fraccion, .001f);
            Assert.AreEqual(1, anillo.Numero);
            Assert.IsFalse(anillo.Animando);
        }

        [Test] public void SubeDeNivel_140a155_LlenaCambiaElNumeroYEmpiezaDe0()
        {
            anillo.Poner(Nivel.De(140), false);
            anillo.Poner(Nivel.De(155), false);
            var vistos = new List<(long numero, float fraccion)>();
            for (int i = 0; i < 12; i++) { Esperar(.05); vistos.Add((anillo.Numero, anillo.Fraccion)); }
            float antes = 140f;
            bool lleno = false, cambio = false;
            foreach (var (numero, fraccion) in vistos)
            {
                float xp = (numero - 1) * 150 + fraccion * 150;
                Assert.GreaterOrEqual(xp, antes - .001f, "No retrocede.");
                antes = xp;
                if (numero == 1 && fraccion > .95f) lleno = true;
                if (numero == 2) cambio = true;
                if (numero == 2) Assert.IsTrue(lleno || fraccion < .04f);
            }
            Assert.IsTrue(cambio);
            Assert.AreEqual(2, anillo.Numero);
            Assert.AreEqual("2", insignia.text);
            Assert.AreEqual(5f / 150f, anillo.Fraccion, .001f, "3 % del nivel 2.");
            Assert.IsFalse(anillo.Animando);
        }

        [Test] public void ReducirAnimaciones_93a108_SaltaA72()
        {
            anillo.Poner(Nivel.De(93), true);
            anillo.Poner(Nivel.De(108), sinAnimar: true);
            Assert.IsFalse(anillo.Animando);
            Assert.AreEqual(.72f, anillo.Fraccion, .001f);
        }

        [Test] public void SinSesionONegocio_SinAnilloNiInsignia()
        {
            Assert.AreEqual(DisplayStyle.None, anillo.style.display.value, "Al crearlo, oculto.");
            Assert.AreEqual(DisplayStyle.None, insignia.style.display.value);
            anillo.Poner(Nivel.De(93), false);
            anillo.Poner(null, false);
            Assert.IsNull(anillo.Destino);
            Assert.AreEqual(DisplayStyle.None, anillo.style.display.value);
            Assert.AreEqual(DisplayStyle.None, insignia.style.display.value);
        }

        [Test] public void DesdeCero_NoSeAnima_EsLaCarga()
        {
            anillo.Poner(Nivel.De(0), false);
            anillo.Poner(Nivel.De(93), false);
            Assert.IsFalse(anillo.Animando);
            Assert.AreEqual(.62f, anillo.Fraccion, .001f);
        }

        [Test] public void ElMismoDestinoAMitad_NoReiniciaLaAnimacion()
        {
            anillo.Poner(Nivel.De(93), false);
            anillo.Poner(Nivel.De(108), false);
            Esperar(.3);
            anillo.Poner(Nivel.De(108), false); // p. ej. un TipoCambiado que vuelve a pintar
            Esperar(.3);
            Assert.IsFalse(anillo.Animando, "Termina a los 0,6 s del principio, no 0,6 s después.");
            Assert.AreEqual(.72f, anillo.Fraccion, .001f);
        }

        [Test] public void OtraGananciaAMitad_SigueDesdeDondeVa()
        {
            anillo.Poner(Nivel.De(93), false);
            anillo.Poner(Nivel.De(108), false);
            Esperar(.3);
            float va = anillo.Fraccion;
            anillo.Poner(Nivel.De(123), false);
            Assert.AreEqual(va, anillo.Fraccion, .001f);
            Esperar(.6);
            Assert.AreEqual(.82f, anillo.Fraccion, .001f);
        }

        [Test] public void Perfil_Xp543_LineaYTalkBack()
        {
            var cuentas = new ServicioCuentas(new CuentasFalsas(), null, new Preferencias(), (_, __) => Task.CompletedTask);
            var vista = new PantallaPerfil(cuentas, EntradaPerfil.DeLaCuenta, c => PrepararInterfaz.TextosEs.TryGetValue(c, out var t) ? t : c);
            Assert.AreEqual(DisplayStyle.None, vista.NivelTexto.style.display.value);
            vista.PonerNivel(Nivel.De(543), true);
            Assert.AreEqual("Nivel 4 · 93/150 XP", vista.NivelTexto.text);
            Assert.AreEqual(DisplayStyle.Flex, vista.NivelTexto.style.display.value);
            Assert.AreEqual("4", vista.InsigniaNivel.text);
            Assert.AreEqual(.62f, vista.Anillo.Fraccion, .001f);
            Assert.AreEqual("Nivel 4, 93 de 150 puntos de experiencia", vista.NivelLector);
            StringAssert.EndsWith("Nivel 4, 93 de 150 puntos de experiencia", vista.TextoCabecera);
            Assert.IsTrue(vista.Avatar.ClassListContains(PantallaPerfil.ClaseAvatarNivel));
            vista.PonerNivel(null, true);
            Assert.IsNull(vista.NivelLector);
            Assert.AreEqual(DisplayStyle.None, vista.NivelTexto.style.display.value);
            Assert.IsFalse(vista.Avatar.ClassListContains(PantallaPerfil.ClaseAvatarNivel));
        }

        [Test] public void Textos_LosTresEnEspanol()
        {
            Assert.AreEqual("{0}, nivel {1}", PrepararInterfaz.TextosEs[ClavesTexto.NivelAvatar]);
            Assert.AreEqual("Nivel {0} · {1}/{2} XP", PrepararInterfaz.TextosEs[ClavesTexto.NivelPerfil]);
            Assert.AreEqual("Nivel {0}, {1} de {2} puntos de experiencia", PrepararInterfaz.TextosEs[ClavesTexto.NivelPerfilLector]);
            CollectionAssert.IsSubsetOf(new[] { ClavesTexto.NivelAvatar, ClavesTexto.NivelPerfil, ClavesTexto.NivelPerfilLector }, ClavesTexto.Todas);
        }

        internal sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }
    }

    /// <summary>La cápsula y el perfil con el anillo en un panel del móvil (1080 × 2400 a 2,75).</summary>
    public class PruebasAnilloNivelEnPanel
    {
        GameObject objeto;
        RenderTexture textura;
        PanelSettings ajustes;
        VisualElement raiz;
        HojaBuscador hoja;

        [SetUp] public void Crear()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura;
            ajustes.scaleMode = PanelScaleMode.ConstantPixelSize;
            ajustes.scale = 2.75f;
            objeto = new GameObject("Panel del móvil");
            objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>();
            documento.panelSettings = ajustes;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true);
            raiz = documento.rootVisualElement;
            Disponer();
            var hueco = raiz.Q("hueco-buscador");
            hoja = new HojaBuscador(c => PrepararInterfaz.TextosEs[c]);
            hoja.AddToClassList("buscador--sin-transicion");
            hueco.Add(hoja);
            hoja.Medir(hueco.layout.height);
            hoja.PonerSesion(true, "A");
            hoja.PonerNivel(Nivel.De(543), true);
            Disponer();
        }

        [TearDown] public void Limpiar()
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes);
            textura.Release();
            Object.DestroyImmediate(textura);
            Textos.Forzados = null;
            EscalaFuente.Forzada = null;
        }

        void Disponer() => raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Oscuro(bool oscuro) { raiz.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", oscuro); Disponer(); }

        static readonly Color AccentClaro = new Color32(0x2F, 0x5B, 0xEA, 255), AccentOscuro = new Color32(0x4C, 0x7D, 0xFF, 255);
        static readonly Color BorderClaro = new Color32(0xD3, 0xDC, 0xF2, 255), BorderOscuro = new Color32(0x2A, 0x3A, 0x63, 255);

        [TestCase(false)] [TestCase(true)]
        public void Capsula_ElAvatarSigueMidiendo40_ConAnilloEInsigniaSinRecortes(bool oscuro)
        {
            Oscuro(oscuro);
            Assert.AreEqual(40f, hoja.Avatar.worldBound.width, .5f);
            Assert.AreEqual(40f, hoja.Avatar.worldBound.height, .5f);
            Assert.AreEqual(48f, hoja.ZonaAvatar.worldBound.width, .5f, "La zona del toque sigue en 48 dp.");
            Assert.AreEqual(HojaBuscador.AltoCapsulaMin, hoja.AltoCapsula, .5f, "La cápsula no crece (medio píxel de redondeo a 2,75).");
            Assert.AreEqual(hoja.Avatar.worldBound.width, hoja.Anillo.worldBound.width, .5f, "El anillo, en el borde exterior.");
            Assert.AreEqual(3f, hoja.Anillo.Grosor);
            Assert.AreEqual(oscuro ? AccentOscuro : AccentClaro, hoja.Anillo.ColorAnillo);
            Assert.AreEqual(oscuro ? BorderOscuro : BorderClaro, hoja.Anillo.ColorPista);
            var insignia = hoja.InsigniaNivel.worldBound;
            var interior = hoja.Interior.worldBound;
            Assert.AreEqual(18f, insignia.height, .5f);
            Assert.LessOrEqual(insignia.xMax, interior.xMax + .5f, "La cápsula no recorta la insignia por la derecha.");
            Assert.LessOrEqual(insignia.yMax, interior.yMax + .5f, "Ni por abajo.");
            Assert.Greater(insignia.center.x, hoja.Avatar.worldBound.center.x, "Abajo a la derecha.");
            Assert.Greater(insignia.center.y, hoja.Avatar.worldBound.center.y);
            Assert.AreEqual(oscuro ? AccentOscuro : AccentClaro, hoja.InsigniaNivel.resolvedStyle.backgroundColor);
            Assert.AreEqual(new Color(0, 0, 0, 0), hoja.Avatar.resolvedStyle.backgroundColor, "El acento va en el disco, dentro del anillo.");
        }

        [Test] public void Capsula_TocarLaInsignia_LoRecogeLaZonaDelAvatar()
        {
            var punto = hoja.InsigniaNivel.worldBound.center;
            var elegido = raiz.panel.Pick(punto);
            Assert.AreSame(hoja.ZonaAvatar, elegido, "La insignia no se queda el toque: lo recoge la zona del avatar.");
        }

        [Test] public void Capsula_Fuente200_LaInsigniaNoCrece_YLaLetraCabeEnElDisco()
        {
            EscalaFuente.Forzada = () => 2f;
            EscalaFuente.Aplicar(hoja, 2f);
            Disponer();
            Assert.AreEqual(18f, hoja.InsigniaNivel.worldBound.height, .5f);
            Assert.AreEqual(10f, hoja.InsigniaNivel.resolvedStyle.fontSize, .01f, "El número no crece con la fuente.");
            Assert.LessOrEqual(hoja.InsigniaNivel.worldBound.xMax, hoja.Interior.worldBound.xMax + .5f);
            Assert.AreEqual(40f, hoja.Avatar.worldBound.width, .5f);
            var letra = hoja.Inicial;
            float escala = letra.resolvedStyle.scale.value.x;
            Assert.AreEqual(.75f, escala, .001f, "La letra se encoge con el disco.");
            float ancho = letra.MeasureTextSize("A", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * escala;
            float alto = letra.resolvedStyle.fontSize * .7f * escala;
            Assert.LessOrEqual(Mathf.Sqrt(ancho * ancho + alto * alto) / 2f, 15f, "Cabe en el disco de 30 dp.");
        }

        [Test] public void Capsula_SinNivel_ComoHoy()
        {
            hoja.PonerNivel(null, true);
            Disponer();
            Assert.IsFalse(hoja.Avatar.ClassListContains(HojaBuscador.ClaseAvatarNivel));
            Assert.AreEqual(DisplayStyle.None, hoja.Anillo.resolvedStyle.display);
            Assert.AreEqual(DisplayStyle.None, hoja.InsigniaNivel.resolvedStyle.display);
            Assert.AreEqual(AccentClaro, hoja.Avatar.resolvedStyle.backgroundColor, "Con sesión, el círculo de acento de siempre.");
            Assert.AreEqual(1f, hoja.Inicial.resolvedStyle.scale.value.x, .001f);
        }

        [TestCase(false, 1f)] [TestCase(true, 1f)] [TestCase(false, 2f)]
        public void Perfil_Xp543_AnilloInsigniaYLinea(bool oscuro, float fuente)
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente" });
            var google = new CuentasFalsas();
            var cuentas = new ServicioCuentas(google, null, new PruebasAnilloNivel.Preferencias(), (_, __) => Task.CompletedTask, almacen);
            google.Poner(CuentasFalsas.Ana);
            var vista = new PantallaPerfil(cuentas, EntradaPerfil.DeLaCuenta);
            raiz.Q("hueco-perfil").Add(vista);
            vista.Actualizar();
            vista.PonerNivel(Nivel.De(543), true);
            Oscuro(oscuro);
            if (fuente != 1f) { EscalaFuente.Forzada = () => fuente; EscalaFuente.Aplicar(vista, fuente); }
            Disponer();
            Assert.AreEqual(64f, vista.Avatar.worldBound.width, .5f);
            Assert.AreEqual(64f, vista.Avatar.worldBound.height, .5f);
            Assert.AreEqual(4f, vista.Anillo.Grosor);
            Assert.AreEqual(oscuro ? AccentOscuro : AccentClaro, vista.Anillo.ColorAnillo);
            var insignia = vista.InsigniaNivel.worldBound;
            Assert.AreEqual(24f, insignia.height, .5f);
            Assert.AreEqual(13f, vista.InsigniaNivel.resolvedStyle.fontSize, .01f, "El número no crece con la fuente.");
            Assert.LessOrEqual(insignia.yMax, vista.Cabecera.worldBound.yMax + .5f, "Dentro de la tarjeta.");
            Assert.Greater(insignia.xMax, vista.Avatar.worldBound.xMax, "Sobresale: el avatar ya no recorta.");
            Assert.LessOrEqual(insignia.xMax, vista.Nombre.worldBound.xMin, "No pisa el nombre.");
            Assert.AreEqual("Nivel 4 · 93/150 XP", vista.NivelTexto.text);
            Assert.GreaterOrEqual(vista.NivelTexto.worldBound.yMin, vista.Tipo.worldBound.yMax - .5f, "Bajo el nombre y el tipo.");
            Assert.LessOrEqual(vista.NivelTexto.worldBound.xMax, vista.Cabecera.worldBound.xMax + .5f);
            Assert.LessOrEqual(vista.NivelTexto.worldBound.yMax, vista.Cabecera.worldBound.yMax + .5f);
        }
    }

    public partial class PruebasCuentas
    {
        /// <summary>Cliente (o lo que se diga) con su XP, el progreso de la cuenta y la app abierta.</summary>
        (AlmacenEnMemoria almacen, ServicioProgreso progreso) ConProgreso(long xp, string tipo = "cliente", bool sinAnimaciones = false)
        {
            var almacen = new AlmacenEnMemoria();
            var campos = new Dictionary<string, object> { ["xp"] = xp };
            if (tipo != null) campos["tipo"] = tipo;
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), campos);
            ConAlmacen(almacen);
            var progreso = new ServicioProgreso(cuentas);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            // «Reducir animaciones» por la vía de AnimacionesQuitadasAhora (el sistema), como en la 4.11b
            if (sinAnimaciones)
                typeof(PantallaMapa).GetField("accesibilidadSistema", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pantalla, new SinAnimacionesAnillo());
            return (almacen, progreso);
        }

        sealed class SinAnimacionesAnillo : IAccesibilidadSistema { public bool AnimacionesQuitadas => true; }

        void XpAna(AlmacenEnMemoria almacen, long xp) =>
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = xp });

        // Lo que dice TalkBack del avatar, leído del nodo
        void ValorDelNodo(string esperado)
        {
            Assert.AreEqual(esperado, pantalla.ValorAvatar());
            if (AssistiveSupport.activeHierarchy == null) Assert.Ignore("En este editor no se puede activar una jerarquía de accesibilidad.");
            Assert.AreEqual(esperado, Nodo(pantalla.Buscador.ZonaAvatar).value);
        }

        [Test]
        public void Anillo_Cliente_Xp93_EnLaCapsula()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var (_, progreso) = ConProgreso(93);
            using (progreso)
            {
                var b = pantalla.Buscador;
                Assert.AreEqual(1, b.NivelAvatar?.Numero);
                Assert.AreEqual(.62f, b.Anillo.Fraccion, .001f);
                Assert.AreEqual("1", b.InsigniaNivel.text);
                Assert.IsTrue(b.Avatar.ClassListContains(HojaBuscador.ClaseAvatarNivel));
                ValorDelNodo("ana@example.com, nivel 1");
            }
        }

        [Test]
        public void Anillo_ReducirAnimaciones_93a108_SaltaA72()
        {
            var (almacen, progreso) = ConProgreso(93, sinAnimaciones: true);
            using (progreso)
            {
                XpAna(almacen, 108);
                Assert.IsFalse(pantalla.Buscador.Anillo.Animando);
                Assert.AreEqual(.72f, pantalla.Buscador.Anillo.Fraccion, .001f);
            }
        }

        [Test]
        public void Anillo_ConElPerfilAbierto_GanaXp_CambianLineaInsigniaYTalkBack()
        {
            var (almacen, progreso) = ConProgreso(140);
            using (progreso)
            {
                pantalla.TocarAvatar();
                Assert.AreEqual("Nivel 1 · 140/150 XP", Perfil.NivelTexto.text);
                double ahora = 0;
                Perfil.Anillo.Reloj = () => ahora;
                XpAna(almacen, 155);
                Assert.AreEqual("Nivel 2 · 5/150 XP", Perfil.NivelTexto.text, "La línea, al momento.");
                Assert.IsTrue(Perfil.Anillo.Animando, "El anillo del perfil también avanza.");
                ahora = .6; Perfil.Anillo.Avanzar();
                Assert.AreEqual("2", Perfil.InsigniaNivel.text);
                Assert.AreEqual(5f / 150f, Perfil.Anillo.Fraccion, .001f);
                StringAssert.EndsWith(". Nivel 2, 5 de 150 puntos de experiencia", Perfil.TextoCabecera);
            }
        }

        [Test]
        public void Anillo_GanaXp_AvanzaEn06s_YSubeDeNivel()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var (almacen, progreso) = ConProgreso(93);
            using (progreso)
            {
                double ahora = 0;
                var anillo = pantalla.Buscador.Anillo;
                anillo.Reloj = () => ahora;
                void Xp(long xp) => XpAna(almacen, xp);
                Xp(108);
                Assert.IsTrue(anillo.Animando, "Sin «reducir animaciones», avanza.");
                ahora = .6; anillo.Avanzar();
                Assert.AreEqual(.72f, anillo.Fraccion, .001f);
                Xp(140); ahora = 2; anillo.Avanzar();
                Xp(155);
                ahora = 2.6; anillo.Avanzar();
                Assert.AreEqual(2, anillo.Numero);
                Assert.AreEqual("2", pantalla.Buscador.InsigniaNivel.text);
                Assert.AreEqual(5f / 150f, anillo.Fraccion, .001f);
                ValorDelNodo("ana@example.com, nivel 2");
            }
        }

        [TestCase("negocio")]
        [TestCase(null)] // sin tipo aún: sale la pantalla para elegirlo
        public void Anillo_NegocioOSinTipo_SinAnillo(string tipo)
        {
            var (_, progreso) = ConProgreso(93, tipo);
            using (progreso)
            {
                Assert.IsNull(pantalla.Buscador.NivelAvatar);
                Assert.IsFalse(pantalla.Buscador.Avatar.ClassListContains(HojaBuscador.ClaseAvatarNivel));
                Assert.AreEqual("ana@example.com", pantalla.ValorAvatar());
                if (tipo == null) return; // la pantalla del tipo va delante: el avatar no abre el perfil
                pantalla.TocarAvatar();
                Assert.AreEqual(DisplayStyle.None, Perfil.NivelTexto.style.display.value);
                Assert.IsFalse(Perfil.TextoCabecera.Contains("Nivel"));
            }
        }

        [Test]
        public void Anillo_SinSesion_SinAnillo_YAlCerrarSesionSeVa()
        {
            var (_, progreso) = ConProgreso(93);
            using (progreso)
            {
                Assert.IsNotNull(pantalla.Buscador.NivelAvatar);
                google.Poner(null);
                Assert.IsNull(pantalla.Buscador.NivelAvatar);
                Assert.AreEqual(DisplayStyle.None, pantalla.Buscador.Anillo.style.display.value);
                Assert.AreEqual("Sin sesión", pantalla.ValorAvatar());
            }
        }

        [Test]
        public void Anillo_Perfil_Xp543_LineaYTalkBack()
        {
            var (_, progreso) = ConProgreso(543);
            using (progreso)
            {
                Assert.AreEqual("ana@example.com, nivel 4", pantalla.ValorAvatar());
                pantalla.TocarAvatar();
                Assert.AreEqual("Nivel 4 · 93/150 XP", Perfil.NivelTexto.text);
                Assert.AreEqual("4", Perfil.InsigniaNivel.text);
                Assert.AreEqual(.62f, Perfil.Anillo.Fraccion, .001f);
                StringAssert.EndsWith(". Nivel 4, 93 de 150 puntos de experiencia", Perfil.TextoCabecera);
            }
        }

        [Test]
        public void Anillo_SinProgreso_ComoHoy()
        {
            ConCuenta(); // sin ServicioProgreso (como en las pruebas de antes)
            Assert.IsNull(pantalla.Buscador.NivelAvatar);
            Assert.AreEqual("ana@example.com", pantalla.ValorAvatar());
        }

        [Test]
        public void Anillo_AlDestruirLaPantalla_DejaDeEscucharElProgreso()
        {
            var (almacen, progreso) = ConProgreso(93);
            using (progreso)
            {
                Destruir();
                almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 108L });
                Assert.AreEqual(.62f, pantalla.Buscador.Anillo.Fraccion, .001f);
                Assert.IsFalse(pantalla.Buscador.Anillo.Animando);
            }
        }
    }
}
