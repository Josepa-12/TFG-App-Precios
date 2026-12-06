using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using PriceMap.EditorTools;
using UnityEditor;

namespace PriceMap.Tests.EditMode
{
    /// <summary>La raíz de composición entrega el mapa a la UI, o avisa sin romper si falta una pieza.</summary>
    public class PruebasArranque
    {
        class MapaFalso : IMapa
        {
            public readonly List<Coordenada> centrados = new List<Coordenada>();
            public readonly List<Tema> temas = new List<Tema>();
            public void Centrar(Coordenada destino) => centrados.Add(destino);
            public void Centrar(Coordenada destino, PuntoPantalla enPantalla) { }
            public void AplicarTema(Tema tema) => temas.Add(tema);
            public void Acercar() { }
            public void Alejar() { }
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

        class SistemaOscuro : ITemaSistema { public bool EsOscuro => true; }

        static ServicioTema NuevoTema() => new ServicioTema(new PreferenciasFalsas(), new SistemaOscuro());
        static ServicioFiltro Filtro() => new ServicioFiltro(new PreferenciasFalsas());

        class SinLugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Fallo("sin datos", new Lugar[0]);
        }

        static ServicioLugares Lugares() { var l = new ServicioLugares(new SinLugares()); l.Cargar(); return l; }
        static readonly System.DateTime Ahora = new System.DateTime(2026, 11, 17, 12, 0, 0, System.DateTimeKind.Utc);

        GameObject objeto;
        PantallaMapa pantalla;

        [SetUp]
        public void Preparar()
        {
            objeto = new GameObject("Pantalla de prueba");
            pantalla = objeto.AddComponent<PantallaMapa>();
        }

        [TearDown]
        public void Limpiar() => Object.DestroyImmediate(objeto);

        [Test]
        public void ConTodasLasPiezasLaPantallaRecibeElMapaYCentraEnLaPlazaDelCabildo()
        {
            var mapa = new MapaFalso();
            Assert.IsTrue(Arranque.Arranque.Componer(mapa, pantalla, NuevoTema(), Lugares(), Filtro(), Ahora));
            CollectionAssert.AreEqual(new[] { new Coordenada(36.7779, -6.3528) }, mapa.centrados);
        }

        class AccesibilidadFalsa : IAccesibilidadSistema
        {
            public bool AnimacionesQuitadas => true;
        }

        [Test]
        public void LaPantallaRecibeLosAjustesDeAccesibilidadDelSistema()
        {
            var sistema = new AccesibilidadFalsa();
            Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), Filtro(), Ahora,
                accesibilidadSistema: sistema));
            Assert.AreSame(sistema, pantalla.AccesibilidadSistema, "Componer se los pasa a la pantalla (quitar animaciones).");
        }

        [Test]
        public void Evaluacion_SeComponeSinCuentaConPreferenciaLocal()
        {
            var preferencias = new PreferenciasFalsas();
            Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), Filtro(), Ahora,
                preferenciasVisitas: preferencias));
            Assert.IsNotNull(pantalla.Evaluacion);
            Assert.IsFalse(pantalla.Evaluacion.Participa);
            pantalla.Evaluacion.Elegir(true);
            Assert.AreEqual("si", preferencias.Leer(ServicioEvaluacion.ClaveConsentimiento));
            Assert.IsTrue(System.Guid.TryParse(preferencias.Leer(ServicioEvaluacion.ClaveId), out _));
        }

        [Test]
        public void LaPantallaRecibeLosSonidos()
        {
            var sonidos = new SonidosFalsos();
            Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), Filtro(), Ahora, sonidos: sonidos));
            Assert.AreSame(sonidos, pantalla.Sonidos, "Componer se los pasa a la pantalla: sin esto la app real quedaría muda.");
        }

        [Test]
        public void ElMapaRecibeElTemaInicialYCadaCambio()
        {
            var mapa = new MapaFalso();
            var tema = NuevoTema();
            Arranque.Arranque.Componer(mapa, pantalla, tema, Lugares(), Filtro(), Ahora);
            tema.Alternar();
            CollectionAssert.AreEqual(new[] { Tema.Oscuro, Tema.Claro }, mapa.temas);
        }

        [Test]
        public void SinMapaAvisaYNoLanzaExcepcion()
        {
            LogAssert.Expect(LogType.Error, new Regex("^PriceMap: falta el mapa"));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = Arranque.Arranque.Componer(null, pantalla, NuevoTema(), Lugares(), Filtro(), Ahora));
            Assert.IsFalse(ok);
        }

        [Test]
        public void SinServicioDeTemaAvisaYNoLanzaExcepcion()
        {
            LogAssert.Expect(LogType.Error, new Regex("^PriceMap: falta el ServicioTema"));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = Arranque.Arranque.Componer(new MapaFalso(), pantalla, null, Lugares(), Filtro(), Ahora));
            Assert.IsFalse(ok);
        }

        [Test]
        public void SinPantallaAvisaYNoLanzaExcepcion()
        {
            LogAssert.Expect(LogType.Error, new Regex("^PriceMap: falta la PantallaMapa"));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = Arranque.Arranque.Componer(new MapaFalso(), null, NuevoTema(), Lugares(), Filtro(), Ahora));
            Assert.IsFalse(ok);
        }

        [Test]
        public void SinServicioDeFiltroAvisaYNoLanzaExcepcion()
        {
            LogAssert.Expect(LogType.Error, new Regex("^PriceMap: falta el ServicioFiltro"));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), null, Ahora));
            Assert.IsFalse(ok);
        }

        [Test]
        public void ComponerIniciaElFiltroGuardado()
        {
            var prefs = new PreferenciasFalsas();
            prefs.Guardar(ServicioFiltro.ClavePreferencia, "ocio");
            var filtro = new ServicioFiltro(prefs);
            Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), filtro, Ahora));
            Assert.AreEqual(FiltroPrecios.Ocio, filtro.Actual);
        }

        /// <summary>
        /// Componer entrega el filtro a una pantalla con interfaz de verdad (UIDocument con PantallaMapa.uxml):
        /// con "ocio" guardado, la píldora dice "Ocio" y la capa filtra por ocio.
        /// </summary>
        [Test]
        public void ComponerEntregaElFiltroGuardadoALaInterfaz()
        {
            var conInterfaz = new GameObject("Pantalla con interfaz");
            try
            {
                conInterfaz.SetActive(false);
                var documento = conInterfaz.AddComponent<UIDocument>();
                documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
                var conUi = conInterfaz.AddComponent<PantallaMapa>();
                conInterfaz.SetActive(true); // UIDocument (ExecuteAlways) crea su árbol también en el editor
                Assert.IsNotNull(documento.rootVisualElement?.Q("raiz"), "El UIDocument no ha creado el árbol de la interfaz.");

                var prefs = new PreferenciasFalsas();
                prefs.Guardar(ServicioFiltro.ClavePreferencia, "ocio");
                var filtro = new ServicioFiltro(prefs);
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), conUi, NuevoTema(), Lugares(), filtro, Ahora));

                Assert.IsNotNull(conUi.Pildora);
                Assert.AreEqual(FiltroPrecios.Ocio, conUi.Capa.Filtro);
                Assert.AreEqual(Textos.T(ClavesTexto.PreciosOpcionOcio), conUi.Pildora.Texto.text);
                Assert.AreEqual("Ocio", PrepararInterfaz.TextosEs[ClavesTexto.PreciosOpcionOcio]);
            }
            finally { Object.DestroyImmediate(conInterfaz); }
        }

        /// <summary>Resolutor falso: apunta cada enlace y lo deja pendiente.</summary>
        class ResolutorFalso : IResolutorEnlaces
        {
            public readonly List<string> Urls = new List<string>();
            public System.Threading.Tasks.Task<Resultado<string>> Resolver(string url, System.Threading.CancellationToken ct)
            {
                Urls.Add(url);
                return new System.Threading.Tasks.TaskCompletionSource<Resultado<string>>().Task;
            }
        }

        /// <summary>
        /// Historia 2.5, parte 2: Componer pasa el resolutor de enlaces cortos hasta la pantalla con interfaz de verdad
        /// (como Arranque.Start): un enlace corto pegado en el buscador le llega.
        /// </summary>
        [Test]
        public void ComponerEntregaElResolutorDeEnlacesAlBuscador()
        {
            var conInterfaz = new GameObject("Pantalla con interfaz");
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            try
            {
                conInterfaz.SetActive(false);
                var documento = conInterfaz.AddComponent<UIDocument>();
                documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
                var conUi = conInterfaz.AddComponent<PantallaMapa>();
                conInterfaz.SetActive(true);
                Assert.IsNotNull(documento.rootVisualElement?.Q("raiz"), "El UIDocument no ha creado el árbol de la interfaz.");

                var resolutor = new ResolutorFalso();
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), conUi, NuevoTema(), Lugares(), Filtro(), Ahora,
                    resolutorEnlaces: resolutor));
                conUi.Buscador.Medir(800f);
                conUi.Buscador.Abrir();
                conUi.Buscador.Escribir("https://maps.app.goo.gl/abc");

                CollectionAssert.AreEqual(new[] { "https://maps.app.goo.gl/abc" }, resolutor.Urls);
                Assert.AreEqual(PrepararInterfaz.TextosEs[ClavesTexto.BuscadorComprobandoEnlace], conUi.Buscador.SinResultados.text);
            }
            finally
            {
                Textos.Forzados = null;
                Object.DestroyImmediate(conInterfaz);
            }
        }

        // Historia 4.3: Componer da al servicio de visitas las notificaciones y los textos de Localization
        sealed class AvisosFalsos : INotificaciones
        {
            public EstadoNotificaciones Estado => EstadoNotificaciones.Concedido;
            public event System.Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public readonly List<(string titulo, string texto)> Programadas = new List<(string, string)>();
            public void Programar(string id, string titulo, string texto, System.DateTime cuando, string datos) =>
                Programadas.Add((titulo, texto));
        }
        sealed class GpsQuieto : IUbicacion
        {
            public EstadoUbicacion Estado => EstadoUbicacion.Activa;
            public Coordenada? Posicion => new Coordenada(0, 0);
            public float? Rumbo => null;
            public bool PuedePedirPermiso => true;
            public event System.Action Cambiado { add { } remove { } }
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
        sealed class RutasQuietas : IRutas
        {
            public System.Threading.Tasks.Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo,
                System.Threading.CancellationToken ct) =>
                System.Threading.Tasks.Task.FromResult(Resultado<Ruta>.Exito(new Ruta(new[] { origen, destino }, 600, 120, null)));
        }

        [Test]
        public void ComponerPasaNotificacionesYTextosALasVisitas()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            ServicioNavegacion navegacion = null;
            ServicioCuentas cuentas = null;
            try
            {
                var prefs = new PreferenciasFalsas();
                var almacen = new Adaptadores.Firebase.AlmacenEnMemoria();
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
                var auth = new Adaptadores.Firebase.CuentasFalsas();
                cuentas = new ServicioCuentas(auth, null, prefs, System.Threading.Tasks.Task.Delay, almacen);
                auth.Poner(Adaptadores.Firebase.CuentasFalsas.Ana);
                navegacion = new ServicioNavegacion(new ServicioUbicacion(new GpsQuieto(), prefs),
                    new ServicioRutas(new RutasQuietas(), null, System.Threading.Tasks.Task.Delay), System.Threading.Tasks.Task.Delay);
                var avisos = new AvisosFalsos();
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), Lugares(), Filtro(), Ahora,
                    navegacion: navegacion, cuentas: cuentas, notificaciones: avisos, preferenciasVisitas: prefs));
                Assert.IsNotNull(cuentas.Visitas);
                Assert.IsNotNull(cuentas.Aportes);

                var destino = new Coordenada(0.005, 0);
                navegacion.Empezar(new Ruta(new[] { new Coordenada(0, 0), destino }, 600, 180, null), destino, "Clínica Areas",
                    ModoViaje.APie, new Lugar("clinica-areas", "Clínica Areas", "Clínica", default, destino));

                Assert.AreEqual(1, avisos.Programadas.Count);
                Assert.AreEqual("¿Qué tal en Clínica Areas?", avisos.Programadas[0].titulo);
                Assert.AreEqual("Cuéntanos cuánto pagaste y gana monedas.", avisos.Programadas[0].texto);
            }
            finally
            {
                cuentas?.Aportes?.Dispose();
                cuentas?.Visitas?.Dispose();
                navegacion?.Terminar();
                Textos.Forzados = null;
            }
        }

        /// <summary>Historia 4.10, parte 2: Componer crea los aportes en tiempo real con el almacén, el catálogo y los textos.</summary>
        [Test]
        public void ComponerPasaLosAportesEnTiempoRealALaPantalla()
        {
            var conInterfaz = new GameObject("Pantalla con interfaz");
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            ServicioLugares lugares = null;
            try
            {
                conInterfaz.SetActive(false);
                var documento = conInterfaz.AddComponent<UIDocument>();
                documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
                var conUi = conInterfaz.AddComponent<PantallaMapa>();
                conInterfaz.SetActive(true);
                var prefs = new PreferenciasFalsas();
                var almacen = new Adaptadores.Firebase.AlmacenEnMemoria();
                var cuentas = new ServicioCuentas(new Adaptadores.Firebase.CuentasFalsas(), null, prefs, System.Threading.Tasks.Task.Delay, almacen);
                lugares = new ServicioLugares(new UnBar()); lugares.Cargar();
                var ahora = System.DateTime.UtcNow;
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), conUi, NuevoTema(), lugares, Filtro(), ahora, cuentas: cuentas));
                Assert.IsNotNull(cuentas.Negocio, "Arranque compone el servicio de propiedad incluso sin sesión.");
                Assert.IsNotNull(cuentas.Sitios, "Arranque compone los sitios comunitarios (6a) incluso sin sesión.");
                Assert.IsNotNull(conUi.AportesLugares, "Sin sesión también: la lectura es pública.");

                conUi.AbrirFicha(lugares.Buscar("bar"));
                for (int i = 0; i < 3; i++)
                    almacen.Poner("lugares/bar/aportes/a" + i, new Dictionary<string, object>
                    {
                        ["lugarId"] = "bar", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo",
                        ["minCent"] = 1000, ["maxCent"] = 2000, ["creado"] = ahora.AddDays(-1),
                    });
                Assert.AreEqual("Gasto por persona", conUi.Ficha.Filas[0].Nombre.text);
            }
            finally
            {
                Textos.Forzados = null;
                lugares?.UsarAportes(null);
                Object.DestroyImmediate(conInterfaz);
            }
        }

        /// <summary>Historia 8.4: Arranque crea las ofertas, las enlaza en las cuentas y las pasa a los aportes (la ficha las ve).</summary>
        [Test]
        public void ComponerEnlazaLasOfertasYLasPasaALosAportes()
        {
            var conInterfaz = new GameObject("Pantalla con ofertas");
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            ServicioLugares lugares = null;
            try
            {
                conInterfaz.SetActive(false);
                var documento = conInterfaz.AddComponent<UIDocument>();
                documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
                var conUi = conInterfaz.AddComponent<PantallaMapa>();
                conInterfaz.SetActive(true);
                var almacen = new Adaptadores.Firebase.AlmacenEnMemoria();
                var cuentas = new ServicioCuentas(new Adaptadores.Firebase.CuentasFalsas(), null, new PreferenciasFalsas(), System.Threading.Tasks.Task.Delay, almacen);
                lugares = new ServicioLugares(new UnBar()); lugares.Cargar();
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), conUi, NuevoTema(), lugares, Filtro(), System.DateTime.UtcNow, cuentas: cuentas));
                Assert.IsNotNull(cuentas.Ofertas, "Arranque compone las ofertas (8.4) y las enlaza en las cuentas.");
                conUi.AbrirFicha(lugares.Buscar("bar"));
                almacen.Poner("lugares/bar/ofertas/abcdefghij0123456789", new Dictionary<string, object>
                {
                    ["texto"] = "2x1 en cañas", ["fin"] = System.DateTime.UtcNow.AddDays(2), ["creado"] = System.DateTime.UtcNow.AddHours(-1),
                });
                Assert.IsNotNull(conUi.Ficha.Ofertas, "Los aportes escuchan las ofertas del lugar de la ficha.");
            }
            finally
            {
                Textos.Forzados = null;
                lugares?.UsarAportes(null);
                Object.DestroyImmediate(conInterfaz);
            }
        }

        class UnBar : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] {
                new Lugar("bar", "Bar Cachón", "Bar", Plantilla.Hosteleria, new Coordenada(0.005, 0)) });
        }

        class UnaBarberia : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] {
                new Lugar("chemabarber", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, new Coordenada(0.005, 0)) });
        }

        /// <summary>Historia 4.7: Arranque pasa el catálogo de sugeridos; sin él un sitio sin precio daría las gracias.</summary>
        [Test]
        public void ComponerPasaElCatalogoDeSugeridosALosAportes()
        {
            ServicioNavegacion navegacion = null;
            ServicioCuentas cuentas = null;
            try
            {
                var prefs = new PreferenciasFalsas();
                var almacen = new Adaptadores.Firebase.AlmacenEnMemoria();
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
                var auth = new Adaptadores.Firebase.CuentasFalsas();
                cuentas = new ServicioCuentas(auth, null, prefs, System.Threading.Tasks.Task.Delay, almacen);
                auth.Poner(Adaptadores.Firebase.CuentasFalsas.Ana);
                navegacion = new ServicioNavegacion(new ServicioUbicacion(new GpsQuieto(), prefs),
                    new ServicioRutas(new RutasQuietas(), null, System.Threading.Tasks.Task.Delay), System.Threading.Tasks.Task.Delay);
                var lugares = new ServicioLugares(new UnaBarberia()); lugares.Cargar();
                Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), lugares, Filtro(), Ahora,
                    navegacion: navegacion, cuentas: cuentas, notificaciones: new AvisosFalsos(), preferenciasVisitas: prefs));

                var visita = new Visita("chemabarber", System.DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
                almacen.Poner("usuarios/falsa/visitas/" + visita.Id, new Dictionary<string, object>
                    { ["lugarId"] = visita.LugarId, ["creado"] = visita.Creado.Value, ["estado"] = "pendiente", ["aporteHecho"] = false });
                Assert.IsTrue(cuentas.Visitas.AbrirPregunta(visita.Id));
                cuentas.Aportes.HasIdo(true);
                Assert.AreEqual(PasoPregunta.Pionero, cuentas.Aportes.Flujo.Paso);
                Assert.IsNotEmpty(cuentas.Aportes.Flujo.Sugeridos);

                // 4.11: Componer crea el progreso y pasa a los aportes los públicos y el lugar con ellos
                Assert.IsNotNull(cuentas.Progreso);
                Assert.IsNotNull(cuentas.Actividad, "Sin ServicioActividad no hay fila «Ver mi actividad».");
                var sugerido = cuentas.Aportes.Flujo.Sugeridos[0].Id;
                almacen.Poner("lugares/chemabarber/aportes/Abc12345678901234567", new Dictionary<string, object>
                {
                    ["lugarId"] = "chemabarber", ["conceptoId"] = sugerido, ["forma"] = "fijo",
                    ["importeCent"] = 1200L, ["creado"] = System.DateTime.UtcNow.AddMinutes(-5),
                });
                // Sin interfaz la pantalla no lo guarda: el ServicioAportesLugares de Componer es el que usa el lugar
                var conAportes = (System.Delegate)typeof(ServicioLugares).GetField("conAportes",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(lugares);
                var aportesLugares = (ServicioAportesLugares)conAportes.Target;
                aportesLugares.Actualizar(null, null, 0, "chemabarber");
                Assert.AreEqual(1, aportesLugares.De("chemabarber").Count);
                cuentas.Aportes.ElegirSugerido(sugerido);
                // La pantalla cierra el «Gracias» (y olvida la recompensa) al momento: se mira al crearse el aporte
                Recompensa ganada = null;
                var servicioAportes = cuentas.Aportes;
                servicioAportes.AporteCreado += _ => ganada = servicioAportes.Recompensa;
                var envio = servicioAportes.EnviarOtro(1400);
                Assert.IsTrue(envio.IsCompleted);
                Assert.IsNotNull(ganada);
                Assert.IsFalse(ganada.Pionero, "Ya había un aporte público de ese concepto.");
            }
            finally
            {
                cuentas?.Progreso?.Dispose();
                cuentas?.Aportes?.Dispose();
                cuentas?.Visitas?.Dispose();
                navegacion?.Terminar();
            }
        }

        [Test]
        public void SinServicioDeLugaresAvisaYNoLanzaExcepcion()
        {
            LogAssert.Expect(LogType.Error, new Regex("^PriceMap: falta el ServicioLugares"));
            bool ok = true;
            Assert.DoesNotThrow(() => ok = Arranque.Arranque.Componer(new MapaFalso(), pantalla, NuevoTema(), null, Filtro(), Ahora));
            Assert.IsFalse(ok);
        }
    }
}
