using System;
using System.Collections.Generic;
using System.Linq;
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
    /// La pantalla para elegir cliente o negocio (historia 3.4, parte 2): cada fila de la matriz con la pantalla del mapa
    /// real, cuentas falsas y un almacén en memoria (o uno que contesta cuando se le dice), TalkBack, textos y contraste.
    /// </summary>
    public partial class PruebasCuentas
    {
        /// <summary>Abre la app con un almacén y entra con Google como Ana (cuenta nueva si el almacén no tiene su documento).</summary>
        void EntrarConAlmacen(IAlmacen almacen, bool bienvenidaVista = true)
        {
            ConAlmacen(almacen);
            Abrir(bienvenidaVista);
            anuncios.Clear();
            AbrirEntrada();
            pantalla.Cuenta.PulsarEntrar();
        }

        PantallaTipoCuenta Eleccion => pantalla.VistaTipoCuenta;

        [Test]
        public void TipoPantalla_CuentaNueva_SaleSinMarcaYContinuarInactivo()
        {
            EntrarConAlmacen(new AlmacenEnMemoria());
            Assert.IsFalse(pantalla.CuentaAbierta);
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsTrue(pantalla.ModalUbicacionAbierta, "Modal: el mapa no responde debajo.");
            Assert.IsNull(Eleccion.Marcado);
            Assert.IsFalse(Eleccion.Cliente.Marcada);
            Assert.IsFalse(Eleccion.Negocio.Marcada);
            Assert.IsTrue(Eleccion.Continuar.ClassListContains(PantallaTipoCuenta.ClaseInactivo));
            Assert.AreEqual("¿Cómo vas a usar PriceMap?", Eleccion.Titulo.text);
            Assert.AreEqual("Elige el tipo de cuenta.", Eleccion.Para.text);
            Assert.AreEqual("No podrás cambiarlo después.", Eleccion.Aviso.text);
            Assert.AreEqual("Continuar", Eleccion.Continuar.text);
            Assert.AreSame(Eleccion, arbol.Q("hueco-tipo-cuenta").Children().Single());
            Assert.IsFalse(pantalla.Toast.Visible, "El saludo no se queda tapado ni a medias: se da al elegir.");
            CollectionAssert.DoesNotContain(anuncios, "Hola, Ana");
        }

        [Test]
        public void TipoPantalla_ClienteLuegoNegocioYContinuar_UnaMarcaEligeNegocioYSaluda()
        {
            var almacen = new AlmacenEnMemoria();
            EntrarConAlmacen(almacen);
            Eleccion.Marcar(TipoCuenta.Cliente);
            Assert.IsTrue(Eleccion.Cliente.Marcada);
            Assert.IsTrue(Eleccion.Cliente.ClassListContains(PantallaTipoCuenta.ClaseMarcada));
            Assert.IsFalse(Eleccion.Continuar.ClassListContains(PantallaTipoCuenta.ClaseInactivo));
            Assert.IsEmpty(almacen.Escrituras, "Marcar no elige.");
            Eleccion.Marcar(TipoCuenta.Negocio);
            Assert.IsFalse(Eleccion.Cliente.Marcada, "Una sola marca a la vez.");
            Assert.IsFalse(Eleccion.Cliente.ClassListContains(PantallaTipoCuenta.ClaseMarcada));
            Assert.IsTrue(Eleccion.Negocio.Marcada);
            Assert.IsNull(cuentas.Tipo);

            Eleccion.PulsarContinuar();
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.AreEqual("negocio", almacen.Escrituras.Single().campos["tipo"]);
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual("Hola, Ana", pantalla.Toast.Texto.text);
            Assert.AreEqual(1, anuncios.Count(a => a == "Hola, Ana"));
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
            Assert.IsNull(pantalla.Accesibilidad.Exclusivo);
            Assert.AreEqual("A", pantalla.Buscador.Inicial.text);
        }

        [Test]
        public void TipoPantalla_ContinuarSinMarca_NoPasaNada()
        {
            var almacen = new AlmacenEnMemoria();
            EntrarConAlmacen(almacen);
            Eleccion.PulsarContinuar();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test]
        public void TipoPantalla_Atras_CierraLaSesionSinAvisoYElFocoAlAvatar()
        {
            EntrarConAlmacen(new AlmacenEnMemoria());
            Eleccion.Marcar(TipoCuenta.Cliente);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.IsNull(cuentas.Usuario);
            Assert.IsNull(cuentas.Tipo, "Marcar no es elegir.");
            Assert.AreEqual(1, google.Salidas);
            Assert.IsFalse(SeVe(pantalla.Buscador.Inicial), "El avatar, sin letra.");
            Assert.IsFalse(pantalla.Toast.Visible, "Sin ningún aviso.");
            CollectionAssert.DoesNotContain(anuncios, "Hola, Ana");
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
            Assert.IsNull(pantalla.Accesibilidad.Exclusivo);

            // Al volver a entrar, otra vez sin marca y, al elegir, el saludo
            AbrirEntrada();
            pantalla.Cuenta.PulsarEntrar();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsNull(Eleccion.Marcado);
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.AreEqual("Hola, Ana", pantalla.Toast.Texto.text);
        }

        [Test]
        public void TipoPantalla_ConLaBienvenidaDelante_SaleAlCerrarla()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Abrir(bienvenidaVista: false);
            google.Poner(CuentasFalsas.Ana); // la sesión guardada llega con la bienvenida delante
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsTrue(pantalla.BienvenidaAbierta);
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.AreEqual(0, arbol.Q("hueco-tipo-cuenta").childCount);
            TerminarBienvenida();
            Assert.IsFalse(pantalla.CuentaAbierta, "Con sesión, «Crea tu cuenta» no sale.");
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.AreSame(Eleccion, pantalla.Accesibilidad.Exclusivo);
            Assert.AreSame(Eleccion.Titulo, pantalla.Accesibilidad.Enfocado);
        }

        [Test]
        public void TipoPantalla_ConLaSesionGuardadaEligiendoAlAbrir_Sale()
        {
            ConAlmacen(new AlmacenEnMemoria());
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsFalse(pantalla.Toast.Visible, "No ha entrado ahora: sin saludo.");
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.IsFalse(pantalla.Toast.Visible);
        }

        [Test]
        public void TipoPantalla_SegundoMovilConTipo_NoSale()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, Campos(("tipo", "negocio")));
            EntrarConAlmacen(almacen);
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual(1, anuncios.Count(a => a == "Hola, Ana"));
        }

        [Test]
        public void TipoPantalla_ElServidorContestaDespues_ElSaludoSeQuitaYVuelveAlElegir()
        {
            var almacen = new AlmacenGuion();
            EntrarConAlmacen(almacen);
            Assert.IsFalse(pantalla.TipoCuentaAbierta, "Mientras se espera al servidor no se enseña nada.");
            Assert.IsTrue(pantalla.Toast.Visible);
            almacen.Avisar(delMovil: true, null);
            Assert.IsFalse(pantalla.TipoCuentaAbierta, "La copia del móvil sin tipo no dice nada.");
            almacen.Avisar(delMovil: false, null);
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsFalse(pantalla.Toast.Visible, "El toast no queda tapado.");
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual("Hola, Ana", pantalla.Toast.Texto.text);
            Assert.AreEqual(2, anuncios.Count(a => a == "Hola, Ana"));
        }

        [Test]
        public void TipoPantalla_LoCompartidoEsperaAQueSeCierre()
        {
            EntrarConAlmacen(new AlmacenEnMemoria());
            pantalla.RecibirCompartido("Calle Ancha");
            Assert.IsTrue(pantalla.CompartidoPendiente);
            Assert.IsFalse(pantalla.AplicarCompartidoPendiente());
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.IsTrue(pantalla.AplicarCompartidoPendiente());
        }

        [Test]
        public void TipoPantalla_ElAvatarNoAbreNadaConEllaDelante()
        {
            EntrarConAlmacen(new AlmacenEnMemoria());
            AbrirEntrada();
            Assert.IsFalse(pantalla.CuentaAbierta);
            Assert.IsFalse(pantalla.Toast.Visible);
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
        }

        [Test]
        public void TipoPantalla_AlDestruirLaPantallaYaNoEscucha()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Abrir();
            Destruir();
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
        }

        // ───────────────────────── Con algo debajo ─────────────────────────

        /// <summary>Ficha del bar abierta con el foco en su botón de cerrar; una acción que exige cuenta; entra (cuenta nueva).</summary>
        VisualElement EntrarDesdeLaFicha()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Abrir();
            pantalla.AbrirFicha(BarPepe);
            var boton = pantalla.Ficha.BotonCerrar;
            pantalla.Accesibilidad.PedirFoco(boton);
            cuentas.ExigirCuenta(() => { });
            pantalla.Cuenta.PulsarEntrar();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsTrue(pantalla.FichaAbierta);
            CollectionAssert.DoesNotContain(Recorrido(), T(ClavesTexto.FichaCerrar), "TalkBack no llega a la ficha.");
            return boton;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TipoPantalla_DesdeUnaFicha_LaFichaSigueYElFocoVuelveAElla(bool elegir)
        {
            var boton = EntrarDesdeLaFicha();
            if (elegir)
            {
                Eleccion.Marcar(TipoCuenta.Cliente);
                Eleccion.PulsarContinuar();
            }
            else Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.IsTrue(pantalla.FichaAbierta);
            Assert.IsTrue(pantalla.Accesibilidad.Modal, "La de la ficha.");
            Assert.IsNull(pantalla.Accesibilidad.Exclusivo);
            CollectionAssert.Contains(Recorrido(), T(ClavesTexto.FichaCerrar));
            Assert.AreSame(boton, pantalla.Accesibilidad.Enfocado);
            Assert.AreEqual(elegir, cuentas.Usuario != null);
        }

        [Test]
        public void TipoPantalla_AlLlegarConEllaDelante_AlElegirElFocoVaAFinalizar()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Abrir(conRutas: true);
            pantalla.AbrirFicha(BarPepe);
            pantalla.Ficha.Acciones.PulsarIr();
            pantalla.Iniciar();
            Assert.IsTrue(pantalla.Navegando);
            cuentas.ExigirCuenta(() => { });
            pantalla.Cuenta.PulsarEntrar();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            gps.Mover(Usuario);
            Assert.IsTrue(pantalla.LlegadaVisible);
            CollectionAssert.DoesNotContain(Recorrido(), T(ClavesTexto.RutaFinalizar));
            Eleccion.Marcar(TipoCuenta.Negocio);
            Eleccion.PulsarContinuar();
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.AreSame(pantalla.HojaLlegada.Finalizar, pantalla.Accesibilidad.Enfocado);
            CollectionAssert.Contains(Recorrido(), T(ClavesTexto.RutaFinalizar));
        }

        [Test]
        public void TipoPantalla_ConLaCapsulaOculta_ElFocoNoVaAlAvatar()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Abrir(conRutas: true);
            pantalla.AbrirFicha(BarPepe);
            pantalla.Ficha.Acciones.PulsarIr();
            pantalla.Iniciar();
            Assert.IsTrue(pantalla.Navegando);
            Assert.IsFalse(pantalla.Buscador.Visible, "Con la ruta, la cápsula está oculta.");
            google.Poner(CuentasFalsas.Ana); // la sesión guardada llega navegando
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.IsNotNull(pantalla.Accesibilidad.Enfocado);
            Assert.AreNotSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
        }

        [Test]
        public void TipoPantalla_ConElMenuDePreciosAbierto_SeCierraAlSalir()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            Abrir();
            google.Poner(CuentasFalsas.Ana); // aún sin leer el documento
            var delMapa = Recorrido();
            pantalla.AlternarMenu();
            Assert.IsTrue(pantalla.MenuAbierto);
            almacen.Avisar(delMovil: false, null);
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.IsFalse(pantalla.MenuAbierto);
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
            delMapa.Add(Textos.T(ClavesTexto.PreguntasNinguna));
            CollectionAssert.AreEqual(delMapa, Recorrido());
        }

        [Test]
        public void TipoPantalla_ConLaExplicacionDeLaUbicacionDelante_SaleAlCerrarla()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            Abrir();
            google.Poner(CuentasFalsas.Ana);
            pantalla.TocarUbicacion();
            Assert.IsTrue(pantalla.ExplicacionAbierta);
            almacen.Avisar(delMovil: false, null);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsFalse(pantalla.TipoCuentaAbierta, "No sale encima de la ventana de la ubicación.");
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.ExplicacionAbierta);
            Assert.IsTrue(pantalla.TipoCuentaAbierta, "Sale al cerrarla.");
            Assert.IsTrue(pantalla.Accesibilidad.Modal);
            Assert.AreSame(Eleccion, pantalla.Accesibilidad.Exclusivo);
            Assert.AreSame(Eleccion.Titulo, pantalla.Accesibilidad.Enfocado);
            Eleccion.Marcar(TipoCuenta.Cliente);
            Eleccion.PulsarContinuar();
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
        }

        // ───────────────────────── TalkBack ─────────────────────────

        [Test]
        public void TipoPantalla_TalkBack_SoloSusElementosYLasTarjetasDicenSiEstanMarcadas()
        {
            EntrarConAlmacen(new AlmacenEnMemoria());
            var acc = pantalla.Accesibilidad;
            Assert.IsTrue(acc.Modal);
            Assert.AreSame(Eleccion, acc.Exclusivo);
            Assert.AreSame(Eleccion.Titulo, acc.Enfocado);
            var cliente = "Cliente. Descubre precios y gana monedas aportando.";
            var negocio = "Negocio. Gestiona los precios de tu local.";
            CollectionAssert.AreEqual(new[]
            {
                ("¿Cómo vas a usar PriceMap?", false), ("Elige el tipo de cuenta.", false), (cliente, false), (negocio, false),
                ("No podrás cambiarlo después.", false), ("Continuar", false),
            }, acc.RecorridoConEstado());
            Eleccion.Marcar(TipoCuenta.Negocio);
            CollectionAssert.AreEqual(new[] { (cliente, false), (negocio, true) },
                acc.RecorridoConEstado().Where(e => e.etiqueta == cliente || e.etiqueta == negocio));
            Assert.AreEqual(1, anuncios.Count(a => a == "Negocio, seleccionado"));
            Eleccion.Marcar(TipoCuenta.Negocio);
            Assert.AreEqual(1, anuncios.Count(a => a == "Negocio, seleccionado"), "Marcar la marcada no dice nada.");
        }

        [Test]
        public void TipoPantalla_TalkBack_LosNodosElValorDeContinuarYElDobleToque()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            ConAlmacen(new AlmacenEnMemoria());
            Abrir();
            if (AssistiveSupport.activeHierarchy == null) Assert.Ignore("En este editor no se puede activar una jerarquía de accesibilidad.");
            AbrirEntrada();
            pantalla.Cuenta.PulsarEntrar();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
            Assert.AreEqual(6, AssistiveSupport.activeHierarchy.rootNodes.Count, "Solo sus elementos.");
            Assert.AreEqual(AccessibilityRole.Button, Nodo(Eleccion.Cliente).role);
            Assert.AreEqual(AccessibilityRole.StaticText, Nodo(Eleccion.Aviso).role);
            Assert.AreEqual("No disponible hasta que elijas un tipo", Nodo(Eleccion.Continuar).value);
            Activar(Eleccion.Continuar);
            Assert.IsTrue(pantalla.TipoCuentaAbierta, "Sin marca, el doble toque en «Continuar» no hace nada.");
            Activar(Eleccion.Negocio);
            Assert.IsTrue(Nodo(Eleccion.Negocio).state.HasFlag(AccessibilityState.Selected));
            Assert.IsFalse(Nodo(Eleccion.Cliente).state.HasFlag(AccessibilityState.Selected));
            Assert.AreEqual("", Nodo(Eleccion.Continuar).value);
            Activar(Eleccion.Cliente);
            Assert.IsTrue(Nodo(Eleccion.Cliente).state.HasFlag(AccessibilityState.Selected));
            Assert.IsFalse(Nodo(Eleccion.Negocio).state.HasFlag(AccessibilityState.Selected));
            Activar(Eleccion.Continuar);
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
        }

        // ───────────────────────── Textos y aspecto ─────────────────────────

        [Test]
        public void TipoPantalla_TextosDeLaMaquetaEnEspanol()
        {
            var claves = ClavesTexto.Todas.Where(c => c.StartsWith("tipocuenta.")).ToList();
            Assert.AreEqual(11, claves.Count);
            foreach (var c in claves) Assert.IsNotEmpty(T(c), c);
            Assert.AreEqual("Cliente", T(ClavesTexto.TipoCuentaCliente));
            Assert.AreEqual("Descubre precios y gana monedas aportando.", T(ClavesTexto.TipoCuentaClientePara));
            Assert.AreEqual("Negocio", T(ClavesTexto.TipoCuentaNegocio));
            Assert.AreEqual("Gestiona los precios de tu local.", T(ClavesTexto.TipoCuentaNegocioPara));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TipoPantalla_CumpleElContraste(bool oscuro)
        {
            var c = PruebasContraste.Tema(oscuro);
            float Contraste(string a, string b) => PruebasContraste.Contraste(c[a], c[b]);
            foreach (var fondo in new[] { "surface", "surface-2" })
            {
                Assert.GreaterOrEqual(Contraste("text", fondo), 4.5f, "nombre sobre " + fondo);
                Assert.GreaterOrEqual(Contraste("muted", fondo), 4.5f, "frase sobre " + fondo);
                Assert.GreaterOrEqual(Contraste("accent", fondo), 3f, "borde y círculo marcados sobre " + fondo);
                Assert.GreaterOrEqual(Contraste("accent-text", "surface-2"), 3f, "icono");
            }
            Assert.GreaterOrEqual(Contraste("control-edge", "surface"), 3f, "círculo sin marcar");
            Assert.GreaterOrEqual(Contraste("muted", "bg"), 4.5f, "aviso");
            Assert.GreaterOrEqual(Contraste("muted", "boton-inactivo"), 4.5f, "«Continuar» apagado");
            Assert.GreaterOrEqual(Contraste("accent-ink", "accent"), 4.5f, "«Continuar»");
        }

        [Test]
        public void TipoPantalla_LaPaginaSeDesplazaContinuarFueraYEstilosDeTarjetaYZonaSegura()
        {
            ConAlmacen(new AlmacenEnMemoria());
            google.Poner(CuentasFalsas.Ana);
            var vista = new PantallaTipoCuenta(cuentas, T);
            Assert.IsInstanceOf<ScrollView>(vista.Pagina);
            Assert.IsTrue(vista.Pagina.Contains(vista.Negocio), "Las tarjetas se desplazan con la página.");
            Assert.IsFalse(vista.Pagina.Contains(vista.Continuar), "«Continuar» se ve siempre.");
            StringAssert.Contains("min-height: var(--zona-tactil-min);", Regla(@"\.tipo-cuenta__tarjeta,\n\.tipo-cuenta__tarjeta:hover,\n\.tipo-cuenta__tarjeta:active"));
            StringAssert.Contains("min-height: var(--bienvenida-boton-alto);", Regla(@"\.explicacion-ubicacion__boton\.cuenta__boton"));
            StringAssert.Contains("white-space: normal;", Regla(@"\.tipo-cuenta__aviso")); // los textos, en varias líneas
            vista.PonerZonaSegura(1f, 30f, 2f, 20f);
            Assert.AreEqual(30f, vista.style.paddingTop.value.value);
            Assert.AreEqual(20f, vista.style.paddingBottom.value.value);
        }
    }

    /// <summary>
    /// La pantalla del tipo de cuenta en un panel del tamaño del Redmi (1080 × 2400 px a 2,75) y los toques repartidos por el
    /// panel, sin decirle a quién van (como PruebasGestosEnPanel); también con el texto al 200 %.
    /// </summary>
    public class PruebasTipoCuentaEnPanel
    {
        GameObject objeto;
        RenderTexture textura;
        PanelSettings ajustes;
        VisualElement raiz;
        AlmacenEnMemoria almacen;
        CuentasFalsas google;
        ServicioCuentas cuentas;
        PantallaTipoCuenta vista;

        class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        [SetUp]
        public void Crear()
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
            almacen = new AlmacenEnMemoria();
            google = new CuentasFalsas();
            cuentas = new ServicioCuentas(google, null, new Preferencias(), (_, __) => Task.CompletedTask, almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(cuentas.Eligiendo);
            vista = new PantallaTipoCuenta(cuentas);
            raiz.Q("hueco-tipo-cuenta").Add(vista);
            Disponer();
        }

        [TearDown]
        public void Limpiar()
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes);
            textura.Release();
            Object.DestroyImmediate(textura);
            Textos.Forzados = null;
            EscalaFuente.Forzada = null;
        }

        void Disponer()
        {
            var panel = raiz.panel;
            panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(panel, null);
        }

        void Dedo(EventType tipo, Vector2 punto)
        {
            var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
            using (EventBase e = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema))
                raiz.panel.visualTree.SendEvent(e);
            Disponer();
        }

        void Tocar(VisualElement elemento)
        {
            var punto = elemento.worldBound.center;
            Dedo(EventType.MouseDown, punto);
            Dedo(EventType.MouseUp, punto);
        }

        [Test]
        public void ConElDedo_UnaMarcaYContinuarElige()
        {
            Tocar(vista.Continuar);
            Assert.IsTrue(cuentas.Eligiendo, "Sin marca, «Continuar» no hace nada.");
            Tocar(vista.Cliente);
            Assert.AreEqual(TipoCuenta.Cliente, vista.Marcado);
            Tocar(vista.Negocio);
            Assert.AreEqual(TipoCuenta.Negocio, vista.Marcado);
            Assert.IsFalse(vista.Cliente.Marcada);
            Assert.IsEmpty(almacen.Escrituras);
            Tocar(vista.Continuar);
            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.IsFalse(cuentas.Eligiendo);
            Assert.AreEqual("negocio", almacen.Escrituras.Single().campos["tipo"]);
        }

        [Test]
        public void ConElTextoNormal_CabeEnteraYLasZonasLleganA48()
        {
            Assert.AreEqual(1080f / 2.75f, vista.worldBound.width, 1f);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            Assert.LessOrEqual(contenido, visto + 0.5f, "Con el texto normal no hace falta desplazar.");
            foreach (var e in new VisualElement[] { vista.Cliente, vista.Negocio, vista.Continuar })
                Assert.GreaterOrEqual(e.worldBound.height, 47.5f, e.name);
            Assert.LessOrEqual(vista.Continuar.worldBound.yMax, raiz.worldBound.yMax + 0.5f);
            Assert.GreaterOrEqual(vista.Negocio.worldBound.yMin, vista.Cliente.worldBound.yMax, "En columna.");
            Assert.AreEqual(vista.Cliente.worldBound.width, vista.Negocio.worldBound.width, 0.5f);
        }

        static Vector2 Medida(VisualElement e) => e.worldBound.size;

        // Con el redondeo a píxel del panel (2,75 px por dp), medio dp de margen
        static void Igual(Vector2 esperado, Vector2 medido, string que)
        {
            Assert.AreEqual(esperado.x, medido.x, 0.5f, que + " (ancho)");
            Assert.AreEqual(esperado.y, medido.y, 0.5f, que + " (alto)");
        }

        [Test]
        public void Al200_LosIconosYLosCirculosNoEncogen()
        {
            var elementos = new VisualElement[]
            {
                vista.Cliente.Icono, vista.Cliente.Glifo, vista.Cliente.Anillo, vista.Cliente.Punto,
                vista.Negocio.Icono, vista.Negocio.Glifo, vista.Negocio.Anillo, vista.Negocio.Punto, vista.Info,
            };
            var al100 = elementos.Select(Medida).ToArray();
            Igual(new Vector2(52f, 52f), al100[0], "El cuadro del icono, 52 dp");
            Igual(new Vector2(26f, 26f), al100[1], "El icono, 26 dp");
            Igual(new Vector2(24f, 24f), al100[2], "El círculo, 24 dp");
            Igual(new Vector2(20f, 20f), al100[8], "El icono del aviso, 20 dp");
            EscalaFuente.Forzada = () => 2f;
            EscalaFuente.Aplicar(vista, 2f);
            Disponer();
            Disponer();
            for (int i = 0; i < elementos.Length; i++)
                Igual(al100[i], Medida(elementos[i]), $"{elementos[i].name} mide lo mismo al 200 %");
        }

        [Test]
        public void Al200_LaPaginaSeDesplazaSinCortesYContinuarSeVe()
        {
            EscalaFuente.Forzada = () => 2f;
            EscalaFuente.Aplicar(vista, 2f);
            Disponer();
            Disponer();
            Assert.AreEqual(32f, vista.Cliente.Para.resolvedStyle.fontSize, 0.5f, "La frase, al 200 %.");
            Assert.LessOrEqual(vista.Continuar.worldBound.yMax, raiz.worldBound.yMax + 0.5f, "«Continuar», dentro de la pantalla.");
            Assert.GreaterOrEqual(vista.Pagina.contentViewport.layout.height, 100f, "La página sigue teniendo sitio.");
            foreach (var t in new[] { vista.Titulo, vista.Para, vista.Cliente.Nombre, vista.Cliente.Para, vista.Negocio.Nombre, vista.Negocio.Para, vista.Aviso })
            {
                var caja = t.contentRect;
                var necesita = t.MeasureTextSize(t.text, caja.width + 1f, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                Assert.LessOrEqual(necesita.y, caja.height + 1f, $"«{t.text}» no se corta.");
                foreach (var palabra in t.text.Split(' '))
                    Assert.LessOrEqual(t.MeasureTextSize(palabra, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x,
                        caja.width + 1f, $"«{palabra}» cabe a lo ancho.");
            }
            // Hasta el final: «Negocio» se ve entera
            vista.Pagina.scrollOffset = new Vector2(0f, 100000f);
            Disponer();
            Assert.LessOrEqual(vista.Negocio.worldBound.yMax, vista.Pagina.contentViewport.worldBound.yMax + 0.5f);
            Tocar(vista.Negocio);
            Assert.AreEqual(TipoCuenta.Negocio, vista.Marcado, "Desplazada, se puede tocar.");
        }
    }
}
