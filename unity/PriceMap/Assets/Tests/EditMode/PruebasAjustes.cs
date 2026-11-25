using System;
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
    /// <summary>
    /// Ajustes de la app (historia 3.5, parte 2): la matriz del spec con los servicios y la pantalla del mapa reales y los
    /// permisos falsos (abrir, tema, botón sol/luna, modo por defecto, voz, permiso bloqueado, reducir animaciones, aviso y
    /// atrás), lo guardado al reabrir, TalkBack y, en un panel del móvil, 48 dp y el texto al 200 %.
    /// </summary>
    public class PruebasAjustes
    {
        static readonly DateTime Ahora = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
        static readonly Coordenada Centro = new Coordenada(36.7779, -6.3528);
        static readonly Lugar BarPepe = new Lugar("bar-pepe", "Bar Pepe", "Bar", Plantilla.Hosteleria, Centro, "Calle Ancha, 3");
        static string T(string clave) => PrepararInterfaz.TextosEs[clave];

        // ───────────────────────── Dobles ─────────────────────────

        internal class Preferencias : IPreferencias
        {
            public readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        internal class Sistema : ITemaSistema, IAccesibilidadSistema
        {
            public bool EsOscuro { get; set; }
            public bool AnimacionesQuitadas { get; set; }
        }

        class UbicacionFalsa : IUbicacion
        {
            public EstadoUbicacion Estado { get; set; } = EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; set; } = Centro;
            public float? Rumbo => null;
            public event Action Cambiado;
            public bool PuedePedirPermiso { get; set; } = true;
            public int Permisos, Ajustes;
            public void PedirPermiso() => Permisos++;
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() => Ajustes++;
            public bool RutaActiva => false;
            public bool RutaSoloPrimerPlano { get; set; }
            public Resultado<bool> IniciarRuta(string textoNotificacion) => Resultado<bool>.Exito(false);
            public void ActualizarNotificacion(string textoNotificacion) { }
            public void TerminarRuta() { }
            public void Poner(EstadoUbicacion estado) { Estado = estado; Cambiado?.Invoke(); }
        }

        class NotificacionesFalsas : INotificaciones
        {
            public EstadoNotificaciones Estado { get; set; } = EstadoNotificaciones.Concedido;
            public bool PuedePedir { get; set; } = true;
            public event Action Cambiado;
            public int Permisos, Ajustes;
            public void PedirPermiso() => Permisos++;
            public void AbrirAjustes() => Ajustes++;
            public void Poner(EstadoNotificaciones estado) { Estado = estado; Cambiado?.Invoke(); }
        }

        class VozCallada : IVoz
        {
            public void Hablar(string texto) { }
            public void Parar() { }
        }

        class SinRutas : IRutas
        {
            public Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo, CancellationToken ct) =>
                new TaskCompletionSource<Resultado<Ruta>>().Task;
        }

        class MapaFalso : IMapa
        {
            public void Centrar(Coordenada destino) { }
            public void Centrar(Coordenada destino, PuntoPantalla enPantalla) { }
            public readonly List<Tema> Temas = new List<Tema>();
            public void AplicarTema(Tema tema) => Temas.Add(tema);
            public void Acercar() { }
            public void Alejar() { }
            public PuntoPantalla Proyectar(Coordenada punto) => new PuntoPantalla(100f, 100f, 900f);
            public IReadOnlyList<PuntoInteres> PuntosInteres => Array.Empty<PuntoInteres>();
            public event Action PuntosInteresCambiados { add { } remove { } }
            public float DistanciaCamara => 900f;
            public float Giro => 0f;
            public Coordenada Centro => PruebasAjustes.Centro;
            public void OrientarNorte() { }
            public event Action<PuntoPantalla> Toque { add { } remove { } }
            public event Action<PuntoPantalla> PulsacionLarga { add { } remove { } }
            public Coordenada? Desproyectar(PuntoPantalla punto) => PruebasAjustes.Centro;
            public void MostrarRuta(IReadOnlyList<Coordenada> puntos, bool aproximada = false) { }
            public void QuitarRuta() { }
            public void Encuadrar(IReadOnlyList<Coordenada> puntos, RectPantalla libre) { }
        }

        class Repositorio : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] { BarPepe });
        }

        // ───────────────────────── Montaje ─────────────────────────

        readonly List<GameObject> objetos = new List<GameObject>();
        SynchronizationContext contextoAntes;
        Preferencias prefs;
        Sistema sistema;
        UbicacionFalsa gps;
        NotificacionesFalsas notificaciones;
        ServicioTema tema;
        ServicioAjustes ajustes;
        ServicioVoz voz;
        PantallaMapa pantalla;
        MapaFalso mapa;

        [SetUp]
        public void Preparar()
        {
            contextoAntes = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = T;
            prefs = new Preferencias();
            sistema = new Sistema();
            gps = new UbicacionFalsa();
            notificaciones = new NotificacionesFalsas();
        }

        [TearDown]
        public void Limpiar()
        {
            foreach (var o in objetos) if (o != null) Object.DestroyImmediate(o);
            objetos.Clear();
            AccesibilidadPantalla.LectorForzado = null;
            Textos.Forzados = null;
            EscalaFuente.Forzada = null;
            SynchronizationContext.SetSynchronizationContext(contextoAntes);
        }

        /// <summary>Abre la app (como Componer) sin cuenta, con los ajustes guardados en prefs.</summary>
        void Abrir(bool componer = false)
        {
            prefs.Guardar(ServicioBienvenida.ClaveVista, "1");
            var objeto = new GameObject("Pantalla de prueba");
            objetos.Add(objeto);
            if (componer)
            {
                objeto.SetActive(false);
                var documento = objeto.AddComponent<UIDocument>();
                documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            }
            pantalla = objeto.AddComponent<PantallaMapa>();
            objeto.SetActive(true);
            var arbol = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml").Instantiate();
            tema = new ServicioTema(prefs, sistema);
            ajustes = new ServicioAjustes(prefs);
            var filtro = new ServicioFiltro(prefs);
            var lugares = new ServicioLugares(new Repositorio());
            lugares.Cargar();
            mapa = new MapaFalso();
            var ubicacion = new ServicioUbicacion(gps, prefs);
            Task Nunca(TimeSpan t, CancellationToken ct) => new TaskCompletionSource<bool>().Task;
            var rutas = new ServicioRutas(new SinRutas(), null, Nunca);
            var navegacion = new ServicioNavegacion(ubicacion, rutas, Nunca);
            voz = new ServicioVoz(navegacion, new VozCallada(), prefs);
            var cuentas = new ServicioCuentas(new CuentasFalsas(), null, prefs, (_, __) => Task.CompletedTask, new AlmacenEnMemoria());
            if (componer)
            {
                Assert.IsTrue(Arranque.Arranque.Componer(mapa, pantalla, tema, lugares, filtro, Ahora, ubicacion, sistema,
                    rutas: rutas, navegacion: navegacion, voz: voz, cuentas: cuentas, ajustes: ajustes, notificaciones: notificaciones));
            }
            else
            {
                tema.Cambiado += mapa.AplicarTema;
                pantalla.Inicializar(mapa, tema, lugares, Ahora, arbol, filtro, ubicacion, sistema,
                    busqueda: new ServicioBusqueda(lugares, mapa, Ahora), rutas: rutas, navegacion: navegacion, voz: voz, cuentas: cuentas,
                    ajustes: ajustes, notificaciones: notificaciones);
                tema.Iniciar();
                filtro.Iniciar();
                ubicacion.Iniciar();
            }
            pantalla.Buscador.Medir(800f);
        }

        PantallaAjustes AbrirAjustes()
        {
            pantalla.TocarAvatar();
            Assert.IsTrue(pantalla.PerfilAbierto);
            var fila = pantalla.Perfil.FilaDe(ClavesTexto.AjustesFila);
            Assert.IsNotNull(fila, "El perfil sin cuenta tiene «Ajustes de la app».");
            fila.Pulsar();
            Assert.IsTrue(pantalla.AjustesAbiertos);
            return pantalla.Ajustes;
        }

        // ───────────────────────── Servicios ─────────────────────────

        [Test]
        public void TemaSistema_SigueAlMovilAlVolverYSeRecuerda()
        {
            var t = new ServicioTema(prefs, sistema);
            t.Iniciar();
            Assert.AreEqual(PreferenciaTema.Sistema, t.Preferencia, "Sin nada guardado, Sistema.");
            var vistos = new List<Tema>();
            t.Cambiado += vistos.Add;
            sistema.EsOscuro = true;
            t.ReleerSistema();
            CollectionAssert.AreEqual(new[] { Tema.Oscuro }, vistos, "El móvil cambia a oscuro y se vuelve a la app: oscuro.");

            t.Elegir(PreferenciaTema.Claro);
            sistema.EsOscuro = false;
            t.ReleerSistema();
            sistema.EsOscuro = true;
            t.ReleerSistema();
            Assert.AreEqual(Tema.Claro, t.Actual, "Forzado, no sigue al móvil.");

            var reabierta = new ServicioTema(prefs, sistema);
            reabierta.Iniciar();
            Assert.AreEqual(PreferenciaTema.Claro, reabierta.Preferencia, "Se recuerda al reabrir.");
            reabierta.Elegir(PreferenciaTema.Sistema);
            Assert.AreEqual("sistema", prefs.Leer(ServicioTema.ClavePreferencia));
            Assert.AreEqual(Tema.Oscuro, reabierta.Actual);
        }

        [Test]
        public void BotonSolLuna_ConSistemaFuerzaElContrario()
        {
            sistema.EsOscuro = true;
            var t = new ServicioTema(prefs, sistema);
            t.Iniciar();
            int preferencias = 0;
            t.PreferenciaCambiada += () => preferencias++;
            t.Alternar();
            Assert.AreEqual(Tema.Claro, t.Actual);
            Assert.AreEqual(PreferenciaTema.Claro, t.Preferencia, "Ajustes marca Claro.");
            Assert.AreEqual(1, preferencias);
            t.Alternar();
            Assert.AreEqual(PreferenciaTema.Oscuro, t.Preferencia);
        }

        [TestCase(ReducirAnimaciones.Sistema, false, false)]
        [TestCase(ReducirAnimaciones.Sistema, true, true)]
        [TestCase(ReducirAnimaciones.Si, false, true)]
        [TestCase(ReducirAnimaciones.No, true, false)]
        public void ReducirAnimaciones_ConElSistema(ReducirAnimaciones reducir, bool sistemaSin, bool quitadas)
        {
            var a = new ServicioAjustes(prefs);
            a.ElegirReducir(reducir);
            Assert.AreEqual(quitadas, new ServicioAjustes(prefs).AnimacionesQuitadas(sistemaSin), "Igual tras reabrir.");
        }

        [Test]
        public void ModoDeViaje_SeGuardaYSeRecuerda()
        {
            var a = new ServicioAjustes(prefs);
            Assert.AreEqual(ModoViaje.Coche, a.ModoViaje, "La primera vez, en coche.");
            a.ElegirModoViaje(ModoViaje.APie);
            Assert.AreEqual(ModoViaje.APie, new ServicioAjustes(prefs).ModoViaje);
        }

        // ───────────────────────── Pantalla ─────────────────────────

        [TestCase(false)]
        [TestCase(true)]
        public void ClaroGuardado_NoAplicaOscuroAntesDeIniciar(bool componer)
        {
            prefs.Guardar(ServicioTema.ClavePreferencia, "claro");
            sistema.EsOscuro = true;
            Abrir(componer);
            CollectionAssert.AreEqual(new[] { Tema.Claro }, mapa.Temas);
        }

        [Test]
        public void Componer_EntregaAjustesYNotificacionesALaPantalla()
        {
            notificaciones.Estado = EstadoNotificaciones.Denegado;
            Abrir(componer: true);
            var vista = AbrirAjustes();
            vista.ModoViaje.Opciones[1].Pulsar();
            Assert.AreEqual(ModoViaje.APie, ajustes.ModoViaje);
            Assert.AreEqual(T(ClavesTexto.AjustesNotificacionesNo), vista.EstadoNotificaciones.text);
            vista.ActivarLasNotificaciones();
            Assert.AreEqual(1, notificaciones.Permisos);
        }

        [Test]
        public void Guardados_AbreFichaYComoLlegarAPieYSinAnimaciones()
        {
            prefs.Guardar(ServicioAjustes.ClaveModoViaje, "pie");
            prefs.Guardar(ServicioAjustes.ClaveReducirAnimaciones, "si");
            Abrir();
            Assert.IsFalse(sistema.AnimacionesQuitadas);
            Assert.IsTrue(pantalla.AnimacionesQuitadas);
            Assert.IsTrue(pantalla.Buscador.SinTransicion);
            pantalla.AbrirFicha(BarPepe);
            Assert.AreEqual(ModoViaje.APie, pantalla.Ficha.Acciones.Elegido);
            pantalla.Ficha.Acciones.PulsarIr();
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.AreEqual(ModoViaje.APie, pantalla.ComoLlegar.Modo);
        }

        [TestCase(EstadoUbicacion.Apagada, true)]
        [TestCase(EstadoUbicacion.Denegado, false)]
        public void ActivarUbicacion_ApagadaOBloqueadaAbreAjustes(EstadoUbicacion estado, bool puedePedir)
        {
            gps.Estado = estado;
            gps.PuedePedirPermiso = puedePedir;
            Abrir();
            AbrirAjustes().ActivarLaUbicacion();
            Assert.AreEqual(1, gps.Ajustes);
            Assert.AreEqual(0, gps.Permisos);
        }

        [Test]
        public void ActivarNotificaciones_SiPuedePedirPregunta()
        {
            notificaciones.Estado = EstadoNotificaciones.Denegado;
            notificaciones.PuedePedir = true;
            Abrir();
            AbrirAjustes().ActivarLasNotificaciones();
            Assert.AreEqual(1, notificaciones.Permisos);
            Assert.AreEqual(0, notificaciones.Ajustes);
        }

        [Test]
        public void TalkBack_ActivarApareceYDesapareceEnLaJerarquia()
        {
            Abrir();
            AccesibilidadPantalla.LectorForzado = () => true;
            var vista = AbrirAjustes();
            var acc = pantalla.Accesibilidad;
            Assert.IsNull(acc.NodoDe(vista.ActivarNotificaciones));
            Assert.IsNull(acc.NodoDe(vista.ActivarUbicacion));
            notificaciones.Poner(EstadoNotificaciones.Denegado);
            gps.Poner(EstadoUbicacion.Denegado);
            Assert.IsNotNull(acc.NodoDe(vista.ActivarNotificaciones));
            Assert.IsNotNull(acc.NodoDe(vista.ActivarUbicacion));
            notificaciones.Poner(EstadoNotificaciones.Concedido);
            gps.Poner(EstadoUbicacion.Activa);
            Assert.IsNull(acc.NodoDe(vista.ActivarNotificaciones));
            Assert.IsNull(acc.NodoDe(vista.ActivarUbicacion));
        }

        [Test]
        public void Abrir_SieteSeccionesEnOrdenYAtras()
        {
            Abrir();
            var vista = AbrirAjustes();
            CollectionAssert.AreEqual(new[]
            {
                ClavesTexto.AjustesApariencia, ClavesTexto.AjustesNavegacion, ClavesTexto.AjustesNotificaciones, ClavesTexto.AjustesPrivacidad,
                ClavesTexto.AjustesAccesibilidad, ClavesTexto.AjustesIdioma, ClavesTexto.AjustesAyuda,
            }, vista.Secciones);
            var recorrido = pantalla.Accesibilidad.RecorridoConEstado();
            Assert.AreEqual(T(ClavesTexto.AjustesTitulo), recorrido[0].etiqueta, "Modal exclusiva: primero su título.");
            Assert.IsFalse(recorrido.Any(r => r.etiqueta == T(ClavesTexto.PerfilTitulo)), "El perfil de debajo no está en el recorrido.");
            Assert.IsTrue(recorrido.Contains((T(ClavesTexto.AjustesSistema), true)), "«Sistema, seleccionado».");
            Assert.IsTrue(recorrido.Contains((T(ClavesTexto.AjustesOscuro), false)));
            StringAssert.Contains(T(ClavesTexto.AvisoCorreo), vista.Correo.text);
            Assert.IsTrue(vista.Correo.selection.isSelectable);

            // Aviso: el completo de la 3.1; atrás vuelve a Ajustes y luego al perfil
            vista.Controles().First(c => c.Elemento == vista.FilaAviso).Accion(); // la fila, como la activa TalkBack
            Assert.AreEqual(VistaAjustes.Aviso, vista.Vista);
            var aviso = pantalla.Accesibilidad.Recorrido();
            Assert.AreEqual(T(ClavesTexto.AvisoTitulo), aviso[0]);
            CollectionAssert.IsSubsetOf(new[] { T(ClavesTexto.AvisoDatos), T(ClavesTexto.AvisoResponsable), T(ClavesTexto.AvisoCorreo) }, aviso);
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual(VistaAjustes.Ajustes, vista.Vista);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.AjustesAbiertos);
            Assert.IsTrue(pantalla.PerfilAbierto, "De Ajustes al perfil.");
        }

        [Test]
        public void Tema_OscuroDesdeAjustesYElBotonSeVeEnAjustes()
        {
            Abrir();
            var vista = AbrirAjustes();
            vista.Tema.Opciones[2].Pulsar();
            Assert.AreEqual(Tema.Oscuro, tema.Actual);
            Assert.AreEqual("oscuro", prefs.Leer(ServicioTema.ClavePreferencia));
            Assert.AreEqual(2, vista.Tema.Elegida);
            vista.Tema.Opciones[0].Pulsar();
            tema.Alternar(); // el botón sol/luna con Sistema (claro): fuerza oscuro
            Assert.AreEqual(2, vista.Tema.Elegida, "Ajustes marca Oscuro.");
        }

        [Test]
        public void ModoPorDefecto_LaFichaSeAbreAPie()
        {
            Abrir();
            AbrirAjustes().ModoViaje.Opciones[1].Pulsar();
            pantalla.Atras();
            pantalla.Atras();
            pantalla.AbrirFicha(BarPepe);
            Assert.AreEqual(ModoViaje.APie, pantalla.Ficha.Acciones.Elegido, "La ficha (y con ella «Cómo llegar») en A pie.");
        }

        [Test]
        public void Voz_NadaComoEnLaFilaDeVoz()
        {
            Abrir();
            AbrirAjustes().Voz.Opciones[2].Pulsar();
            Assert.AreEqual(ModoVoz.Nada, voz.Modo);
            Assert.AreEqual("nada", prefs.Leer(ServicioVoz.ClavePreferencia));
        }

        [Test]
        public void PermisoBloqueado_ActivarAbreLosAjustesYAlVolverSeVeAlDia()
        {
            notificaciones.Estado = EstadoNotificaciones.Denegado;
            notificaciones.PuedePedir = false;
            gps.Estado = EstadoUbicacion.Denegado;
            gps.PuedePedirPermiso = true;
            Abrir();
            var vista = AbrirAjustes();
            Assert.AreEqual(T(ClavesTexto.AjustesNotificacionesNo), vista.EstadoNotificaciones.text);
            vista.ActivarLasNotificaciones();
            Assert.AreEqual(1, notificaciones.Ajustes, "Android ya no pregunta: los Ajustes del móvil.");
            Assert.AreEqual(0, notificaciones.Permisos);
            vista.ActivarLaUbicacion();
            Assert.AreEqual(1, gps.Permisos, "La ubicación aún puede preguntar: el diálogo.");

            notificaciones.Estado = EstadoNotificaciones.Concedido; // activadas en los Ajustes del móvil
            pantalla.LeerAccesibilidadSistema(); // al volver a la app
            Assert.AreEqual(T(ClavesTexto.AjustesNotificacionesSi), vista.EstadoNotificaciones.text);
            Assert.AreEqual(DisplayStyle.None, vista.ActivarNotificaciones.style.display.value);
        }

        [Test]
        public void ReducirAnimaciones_SiQuitaLaTransicionAlMomento()
        {
            Abrir();
            Assert.IsFalse(pantalla.Buscador.SinTransicion);
            var vista = AbrirAjustes();
            vista.Reducir.Opciones[1].Pulsar();
            Assert.IsTrue(pantalla.AnimacionesQuitadas, "Cámara sin suavizado ni acercamiento.");
            Assert.IsTrue(pantalla.Buscador.SinTransicion, "Buscador sin transición.");
            vista.Reducir.Opciones[0].Pulsar();
            Assert.IsFalse(pantalla.AnimacionesQuitadas, "Sistema, con el móvil animado.");
            sistema.AnimacionesQuitadas = true;
            pantalla.LeerAccesibilidadSistema();
            Assert.IsTrue(pantalla.Buscador.SinTransicion, "Sistema, con el móvil sin animaciones.");
        }

        [Test]
        public void TemaSistema_AlVolverALaAppSeReleeElDelMovil()
        {
            Abrir();
            sistema.EsOscuro = true;
            pantalla.LeerAccesibilidadSistema();
            Assert.AreEqual(Tema.Oscuro, tema.Actual, "El móvil cambia a oscuro y se vuelve a la app.");
        }
    }

    /// <summary>Ajustes en un panel del tamaño del Redmi (1080 × 2400 px a 2,75): opciones de 48 dp y, al 200 %, en columna.</summary>
    public class PruebasAjustesEnPanel
    {
        GameObject objeto;
        RenderTexture textura;
        PanelSettings panelAjustes;
        VisualElement raiz;
        PantallaAjustes vista;

        [SetUp]
        public void Crear()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            panelAjustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            panelAjustes.targetTexture = textura;
            panelAjustes.scaleMode = PanelScaleMode.ConstantPixelSize;
            panelAjustes.scale = 2.75f;
            objeto = new GameObject("Panel del móvil");
            objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>();
            documento.panelSettings = panelAjustes;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true);
            raiz = documento.rootVisualElement;
            var prefs = new PruebasAjustes.Preferencias();
            var tema = new ServicioTema(prefs, new PruebasAjustes.Sistema());
            tema.Iniciar();
            vista = new PantallaAjustes(tema, new ServicioAjustes(prefs), version: "1.0");
            raiz.Q("hueco-perfil").Add(vista);
            Disponer();
        }

        [TearDown]
        public void Limpiar()
        {
            vista?.Olvidar();
            EscalaFuente.Olvidar(vista);
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(panelAjustes);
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

        [Test]
        public void ConElTextoNormal_OpcionesEnFilaDe48()
        {
            foreach (var o in vista.Query<OpcionSegmento>().ToList())
                Assert.GreaterOrEqual(o.worldBound.height, 47.5f, o.name);
            var opciones = vista.Reducir.Opciones;
            Assert.AreEqual(opciones[0].worldBound.y, opciones[2].worldBound.y, 0.5f, "En fila.");
            Assert.GreaterOrEqual(vista.FilaAviso.worldBound.height, 47.5f);
            Assert.GreaterOrEqual(vista.BotonAtras.worldBound.height, 47.5f);
        }

        [Test]
        public void AlDoscientos_OpcionesEnColumnaSinCortes()
        {
            EscalaFuente.Forzada = () => 2f;
            vista.PonerEscala(2f);
            EscalaFuente.Aplicar(vista, 2f);
            Disponer();
            Disponer();
            float ancho = vista.Voz == null ? vista.Reducir.worldBound.width : vista.Voz.worldBound.width;
            foreach (var o in vista.Query<OpcionSegmento>().ToList())
            {
                Assert.GreaterOrEqual(o.worldBound.width, ancho - 8f, $"{o.name}: una debajo de otra, a todo lo ancho.");
                var medida = o.MeasureTextSize(o.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                Assert.LessOrEqual(medida.x, o.contentRect.width + 0.5f, $"{o.name} («{o.text}») se corta.");
            }
        }
    }
}
