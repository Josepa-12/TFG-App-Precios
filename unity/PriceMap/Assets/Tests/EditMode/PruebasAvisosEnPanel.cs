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
    /// Historia 7.1, parte de la pantalla, en un panel del tamaño del móvil: la bandera de la ficha, la hoja «¿Qué está mal?»,
    /// sus reglas, el envío con cada resultado, Atrás y TalkBack.
    /// </summary>
    public class PruebasAvisosEnPanel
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

        sealed class Lugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), conceptos: new[]
                {
                    Concepto("cafe", "Café"), Concepto("tostada", "Tostada"), Concepto("cerveza", "Cerveza"),
                }),
                new Lugar("sin-precios", "Sin precios", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0)),
            });
            static Concepto Concepto(string id, string nombre) =>
                new Concepto(id, "", nombre, "unidad", PruebasFlujoPregunta.Fuente(ValorPrecio.Fijo(1400)));
        }

        // Guarda lo que le llega y contesta lo que se le diga (por defecto, enviado)
        sealed class AvisosFalsos : IAvisos
        {
            public readonly List<(string uid, Aviso aviso)> Recibidos = new List<(string, Aviso)>();
            public Func<Task<Resultado<bool>>> Responder = () => Task.FromResult(Resultado<bool>.Exito(true));
            public Task<Resultado<bool>> Crear(string uid, Aviso aviso) { Recibidos.Add((uid, aviso)); return Responder(); }
        }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;
        AvisosFalsos avisos;
        ServicioAvisos servicio;
        ServicioLugares lugares;
        SynchronizationContext anterior;

        [SetUp]
        public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Avisos en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); avisos = new AvisosFalsos();
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            servicio?.Dispose(); servicio = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Arranca la pantalla: con sesión del tipo dicho (null: sin sesión)
        void Montar(string tipo = "cliente", Func<int, Task> esperar = null)
        {
            if (tipo != null)
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
                auth.Poner(CuentasFalsas.Ana);
            }
            servicio = new ServicioAvisos(cuentas, avisos, () => new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc), esperar, () => 7);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas);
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

        HojaAvisar AbrirHoja(string lugar = "bar-la-plaza")
        {
            pantalla.AbrirFicha(lugares.Buscar(lugar)); Disponer();
            Tocar(pantalla.Ficha.BotonAvisar); Disponer();
            Assert.IsNotNull(pantalla.AvisarVista, "La bandera abre la hoja.");
            return pantalla.AvisarVista;
        }

        static string Texto(string clave) => PrepararInterfaz.TextosEs[clave];
        static bool Marcado(Button b) => b.ClassListContains(HojaAvisar.ClaseElegido);

        // ── La bandera ──

        [Test]
        public void Bandera_ClienteLaVe_ConSuEtiqueta()
        {
            Montar();
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            var bandera = pantalla.Ficha.BotonAvisar;
            Assert.AreEqual(DisplayStyle.Flex, bandera.style.display.value);
            Assert.AreEqual(Icono.Bandera, bandera.Icono);
            Assert.GreaterOrEqual(bandera.worldBound.width, 48f * 0.99f, "Zona táctil de 48 dp.");
            Assert.AreEqual("Avisar de un precio incorrecto", bandera.tooltip);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Avisar de un precio incorrecto");
            // A la izquierda de la X (y del corazón, que aquí no sale: no hay favoritos)
            Assert.Less(bandera.worldBound.xMax, pantalla.Ficha.BotonCerrar.worldBound.xMin);
        }

        [Test]
        public void Bandera_CuentaDeNegocio_NoSale()
        {
            Montar("negocio");
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.BotonAvisar.style.display.value);
            CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Avisar de un precio incorrecto");
        }

        [Test]
        public void Bandera_PuntoLibre_NoSale()
        {
            Montar();
            pantalla.AbrirPunto(new Coordenada(36.78, -6.35)); Disponer();
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.BotonAvisar.style.display.value);
            CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Avisar de un precio incorrecto");
        }

        [Test]
        public void Bandera_SinCuenta_Sale()
        {
            Montar(null);
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.AreEqual(DisplayStyle.Flex, pantalla.Ficha.BotonAvisar.style.display.value);
        }

        [Test]
        public async Task SinCuenta_PideCuenta_YAlEntrarSigueConLaHoja()
        {
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
            Montar(null);
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Tocar(pantalla.Ficha.BotonAvisar);
            Assert.IsTrue(pantalla.CuentaAbierta, "Sin cuenta, la hoja de la cuenta.");
            Assert.IsNull(pantalla.AvisarVista);
            await cuentas.EntrarConGoogle(); Disponer();
            Assert.IsFalse(pantalla.CuentaAbierta);
            Assert.IsNotNull(pantalla.AvisarVista, "Y vuelta a la acción.");
            Assert.AreEqual("bar-la-plaza", pantalla.AvisarVista.Lugar.Id);
        }

        [Test]
        public void SinCuenta_SiSeCierraSinEntrar_NoSeAbreLaHoja()
        {
            Montar(null);
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Tocar(pantalla.Ficha.BotonAvisar);
            cuentas.AhoraNo(); Disponer();
            Assert.IsNull(pantalla.AvisarVista);
            Assert.IsTrue(pantalla.FichaAbierta);
        }

        // ── La hoja ──

        [Test]
        public void Hoja_ChipsYRadios_ConLoQueEnseñaLaFicha()
        {
            Montar(); var h = AbrirHoja();
            Assert.AreEqual("¿Qué está mal?", h.Titulo.text);
            Assert.AreEqual("Tu aviso es anónimo", h.Subtitulo.text);
            CollectionAssert.AreEqual(new[] { "*", "cafe", "tostada", "cerveza" }, h.Chips.Select(c => c.id));
            CollectionAssert.AreEqual(new[] { "Todo el negocio", "Café", "Tostada", "Cerveza" }, h.Chips.Select(c => c.boton.text));
            CollectionAssert.AreEqual(new[] { "El precio ha cambiado", "Ya no se ofrece este servicio", "El negocio ha cerrado" },
                h.Motivos.Select(m => m.texto));
            Assert.AreEqual("cafe", h.Concepto, "El primer concepto, elegido.");
            Assert.IsTrue(Marcado(h.Chips[1].boton)); Assert.IsFalse(Marcado(h.Chips[0].boton));
            Assert.IsNull(h.Motivo); Assert.IsFalse(h.Motivos.Any(m => Marcado(m.boton)));
            Assert.IsFalse(h.Enviar.enabledSelf, "Enviar espera a un motivo.");
            Assert.AreEqual("Enviar aviso", h.Enviar.text);
        }

        [Test]
        public void Hoja_ElegirConceptoYMotivo_ConToques_ActivaEnviar()
        {
            Montar(); var h = AbrirHoja();
            Tocar(h.Chips[3].boton); Assert.AreEqual("cerveza", h.Concepto);
            Assert.IsTrue(Marcado(h.Chips[3].boton)); Assert.IsFalse(Marcado(h.Chips[1].boton));
            Tocar(h.Motivos[1].boton); Assert.AreEqual(TipoAviso.NoSeOfrece, h.Motivo);
            Assert.IsTrue(Marcado(h.Motivos[1].boton)); Assert.IsFalse(Marcado(h.Motivos[0].boton));
            Assert.IsTrue(h.Enviar.enabledSelf);
        }

        [Test]
        public void Hoja_Cerrado_PasaATodoElNegocio_YDesactivaLosConceptos()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirConcepto("tostada");
            h.ElegirMotivo(TipoAviso.Cerrado);
            Assert.AreEqual("*", h.Concepto);
            Assert.IsTrue(Marcado(h.Chips[0].boton));
            Assert.IsTrue(h.Chips[0].boton.enabledSelf, "Todo el negocio sigue activo.");
            for (int i = 1; i < h.Chips.Count; i++) Assert.IsFalse(h.Chips[i].boton.enabledSelf, "Concepto " + i + " desactivado.");
            h.ElegirConcepto("cafe");
            Assert.AreEqual("*", h.Concepto, "Un concepto desactivado no se elige.");
            Assert.IsTrue(h.Enviar.enabledSelf);
        }

        [Test]
        public void Hoja_AlQuitarCerrado_VuelvenLosConceptos()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.Cerrado);
            h.ElegirMotivo(TipoAviso.PrecioCambiado);
            Assert.AreEqual("cafe", h.Concepto, "Un motivo de precio pide un concepto.");
            Assert.IsTrue(h.Chips.All(c => c.boton.enabledSelf));
        }

        [Test]
        public void Hoja_TodoElNegocio_QuitaUnMotivoDePrecio()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.PrecioCambiado);
            h.ElegirConcepto("*");
            Assert.AreEqual("*", h.Concepto); Assert.IsNull(h.Motivo);
            Assert.IsFalse(h.Enviar.enabledSelf);
            h.ElegirMotivo(TipoAviso.Cerrado); Assert.AreEqual(TipoAviso.Cerrado, h.Motivo);
            h.ElegirConcepto("*"); Assert.AreEqual(TipoAviso.Cerrado, h.Motivo, "Con cerrado se queda.");
        }

        [Test]
        public void Hoja_LugarSinConceptos_SoloTodoElNegocio_YSoloCerrado()
        {
            Montar(); var h = AbrirHoja("sin-precios");
            CollectionAssert.AreEqual(new[] { "*" }, h.Chips.Select(c => c.id));
            Assert.AreEqual("*", h.Concepto);
            Assert.IsFalse(h.Motivos[0].boton.enabledSelf); Assert.IsFalse(h.Motivos[1].boton.enabledSelf);
            Assert.IsTrue(h.Motivos[2].boton.enabledSelf);
            h.ElegirMotivo(TipoAviso.PrecioCambiado); Assert.IsNull(h.Motivo);
            h.ElegirMotivo(TipoAviso.Cerrado); Assert.IsTrue(h.Enviar.enabledSelf);
        }

        [Test]
        public void Hoja_Atras_CierraLaHoja_YLaFichaSigue()
        {
            Montar(); AbrirHoja();
            Assert.IsTrue(pantalla.ModalUbicacionAbierta);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsNull(pantalla.AvisarVista);
            Assert.IsTrue(pantalla.FichaAbierta);
            Assert.IsFalse(pantalla.ModalUbicacionAbierta);
            Assert.AreSame(pantalla.Ficha.BotonAvisar, pantalla.Accesibilidad.UltimoFoco, "El foco vuelve a la bandera.");
            Assert.IsEmpty(avisos.Recibidos);
        }

        [Test]
        public void Hoja_LaX_YElVelo_Cierran()
        {
            Montar(); var h = AbrirHoja();
            Tocar(h.Cerrar); Assert.IsNull(pantalla.AvisarVista);
            h = AbrirHoja();
            Tocar(h, new Vector2(h.worldBound.center.x, h.worldBound.yMin + 4f)); // el velo, arriba del todo
            Assert.IsNull(pantalla.AvisarVista);
            Assert.IsEmpty(avisos.Recibidos);
        }

        [Test]
        public void Hoja_AlPerderLaSesionDeCliente_SeCierra()
        {
            Montar(); AbrirHoja();
            cuentas.CerrarSesion(); Disponer();
            Assert.IsNull(pantalla.AvisarVista, "Sin sesión no se puede avisar: la hoja se cierra.");
            Assert.IsTrue(pantalla.FichaAbierta);
        }

        [Test]
        public void Hoja_CerrarLaFicha_CierraLaHoja()
        {
            Montar(); AbrirHoja();
            pantalla.CerrarFicha();
            Assert.IsNull(pantalla.AvisarVista);
            Assert.IsFalse(pantalla.ModalUbicacionAbierta);
        }

        [Test]
        public void Hoja_VaEnSuHueco_DebajoDelToast()
        {
            Montar(); var h = AbrirHoja();
            var hueco = raiz.Q("hueco-avisar");
            Assert.IsNotNull(hueco); Assert.AreSame(hueco, h.parent);
            var padre = hueco.parent;
            Assert.Less(padre.IndexOf(hueco), padre.IndexOf(raiz.Q("zona-segura-toast")), "El toast sale delante.");
        }

        // ── Enviar ──

        [Test]
        public void Enviar_SinMotivo_NoHaceNada()
        {
            Montar(); var h = AbrirHoja();
            Tocar(h.Enviar);
            Assert.IsEmpty(avisos.Recibidos); Assert.IsNotNull(pantalla.AvisarVista);
        }

        [Test]
        public void Enviar_PrecioCambiado_LlamaConLosDatos_Gracias_YCierra()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirConcepto("tostada"); h.ElegirMotivo(TipoAviso.PrecioCambiado);
            Tocar(h.Enviar);
            Assert.AreEqual(1, avisos.Recibidos.Count);
            var (uid, aviso) = avisos.Recibidos[0];
            Assert.AreEqual("falsa", uid);
            Assert.AreEqual("bar-la-plaza", aviso.LugarId); Assert.AreEqual("tostada", aviso.ConceptoId);
            Assert.AreEqual(TipoAviso.PrecioCambiado, aviso.Tipo); Assert.AreEqual(1.5, aviso.Peso, "7 aportes: Fiable.");
            Assert.IsNull(pantalla.AvisarVista, "La hoja se cierra.");
            Assert.IsTrue(pantalla.FichaAbierta);
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual("Gracias, lo revisaremos con otros avisos", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Enviar_Cerrado_VaSobreTodoElNegocio()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.Cerrado);
            Tocar(h.Enviar);
            var aviso = avisos.Recibidos.Single().aviso;
            Assert.AreEqual("*", aviso.ConceptoId); Assert.AreEqual(TipoAviso.Cerrado, aviso.Tipo);
            Assert.AreEqual("Gracias, lo revisaremos con otros avisos", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Enviar_SinConexion_QuedaEnLaCola_YDaLasGracias()
        {
            avisos.Responder = () => new TaskCompletionSource<Resultado<bool>>().Task; // no contesta
            Montar(esperar: _ => Task.CompletedTask); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.NoSeOfrece);
            Tocar(h.Enviar);
            Assert.IsNull(pantalla.AvisarVista);
            Assert.AreEqual("Gracias, lo revisaremos con otros avisos", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Enviar_YaAvisadoHoy_Mensaje_YCierra()
        {
            avisos.Responder = () => Task.FromResult(Resultado<bool>.Exito(false));
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.PrecioCambiado);
            Tocar(h.Enviar);
            Assert.IsNull(pantalla.AvisarVista);
            Assert.AreEqual("Ya avisaste hoy de este precio", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Enviar_Fallo_ErrorGenerico_YLaHojaSigueParaRepetir()
        {
            avisos.Responder = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.PrecioCambiado);
            Tocar(h.Enviar);
            Assert.AreSame(h, pantalla.AvisarVista);
            Assert.AreEqual("No se pudo enviar el aviso. Inténtalo de nuevo", pantalla.Toast.Texto.text);
            Assert.IsFalse(h.Enviando); Assert.IsTrue(h.Enviar.enabledSelf, "Se puede repetir.");
            avisos.Responder = () => Task.FromResult(Resultado<bool>.Exito(true));
            Tocar(h.Enviar);
            Assert.IsNull(pantalla.AvisarVista);
            Assert.AreEqual("Gracias, lo revisaremos con otros avisos", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Enviar_MientrasEspera_TodoDesactivado_YNoSeEnviaDosVeces()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            avisos.Responder = () => respuesta.Task;
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.PrecioCambiado);
            Tocar(h.Enviar);
            Assert.IsTrue(h.Enviando); Assert.IsFalse(h.Enviar.enabledSelf);
            Assert.IsTrue(h.Chips.All(c => !c.boton.enabledSelf)); Assert.IsTrue(h.Motivos.All(m => !m.boton.enabledSelf));
            h.Pulsar(); h.ElegirConcepto("cafe");
            Assert.AreEqual(1, avisos.Recibidos.Count);
            respuesta.SetResult(Resultado<bool>.Exito(true)); Disponer();
            Assert.IsNull(pantalla.AvisarVista);
        }

        // ── TalkBack ──

        [Test]
        public void TalkBack_HojaModal_FocoAlTitulo_YRecorridoEnOrden()
        {
            Montar(); var h = AbrirHoja();
            Assert.AreSame(h.Titulo, pantalla.Accesibilidad.UltimoFoco);
            CollectionAssert.AreEqual(new[]
            {
                "¿Qué está mal?", "Tu aviso es anónimo", "Cerrar aviso", "Sobre qué",
                "Todo el negocio", "Café", "Tostada", "Cerveza", "Motivo",
                "El precio ha cambiado", "Ya no se ofrece este servicio", "El negocio ha cerrado", "Enviar aviso",
            }, pantalla.Accesibilidad.Recorrido(), "Solo lo de la hoja, no lo de la ficha.");
        }

        [Test]
        public void TalkBack_LoElegidoLlevaElEstadoSeleccionado()
        {
            Montar(); var h = AbrirHoja();
            h.ElegirConcepto("cerveza"); h.ElegirMotivo(TipoAviso.NoSeOfrece);
            var estado = pantalla.Accesibilidad.RecorridoConEstado().Where(e => e.seleccionada).Select(e => e.etiqueta).ToList();
            CollectionAssert.AreEqual(new[] { "Cerveza", "Ya no se ofrece este servicio" }, estado);
        }

        [Test]
        public void TalkBack_AlCerrar_VuelveElRecorridoDeLaFicha()
        {
            Montar(); AbrirHoja();
            pantalla.Atras();
            var recorrido = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(recorrido, "Avisar de un precio incorrecto");
            CollectionAssert.DoesNotContain(recorrido, "¿Qué está mal?");
        }

        [Test]
        public void TalkBack_ElToastDelResultadoSeAnuncia()
        {
            // El toast del resultado usa el mismo camino que los demás (MostrarToast, que lo anuncia); aquí, que sale con su texto
            Montar(); var h = AbrirHoja();
            h.ElegirMotivo(TipoAviso.Cerrado);
            Tocar(h.Enviar);
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual(Texto(ClavesTexto.AvisarGracias), pantalla.Toast.Texto.text);
        }
    }
}
