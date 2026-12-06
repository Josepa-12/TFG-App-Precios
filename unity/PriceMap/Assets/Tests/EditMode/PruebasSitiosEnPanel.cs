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
    /// «Añadir un sitio» (historia 6b) en un panel de móvil: formulario, entradas, duplicados, ficha sin confirmar con sus
    /// votos, marcador y accesibilidad.
    /// </summary>
    public class PruebasSitiosEnPanel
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
            public Coordenada? PuntoTocado { get; set; } = Sanlucar;
            public Coordenada? Desproyectar(PuntoPantalla punto) => PuntoTocado;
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

        sealed class Lugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), conceptos: new[]
                {
                    Concepto("cafe", "Café"), Concepto("tostada", "Tostada"), Concepto("cerveza", "Cerveza"),
                }),
                new Lugar("sin-precios", "Sin precios", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0)),
                // A 18 m de «Sanlucar»: el sitio que el formulario pregunta si es el mismo
                new Lugar("bar-pepe", "Bar Pepe", "Bar", Plantilla.Hosteleria, new Coordenada(36.77846, -6.3517)),
            });
            static Concepto Concepto(string id, string nombre) =>
                new Concepto(id, "", nombre, "unidad", PruebasFlujoPregunta.Fuente(ValorPrecio.Fijo(1400)));
        }

        static readonly Coordenada Sanlucar = new Coordenada(36.7783, -6.3517);
        sealed class Geocodificador : IGeocodificador
        {
            public int Inversas;
            public Func<Coordenada, Task<Resultado<Direccion>>> ResponderInversa;
            public Direccion DireccionBuscada = new Direccion("Calle Ancha 10", "Sanlúcar", Sanlucar);
            public Task<Resultado<Direccion>> Inverso(Coordenada p, CancellationToken ct)
            {
                Inversas++;
                return ResponderInversa != null ? ResponderInversa(p) : Task.FromResult(Resultado<Direccion>.Exito(new Direccion("Calle Ancha 10", "Sanlúcar", p)));
            }
            public Task<Resultado<IReadOnlyList<Direccion>>> Buscar(string texto, Coordenada p, CancellationToken ct) => Task.FromResult(Resultado<IReadOnlyList<Direccion>>.Exito(new[] { DireccionBuscada }));
        }
        sealed class Gps : IUbicacion
        {
            public EstadoUbicacion Estado { get; set; } = EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; set; } = Sanlucar;
            public float? Rumbo => null;
            public event Action Cambiado;
            public bool RutaActiva => false;
            public bool RutaSoloPrimerPlano => false;
            public void PedirPermiso() { Estado = EstadoUbicacion.Activa; Cambiado?.Invoke(); }
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() { }
            public Resultado<bool> IniciarRuta(string texto) => Resultado<bool>.Exito(true);
            public void ActualizarNotificacion(string texto) { }
            public void TerminarRuta() { }
        }
        Gps gps;
        MapaFalso mapa;
        Geocodificador geocodificador;
        ServicioSitios altas;
        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;

        ServicioNegocio servicio;
        ServicioLugares lugares;
        SynchronizationContext anterior;

        [SetUp]
        public void Crear()
        {
            gps = new Gps(); mapa = new MapaFalso(); geocodificador = new Geocodificador();
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Sitios en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            altas?.Dispose(); altas = null;
            servicio?.Dispose(); servicio = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Arranca la pantalla: con sesión del tipo dicho (null: sin sesión)
        void Montar(string tipo = "cliente", Func<int, Task> esperar = null, int aportes = 2)
        {
            if (tipo != null)
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo, ["aportes"] = aportes });
                auth.Poner(CuentasFalsas.Ana);
            }
            almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "ana@example.com" });
            servicio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            altas = new ServicioSitios(cuentas, new SitiosFirestore(almacen), lugares, esperar: esperar);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(mapa, tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, geocodificador: geocodificador, ubicacion: new ServicioUbicacion(gps, new PreferenciasFalsas()),
                busqueda: new ServicioBusqueda(lugares, mapa, DateTime.UtcNow));
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Tocar(VisualElement e, Vector2? en = null)
        {
            Disponer(); var punto = en ?? e.worldBound.center;
            foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                using (EventBase ev = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(ev);
                Disponer();
            }
        }

        HojaAlta Rellenar()
        {
            pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Café Luna"; v.ElegirTipo("Cafetería"); pantalla.FijarPuntoAlta(Sanlucar);
            Disponer(); return v;
        }
        // ───────────── Entradas ─────────────
        static string Hoy => DateTime.UtcNow.ToString("yyyyMMdd");
        static Dictionary<string, object> DocSitio(string nombre, bool confirmado = false, long si = 0, long no = 0) => new Dictionary<string, object>
        {
            ["nombre"] = nombre, ["tipo"] = "Bar", ["plantilla"] = "hosteleria", ["lat"] = 36.7790, ["lon"] = -6.3510, ["direccion"] = "",
            ["confirmado"] = confirmado, ["si"] = si, ["no"] = no,
        };
        static readonly string IdAjeno = "alta-" + new string('b', 20);
        void PonerSitioAjeno(bool confirmado = false, long si = 0, long no = 0) =>
            almacen.Poner("lugares/" + IdAjeno, DocSitio("Bar de otro", confirmado, si, no));

        [TestCase("cliente", true)] [TestCase("negocio", true)] [TestCase(null, false)]
        public void Entrada_PerfilParaCualquierCuentaConSesion(string tipo, bool visible)
        {
            Montar(tipo);
            if (tipo != null)
            {
                pantalla.TocarAvatar(); Disponer();
                var fila = pantalla.Perfil.FilaDe(ClavesTexto.SitioTitulo);
                Assert.IsNotNull(fila); Assert.AreEqual(visible, fila.style.display != DisplayStyle.None);
                Assert.AreEqual("Añadir un sitio", PrepararInterfaz.TextosEs[ClavesTexto.SitioTitulo]);
            }
            pantalla.AbrirAlta(); Assert.AreEqual(visible, pantalla.AltaAbierta);
            if (!visible) Assert.IsTrue(pantalla.CuentaAbierta, "sin sesión pide cuenta");
        }

        [Test] public void Buscador_SinResultados_OfreceAnadirUnSitio_ConLoBuscadoDeNombre()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            Montar(); pantalla.Buscador.Abrir(); pantalla.ActualizarCapas(0f); pantalla.Buscador.Escribir("zzzzz"); Disponer();
            Assert.IsTrue(pantalla.Buscador.AnadirSitioVisible);
            Assert.AreEqual("¿No encuentras el sitio?", pantalla.Buscador.TextoSitio.text);
            Assert.AreEqual("Añadir un sitio", pantalla.Buscador.BotonSitio.text);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Añadir un sitio");
            pantalla.Buscador.PulsarAnadirSitio();
            Assert.IsTrue(pantalla.AltaAbierta); Assert.AreEqual("zzzzz", pantalla.AltaVista.Nombre.value);
        }

        [Test] public void Buscador_SinTexto_NoOfreceElCuadro()
        {
            Montar(); Assert.IsFalse(pantalla.Buscador.AnadirSitioVisible);
            pantalla.Buscador.Escribir("zzzzz"); pantalla.Buscador.BorrarTexto(); Assert.IsFalse(pantalla.Buscador.SitioVisible);
        }

        [Test] public void Tope_DelDia_DiceHoyYaAnadisteCinco_YNoAbreElFormulario()
        {
            almacen.Poner("usuarios/falsa/sitiosDia/" + Hoy, new Dictionary<string, object> { ["n"] = 5 });
            Montar(); pantalla.Buscador.Escribir("zzzzz"); Disponer();
            Assert.AreEqual("Hoy ya añadiste 5 sitios", pantalla.Buscador.TextoSitio.text);
            Assert.IsFalse(pantalla.Buscador.AnadirSitioVisible);
            pantalla.AbrirAlta(); Assert.IsFalse(pantalla.AltaAbierta);
            Assert.AreEqual("Hoy ya añadiste 5 sitios", pantalla.Toast.Texto.text);
        }

        [Test] public void Tope_AlEnviar_DiceElLimiteYPermiteReintentar()
        {
            Montar(); var v = Rellenar(); Assert.AreEqual("Hoy puedes añadir 5 sitios más", v.Restantes.text);
            almacen.Escribir("usuarios/falsa/sitiosDia/" + Hoy, new Dictionary<string, object> { ["n"] = 5 }).Wait();
            v.PulsarCrear();
            Assert.AreSame(v, pantalla.AltaVista); Assert.AreEqual("Hoy ya añadiste 5 sitios", v.ErrorEnvio.text);
            Assert.AreEqual("Reintentar", v.Principal.text);
        }

        [Test] public void PulsacionLarga_OfreceAnadirUnSitioAqui_ConEsePunto()
        {
            Montar(); var punto = new Coordenada(36.79, -6.36); mapa.PuntoTocado = punto;
            Assert.IsTrue(pantalla.PulsarLargoMapa(new PuntoPantalla(100, 100, 1))); Disponer();
            Assert.IsTrue(pantalla.Ficha.AnadirSitioVisible);
            Assert.AreEqual("Añadir un sitio aquí", pantalla.Ficha.AnadirSitio.Titulo.text);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Añadir un sitio aquí. Con este punto como ubicación");
            pantalla.Ficha.TocarAnadirSitio();
            Assert.IsTrue(pantalla.AltaAbierta); Assert.IsFalse(pantalla.FichaAbierta);
            Assert.AreEqual(punto, pantalla.AltaVista.Posicion);
        }

        [Test] public void PulsacionLarga_SinSesion_PideCuentaYVuelve()
        {
            Montar(null); Assert.IsTrue(pantalla.PulsarLargoMapa(new PuntoPantalla(100, 100, 1)));
            pantalla.Ficha.TocarAnadirSitio();
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsTrue(pantalla.CuentaAbierta);
        }

        [Test] public void FichaDeUnLugar_NoOfreceAnadirUnSitioAqui()
        {
            Montar(); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza"));
            Assert.IsFalse(pantalla.Ficha.AnadirSitioVisible);
        }

        // ───────────── Formulario ─────────────
        [Test] public void Formulario_SinCorreoNiDueno_ConNotaYSitiosDeHoy()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            Assert.AreEqual("Añadir un sitio", v.Titulo.text);
            Assert.AreEqual("El sitio no será tuyo. Si eres el dueño podrás reclamarlo.", v.Nota.text);
            Assert.AreEqual(DisplayStyle.Flex, v.Nota.style.display.value);
            Assert.AreEqual("Hoy puedes añadir 5 sitios más", v.Restantes.text);
            CollectionAssert.DoesNotContain(v.Query<TextField>().ToList().Select(c => c.label), "Correo del local");
        }

        [Test] public void Errores_TodosJuntos_SinBorrar()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Ba"; v.PulsarCrear();
            Assert.AreEqual(3, v.Errores.Count(e => e.Value.style.display != DisplayStyle.None));
            Assert.AreEqual("Elige la ubicación del sitio", v.Errores[ErrorAlta.FueraDeZona].text);
            Assert.AreEqual("Ba", v.Nombre.value); Assert.IsEmpty(altas.Todos);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Elige un tipo");
        }

        [Test] public void FueraDeZona_JuntoALaUbicacion()
        {
            Montar(); var v = Rellenar(); pantalla.FijarPuntoAlta(new Coordenada(40.4, -3.7)); v.PulsarCrear();
            Assert.AreEqual("La ubicación tiene que estar en Sanlúcar", v.Errores[ErrorAlta.FueraDeZona].text);
            Assert.IsTrue(pantalla.AltaAbierta);
        }

        [Test] public void Duplicado_PreguntaEsEste_ConLaDistancia_YNoDejaCrearHastaResponder()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Bar Pepe"; v.ElegirTipo("Bar"); pantalla.FijarPuntoAlta(Sanlucar); Disponer();
            Assert.AreEqual(1, v.PendientesParecidos);
            var textos = v.Parecidos.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(textos, "¿Es este?"); CollectionAssert.Contains(textos, "Bar Pepe · a 18 m");
            Assert.AreEqual(DisplayStyle.None, v.Nota.style.display.value, "con duplicado no sale la nota");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "No, es otro");
            v.PulsarCrear(); Assert.IsEmpty(altas.Todos); Assert.IsTrue(pantalla.AltaAbierta);
            var otro = v.Parecidos.Query<Button>().ToList().First(b => b.text == "No, es otro"); v.Accion(otro)();
            Assert.AreEqual(0, v.PendientesParecidos); Assert.AreEqual(DisplayStyle.Flex, v.Nota.style.display.value);
            v.PulsarCrear(); Assert.IsFalse(pantalla.AltaAbierta); Assert.AreEqual(1, altas.Todos.Count);
        }

        [Test] public void Duplicado_VerFicha_AbreLaExistente()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Bar Pepe"; v.ElegirTipo("Bar"); pantalla.FijarPuntoAlta(Sanlucar);
            var ver = v.Parecidos.Query<Button>().ToList().First(b => b.text == "Ver ficha"); v.Accion(ver)();
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsTrue(pantalla.FichaAbierta); Assert.AreEqual("bar-pepe", pantalla.Ficha.Lugar.Id);
        }

        [Test] public void Duplicado_NombreOLugarDistintos_NoPregunta()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Restaurante Manolo"; pantalla.FijarPuntoAlta(Sanlucar); Assert.AreEqual(0, v.PendientesParecidos);
            v.Nombre.value = "Bar Pepe"; Assert.AreEqual(1, v.PendientesParecidos);
            pantalla.FijarPuntoAlta(new Coordenada(36.79, -6.36)); Assert.AreEqual(0, v.PendientesParecidos);
        }

        // ───────────── Crear y ficha ─────────────
        [Test] public void Nueva_Crea_FichaConEtiquetaSinConfirmar_YToastDeEspera()
        {
            Montar(); var v = Rellenar(); v.PulsarCrear();
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreEqual("Café Luna", pantalla.Ficha.Lugar.Nombre);
            var etiqueta = pantalla.Ficha.EtiquetaSitio;
            Assert.IsInstanceOf<EtiquetaRevision>(etiqueta); Assert.AreEqual("Sin confirmar", etiqueta.Texto.text);
            Assert.AreEqual(DisplayStyle.Flex, etiqueta.style.display.value);
            Assert.AreEqual("Queda sin confirmar hasta que dos personas lo confirmen", pantalla.Toast.Texto.text);
            Assert.IsFalse(pantalla.Ficha.VotoVisible, "el creador no vota");
            Assert.AreEqual("Lo añadiste tú", pantalla.Ficha.VotoEstado.text);
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.EstadoNegocio.style.display.value, "sin «Pendiente de verificar»");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Sin confirmar");
            Assert.AreEqual(4, altas.RestantesHoy);
        }

        [Test] public void Fiable_Crea_FichaSinEtiqueta_YToastDeSitioAnadido()
        {
            Montar(aportes: 5); Rellenar().PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.EtiquetaSitio.style.display.value);
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.FilaVoto.style.display.value);
            Assert.AreEqual("Sitio añadido", pantalla.Toast.Texto.text);
        }

        [Test] public void Creada_ElMarcadorLlevaBordeDiscontinuoYPuntoAmbar()
        {
            Montar(); Rellenar().PulsarCrear();
            var m = pantalla.Capa.Marcadores.Single(x => x.Lugar.Id == pantalla.Ficha.Lugar.Id);
            Assert.IsTrue(m.SinConfirmar); Assert.IsNotNull(m.BordeDiscontinuo); Assert.IsNotNull(m.PuntoSinConfirmar);
            Assert.IsFalse(m.TienePrecio);
            StringAssert.Contains("sin confirmar", m.Anuncio);
        }

        [Test] public void Marcador_SinConfirmar_SeQuitaAlConfirmarse()
        {
            PonerSitioAjeno(); Montar();
            var m = pantalla.Capa.Marcadores.Single(x => x.Lugar.Id == IdAjeno); Assert.IsTrue(m.SinConfirmar);
            almacen.Escribir("lugares/" + IdAjeno, new Dictionary<string, object> { ["si"] = 2 }).Wait();
            Assert.IsFalse(m.SinConfirmar); Assert.IsNull(m.BordeDiscontinuo); StringAssert.DoesNotContain("sin confirmar", m.Anuncio);
        }

        [Test] public void Marcador_Unitario_DibujaAlPonerYQuitar()
        {
            var lugar = new Lugar(IdAjeno, "Bar de otro", "Bar", Plantilla.Hosteleria, Sanlucar);
            var m = new MarcadorLugar(lugar, ResumenLugar.SinPrecio, textos: c => PrepararInterfaz.TextosEs[c]);
            m.PonerSinConfirmar(true); Assert.IsTrue(m.ClassListContains("marcador--sin-confirmar"));
            m.PonerSinConfirmar(true); Assert.AreEqual(1, m.Cuerpo.Query(className: "marcador__discontinuo").ToList().Count);
            m.PonerSinConfirmar(false); Assert.IsNull(m.BordeDiscontinuo); Assert.IsFalse(m.ClassListContains("marcador--sin-confirmar"));
        }

        [Test] public void FichaAjena_EtiquetaYVotos_ExplicacionAlTocarla()
        {
            PonerSitioAjeno(); Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); Disponer();
            var f = pantalla.Ficha;
            Assert.IsTrue(f.SitioSinConfirmar); Assert.AreEqual("Sin confirmar", f.EtiquetaSitio.Texto.text); Assert.IsTrue(f.VotoVisible);
            Assert.AreEqual("Sí existe", f.BotonSi.text); Assert.AreEqual("No existe", f.BotonNo.text);
            var recorrido = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(recorrido, "Sin confirmar"); CollectionAssert.Contains(recorrido, "Sí existe"); CollectionAssert.Contains(recorrido, "No existe");
            Assert.AreEqual(DisplayStyle.None, f.ExplicacionSitio.style.display.value);
            f.TocarEtiquetaSitio(); Assert.AreEqual(DisplayStyle.Flex, f.ExplicacionSitio.style.display.value);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), f.ExplicacionSitio.text);
            f.TocarEtiquetaSitio(); Assert.AreEqual(DisplayStyle.None, f.ExplicacionSitio.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, f.NegocioVisible ? f.BotonNegocio.style.display.value : DisplayStyle.Flex);
        }

        [Test] public void FichaConfirmada_SinEtiqueta()
        {
            PonerSitioAjeno(confirmado: true); Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno));
            Assert.IsFalse(pantalla.Ficha.SitioSinConfirmar); Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.EtiquetaSitio.style.display.value);
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.FilaVoto.style.display.value);
        }

        [Test] public void Votar_SustituyeLosBotonesPorGracias_YElEstadoSeActualizaSolo()
        {
            PonerSitioAjeno(); Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); var f = pantalla.Ficha;
            f.TocarVoto(true);
            Assert.IsFalse(f.VotoVisible); Assert.AreEqual("Gracias, ya votaste", f.VotoEstado.text);
            Assert.IsTrue(almacen.Leer("usuarios/falsa/votos/" + IdAjeno).Result.Valor.Existe);
            almacen.Escribir("lugares/" + IdAjeno, new Dictionary<string, object> { ["si"] = 2 }).Wait();
            Assert.IsFalse(f.SitioSinConfirmar, "con dos «Sí» pasa a confirmado");
        }

        [Test] public void Votar_Rechazado_DevuelveLosBotones_YAvisa()
        {
            PonerSitioAjeno(); Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); var f = pantalla.Ficha;
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            f.TocarVoto(false);
            Assert.IsTrue(f.VotoVisible); Assert.AreEqual("No se pudo registrar tu voto", pantalla.Toast.Texto.text);
        }

        [Test] public void YaVotado_YPropio_NoMuestranBotones()
        {
            PonerSitioAjeno();
            almacen.Poner("usuarios/falsa/votos/" + IdAjeno, new Dictionary<string, object> { ["voto"] = "si" });
            Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); var f = pantalla.Ficha;
            Assert.IsFalse(f.VotoVisible); Assert.AreEqual("Gracias, ya votaste", f.VotoEstado.text);
            almacen.Poner("usuarios/falsa/sitios/" + IdAjeno, new Dictionary<string, object> { ["premiado"] = false });
            Assert.AreEqual("Lo añadiste tú", f.VotoEstado.text);
        }

        [Test] public void Oculto_NoSaleEnMapaNiBuscador()
        {
            PonerSitioAjeno(no: 3); Montar();
            Assert.IsNull(lugares.Buscar(IdAjeno)); Assert.IsFalse(pantalla.Capa.Marcadores.Any(x => x.Lugar.Id == IdAjeno));
        }

        [Test] public void Reclamar_SigueEnLaFichaDeUnSitio()
        {
            PonerSitioAjeno(); Montar(); pantalla.AbrirFicha(lugares.Buscar(IdAjeno));
            Assert.IsTrue(pantalla.Ficha.NegocioVisible); Assert.AreEqual("¿Es tu negocio? Reclámalo", pantalla.Ficha.BotonNegocio.text);
        }

        [Test] public void DoscientosPorCiento_FichaConVotos_NoSolapa()
        {
            PonerSitioAjeno(); Montar(); ajustes.scale = 3; EscalaFuente.Forzada = () => 2;
            pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); EscalaFuente.Aplicar(pantalla.Ficha, 2); Disponer();
            var f = pantalla.Ficha;
            Assert.IsFalse(f.BotonSi.worldBound.Overlaps(f.BotonNo.worldBound));
            Assert.IsFalse(f.EtiquetaSitio.worldBound.Overlaps(f.BotonSi.worldBound));
            Assert.GreaterOrEqual(f.BotonSi.worldBound.height, 47.5f);
        }

        // ───────────── Revisión del cambio 6 ─────────────
        [Test] public void Votar_SinSesion_PideCuenta_YNoVota()
        {
            Montar(null); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            // Sin sesión no hay sitios que votar (el servicio solo escucha con cuenta): se lanza el evento de la ficha tal cual
            var campo = typeof(FichaLugar).GetField("PedirVotar", BindingFlags.Instance | BindingFlags.NonPublic);
            var pedido = (Action<bool>)campo.GetValue(pantalla.Ficha);
            Assert.IsNotNull(pedido, "la pantalla escucha la petición de voto");
            almacen.Escrituras.Clear(); pedido(true);
            Assert.IsTrue(pantalla.CuentaAbierta); Assert.IsEmpty(almacen.Escrituras);
        }

        [TestCase(2, "Queda sin confirmar hasta que dos personas lo confirmen")]
        [TestCase(5, "Sitio añadido")]
        public void EnCola_Toast_DependeDeLaReputacion(int aportes, string esperado)
        {
            Montar(esperar: _ => Task.CompletedTask, aportes: aportes);
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Rellenar().PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta); Assert.AreEqual(esperado, pantalla.Toast.Texto.text);
        }

        [Test] public void AbrirAlta_ConPerfilYPanelAbiertos_LosCierraYAbreElFormulario()
        {
            Montar("negocio"); pantalla.TocarAvatar(); Disponer(); pantalla.AbrirPanelNegocio(); Disponer();
            Assert.IsTrue(pantalla.PerfilAbierto); Assert.IsTrue(pantalla.PanelNegocioAbierto);
            pantalla.AbrirAlta();
            Assert.IsTrue(pantalla.AltaAbierta); Assert.IsFalse(pantalla.PerfilAbierto); Assert.IsFalse(pantalla.PanelNegocioAbierto);
        }

        [Test] public void Buscador_CuadroPasaAlTopeAlCrearElQuinto_ConElBuscadorAbierto()
        {
            almacen.Poner("usuarios/falsa/sitiosDia/" + Hoy, new Dictionary<string, object> { ["n"] = 4 });
            Montar(); pantalla.Buscador.Escribir("zzzzz"); Disponer();
            Assert.IsTrue(pantalla.Buscador.AnadirSitioVisible);
            Rellenar().PulsarCrear();
            Assert.AreEqual(0, altas.RestantesHoy);
            Assert.AreEqual("Hoy ya añadiste 5 sitios", pantalla.Buscador.TextoSitio.text);
            Assert.IsFalse(pantalla.Buscador.AnadirSitioVisible);
        }

        [Test] public void Buscador_ConResultados_OfreceElCuadroAlPie()
        {
            Montar(); pantalla.Buscador.Abrir(); pantalla.ActualizarCapas(0f); pantalla.Buscador.Escribir("Bar"); Disponer();
            Assert.IsTrue(pantalla.Buscador.MostrandoResultados); Assert.IsFalse(pantalla.Buscador.SinResultadosVisible);
            Assert.Greater(pantalla.Buscador.Filas.Count, 0);
            Assert.IsTrue(pantalla.Buscador.AnadirSitioVisible);
            var cuadro = pantalla.Buscador.CuadroSitio; var panel = cuadro.parent;
            Assert.AreSame(panel, pantalla.Buscador.Resultados.parent);
            Assert.Greater(panel.IndexOf(cuadro), panel.IndexOf(pantalla.Buscador.Resultados), "el cuadro va después de los resultados en el panel");
            Assert.AreEqual(panel.childCount - 1, panel.IndexOf(cuadro), "y es lo último del panel");
            pantalla.Buscador.PulsarAnadirSitio();
            Assert.IsTrue(pantalla.AltaAbierta); Assert.AreEqual("Bar", pantalla.AltaVista.Nombre.value);
        }

        [Test] public void Oculto_NoSaleEnLosResultadosDelBuscador_YUnoVisibleSi()
        {
            PonerSitioAjeno(no: 3);
            almacen.Poner("lugares/alta-" + new string('c', 20), DocSitio("Bar visible"));
            Montar(); pantalla.Buscador.Abrir(); pantalla.ActualizarCapas(0f); pantalla.Buscador.Escribir("Bar"); Disponer();
            var textos = pantalla.Buscador.Resultados.Query<Label>().ToList().Select(l => l.text).ToList();
            Assert.IsTrue(textos.Any(t => t.Contains("Bar visible")), "el sitio normal sí sale");
            Assert.IsFalse(textos.Any(t => t.Contains("Bar de otro")), "el oculto no");
        }

        [Test] public void Reclamar_EnUnSitio_SinContacto_LlevaARevisionManual()
        {
            PonerSitioAjeno(); Montar("negocio");
            pantalla.AbrirFicha(lugares.Buscar(IdAjeno)); Disponer();
            pantalla.Ficha.TocarNegocio(); Disponer();
            var h = pantalla.ReclamarVista; Assert.IsNotNull(h);
            h.PulsarPrincipal();
            Assert.AreEqual(PasoReclamar.SinContacto, h.Paso);
        }

        [Test] public void Tipos_Son29_AgrupadosYTraducidos()
        {
            Montar(); var v = Rellenar(); Assert.AreEqual(29, v.Query<Button>(className: "alta-tipo").ToList().Count);
            foreach (var tipo in ClavesTexto.TiposAlta) Assert.AreEqual(tipo.Key, PrepararInterfaz.TextosEs[tipo.Value]);
        }
        [Test] public void Mapa_ConservaFormulario_ConfirmaYCancelarNoCambia()
        {
            Montar(); var v = Rellenar(); pantalla.ElegirLocalEnMapa();
            Assert.IsTrue(pantalla.EligiendoLocal); Assert.AreEqual(DisplayStyle.None, v.style.display.value);
            var tocado = new Coordenada(36.79, -6.36); mapa.PuntoTocado = tocado;
            pantalla.TocarMapa(new PuntoPantalla(100, 100, 1), 1);
            Assert.AreEqual(tocado, pantalla.PuntoChincheta);
            pantalla.VolverAlta(true);
            Assert.AreSame(v, pantalla.AltaVista); Assert.AreEqual("Café Luna", v.Nombre.value);
            Assert.AreEqual(tocado, v.Posicion); Assert.AreEqual("Calle Ancha 10", v.Direccion.value);
            pantalla.ElegirLocalEnMapa(); Assert.AreEqual(tocado, pantalla.PuntoChincheta);
            pantalla.ElegirPuntoLocal(new Coordenada(40, -3)); pantalla.Atras();
            Assert.AreEqual(tocado, v.Posicion); Assert.IsFalse(pantalla.EligiendoLocal);
            pantalla.Atras(); Assert.IsFalse(pantalla.AltaAbierta);
        }
        [UnityEngine.TestTools.UnityTest] public System.Collections.IEnumerator Busqueda_ListaPropia_FijaPuntoYDireccion()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            SynchronizationContext.SetSynchronizationContext(anterior);
            v.Busqueda.style.display = DisplayStyle.Flex;
            geocodificador.DireccionBuscada = new Direccion("Calle de la búsqueda 7", "Sanlúcar", Sanlucar);
            v.Busqueda.value = "calle ancha"; yield return new UnityEngine.WaitForSecondsRealtime(1); Disponer();
            var b = v.Resultados.Q<Button>(); Assert.IsNotNull(b); v.Accion(b)();
            Assert.AreEqual(Sanlucar, v.Posicion); Assert.AreEqual("Calle de la búsqueda 7", v.Direccion.value);
            Assert.AreEqual(0, geocodificador.Inversas);
        }
        [Test] public void Fallo_ConservaCamposYPermiteReintentar()
        {
            Montar(); almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            var v = Rellenar(); v.PulsarCrear();
            Assert.AreSame(v, pantalla.AltaVista); Assert.AreEqual("No se pudo añadir el sitio", v.ErrorEnvio.text);
            Assert.AreEqual("Reintentar", v.Principal.text); Assert.AreEqual("Café Luna", v.Nombre.value);
            almacen.ResponderLote = null; v.PulsarCrear(); Assert.IsTrue(pantalla.FichaAbierta);
        }

        [Test] public async Task EnCola_AbreFicha_YRechazoTardioAvisa()
        {
            Montar(esperar: _ => Task.CompletedTask);
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Rellenar().PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta); Assert.IsFalse(pantalla.AltaAbierta);
            Assert.AreEqual("Sin confirmar", pantalla.Ficha.EtiquetaSitio.Texto.text);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Delay(50);
            Assert.AreEqual("No se pudo añadir el sitio", pantalla.Toast.Texto.text);
            Assert.IsFalse(pantalla.FichaAbierta); Assert.IsTrue(pantalla.AltaDisponible);
        }

        [Test] public void SesionCambia_CierraSinGuardar()
        {
            Montar(); Rellenar(); pantalla.ElegirLocalEnMapa(); auth.Poner(null);
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsFalse(pantalla.EligiendoLocal);
        }
        [Test] public void DoscientosPorCiento_DesplazaYBotonesTactiles()
        {
            Montar(); ajustes.scale = 3; EscalaFuente.Forzada = () => 2;
            var v = Rellenar(); EscalaFuente.Aplicar(v, 2); Disponer(); v.Lista.ScrollTo(v.Principal); Disponer();
            Assert.GreaterOrEqual(v.Principal.worldBound.height, 47.5f);
            Assert.LessOrEqual(v.Principal.worldBound.yMax, v.worldBound.yMax + 1);
            Assert.AreSame(v, pantalla.Accesibilidad.Exclusivo);
        }
        [Test] public void MiPosicion_FijaPuntoYDireccion()
        {
            Montar(); pantalla.AbrirAlta(); pantalla.UsarPosicionAlta();
            Assert.AreEqual(Sanlucar, pantalla.AltaVista.Posicion);
            Assert.AreEqual("Calle Ancha 10", pantalla.AltaVista.Direccion.value);
        }
        [Test] public void SinPermiso_ExplicacionExistente_YAtrasVuelveAlFormulario()
        {
            gps.Estado = EstadoUbicacion.SinPermiso; Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Café Luna"; pantalla.UsarPosicionAlta();
            Assert.IsTrue(pantalla.ExplicacionAbierta); Assert.IsNull(v.Posicion);
            pantalla.Atras(); Assert.IsFalse(pantalla.ExplicacionAbierta); Assert.AreSame(v, pantalla.AltaVista);
            Assert.AreSame(v, pantalla.Accesibilidad.Exclusivo); Assert.AreEqual("Café Luna", v.Nombre.value);
        }
        [UnityEngine.TestTools.UnityTest] public System.Collections.IEnumerator Enviando_AtrasYVeloNoCierran_YCreadaAbreFicha()
        {
            SynchronizationContext.SetSynchronizationContext(anterior);
            Montar(); var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            var v = Rellenar(); v.PulsarCrear(); Assert.IsTrue(v.Ocupada);
            Assert.IsTrue(pantalla.Atras()); Assert.AreSame(v, pantalla.AltaVista);
            int toquesVelo = 0;
            v.RegisterCallback<ClickEvent>(e => { if (e.target == v) toquesVelo++; });
            Tocar(v, new Vector2(v.worldBound.center.x, v.worldBound.yMin + 2));
            Assert.AreEqual(1, toquesVelo); Assert.AreSame(v, pantalla.AltaVista);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            for (int i = 0; i < 30 && pantalla.AltaAbierta; i++) yield return null;
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreEqual("Café Luna", pantalla.Ficha.Lugar.Nombre);
        }
        [Test] public void Reintentar_LimpiaMensajeYBoton_AntesDeValidarYTrasExito()
        {
            Montar(); var v = Rellenar();
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            v.PulsarCrear(); Assert.IsNotEmpty(v.ErrorEnvio.text); Assert.AreEqual("Reintentar", v.Principal.text);
            // «Ab»: corto, y no parecido a «Bar Pepe» (con «Ba» saldría «¿Es este?» y no se validaría)
            v.Nombre.value = "Ab"; v.PulsarCrear();
            Assert.IsEmpty(v.ErrorEnvio.text); Assert.AreEqual("Añadir sitio", v.Principal.text);
            Assert.IsNotEmpty(v.Errores[ErrorAlta.NombreCorto].text);
            v.Nombre.value = "Café Luna"; v.PulsarCrear(); Assert.IsNotEmpty(v.ErrorEnvio.text);
            almacen.ResponderLote = null; v.PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta); Assert.IsEmpty(v.ErrorEnvio.text); Assert.AreEqual("Añadir sitio", v.Principal.text);
        }
        [TestCase("fallo")] [TestCase("vacia")] [TestCase("excepcion")]
        public void PuntoNuevo_LimpiaDireccionAutomatica_AunqueNoLlegueInversa(string respuesta)
        {
            Montar(); var v = Rellenar(); Assert.AreEqual("Calle Ancha 10", v.Direccion.value);
            geocodificador.ResponderInversa = _ => respuesta == "excepcion" ? throw new InvalidOperationException()
                : Task.FromResult(respuesta == "fallo" ? Resultado<Direccion>.Fallo("sin conexión") : Resultado<Direccion>.Exito(null));
            pantalla.FijarPuntoAlta(new Coordenada(36.79, -6.36));
            Assert.IsEmpty(v.Direccion.value);
        }
        [Test] public void PuntoNuevo_LimpiaAntesDeEsperar_YNoPisaEdicionDuranteLaInversa()
        {
            Montar(); var v = Rellenar(); var respuesta = new TaskCompletionSource<Resultado<Direccion>>();
            geocodificador.ResponderInversa = _ => respuesta.Task;
            pantalla.FijarPuntoAlta(new Coordenada(36.79, -6.36)); Assert.IsEmpty(v.Direccion.value);
            v.Direccion.value = "Dirección escrita";
            respuesta.SetResult(Resultado<Direccion>.Exito(new Direccion("Otra calle", "Sanlúcar", Sanlucar)));
            Assert.AreEqual("Dirección escrita", v.Direccion.value);
        }
        [Test] public void PuntoNuevo_RespetaDireccionEditadaAntesDeCambiarPunto()
        {
            Montar(); var v = Rellenar(); v.Direccion.value = "Dirección corregida";
            pantalla.FijarPuntoAlta(new Coordenada(36.79, -6.36));
            Assert.AreEqual("Dirección corregida", v.Direccion.value);
        }
        [TestCase(EstadoUbicacion.Buscando)]
        [TestCase(EstadoUbicacion.SinPermiso)]
        [TestCase(EstadoUbicacion.Denegado)]
        public void GpsTardio_EsperaAlCierreDelPermiso_YRestauraExclusivo(EstadoUbicacion estado)
        {
            gps.Estado = estado; gps.Posicion = null; Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            pantalla.UsarPosicionAlta(); ActualizarFotograma(); Assert.IsNull(v.Posicion);
            if (estado == EstadoUbicacion.Denegado) Assert.IsTrue(pantalla.AvisoAbierto);
            var nueva = new Coordenada(36.79, -6.36); gps.Posicion = nueva; gps.Estado = EstadoUbicacion.Activa;
            ActualizarFotograma();
            if (estado == EstadoUbicacion.SinPermiso)
            {
                Assert.IsTrue(pantalla.ExplicacionAbierta); Assert.IsNull(v.Posicion);
                pantalla.PermitirUbicacion(); Assert.IsFalse(pantalla.ExplicacionAbierta);
            }
            else if (estado == EstadoUbicacion.Denegado)
            {
                // El fotograma no aplica el GPS mientras el aviso está abierto; al final lo cierra al ver permiso.
                Assert.IsNull(v.Posicion); Assert.IsFalse(pantalla.AvisoAbierto);
            }
            Assert.AreSame(v, pantalla.Accesibilidad.Exclusivo);
            ActualizarFotograma(); Assert.AreEqual(nueva, v.Posicion);
        }
        [Test] public void CerrarAviso_DevuelveElRecorridoExclusivoAlAlta()
        {
            gps.Estado = EstadoUbicacion.Denegado; gps.Posicion = null; Montar(); pantalla.AbrirAlta();
            var v = pantalla.AltaVista; pantalla.UsarPosicionAlta(); Assert.IsTrue(pantalla.AvisoAbierto);
            pantalla.CerrarAviso();
            Assert.IsFalse(pantalla.AvisoAbierto); Assert.AreSame(v, pantalla.Accesibilidad.Exclusivo);
        }
        void ActualizarFotograma()
        {
            typeof(PantallaMapa).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pantalla, null);
            // LateUpdate usa ActualizarCapas; el mapa es falso, no ejecuta MapaVectorial.Update.
            pantalla.ActualizarCapas(1f);
        }
    }
}
