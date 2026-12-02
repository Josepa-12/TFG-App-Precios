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
    /// Historia 7.3 en un panel del tamaño del móvil: el botón «Avísame si cambia» de la ficha (estados, tope, cuenta, TalkBack,
    /// 200 % a 360 dp), los toasts, el bloque «Avisos activos» de «Tu actividad», el punto del perfil y abrir la ficha al tocar la
    /// notificación.
    /// </summary>
    public class PruebasVigilanciaEnPanel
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

        sealed class Notificaciones : INotificaciones
        {
            public EstadoNotificaciones Permiso = EstadoNotificaciones.Concedido;
            public readonly List<(string id, string titulo, string texto, string datos)> Mostradas = new List<(string, string, string, string)>();
            public EstadoNotificaciones Estado => Permiso;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public void Mostrar(string id, string titulo, string texto, string datos) => Mostradas.Add((id, titulo, texto, datos));
        }

        sealed class Lugares : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), conceptos: new[]
                {
                    new Concepto("cafe", "", "Café", "unidad", PruebasFlujoPregunta.Fuente(ValorPrecio.Fijo(1400))),
                }),
                new Lugar("sin-precios", "Sin precios", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0)),
            });
        }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;
        ServicioLugares lugares;
        ServicioAportesLugares aportes;
        ServicioVigilancia vigilancia;
        ServicioActividad actividad;
        Notificaciones notificaciones;
        SynchronizationContext anterior;
        int siguiente;

        [SetUp]
        public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Vigilancia en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); notificaciones = new Notificaciones();
            cuentas = new ServicioCuentas(auth, null, new PreferenciasFalsas(), Task.Delay, almacen);
            lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            vigilancia?.Dispose(); vigilancia = null; actividad?.Dispose(); actividad = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Arranca la pantalla: con sesión del tipo dicho (null: sin sesión)
        void Montar(string tipo = "cliente", Action previo = null)
        {
            if (tipo != null) almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            else almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
            previo?.Invoke();
            _ = new ServicioFavoritos(almacen, cuentas);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares);
            vigilancia = new ServicioVigilancia(cuentas, new VigiladosFirestore(almacen), lugares, aportes, notificaciones);
            actividad = new ServicioActividad(cuentas, new AportesFirestore(almacen), lugares.Buscar);
            if (tipo != null) auth.Poner(CuentasFalsas.Ana);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, notificaciones: notificaciones,
                aportesLugares: aportes);
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Tocar(VisualElement e)
        {
            Disponer(); var punto = e.worldBound.center;
            foreach (var tipo in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
                using (EventBase ev = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema)) raiz.panel.visualTree.SendEvent(ev);
                Disponer();
            }
        }

        FichaLugar Abrir(string id = "bar-la-plaza")
        {
            pantalla.AbrirFicha(lugares.Buscar(id)); Disponer();
            return pantalla.Ficha;
        }

        void Fijo(string lugar, string concepto, int cent) =>
            almacen.Poner("lugares/" + lugar + "/aportes/a" + (siguiente++), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["creado"] = DateTime.UtcNow,
            });

        static string Texto(string clave) => PrepararInterfaz.TextosEs[clave];

        // ── El botón ──

        [Test]
        public void Boton_ClienteLoVe_BajoLasAcciones_ConAltoDeZonaTactil()
        {
            Montar();
            var ficha = Abrir();
            var b = ficha.Avisame;
            Assert.AreEqual(DisplayStyle.Flex, ficha.FilaAvisame.style.display.value);
            Assert.AreEqual("Avísame si cambia", b.Texto.text);
            Assert.GreaterOrEqual(b.worldBound.height, 44f * 0.99f, "44 dp de alto.");
            Assert.GreaterOrEqual(b.worldBound.yMin, ficha.Direccion.worldBound.yMax - 0.5f);
            Assert.LessOrEqual(b.worldBound.yMax, ficha.Contenido.worldBound.yMin + 0.5f, "Antes de los precios.");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Avísame si cambia");
            Assert.False(b.Activo);
        }

        [Test]
        public void Boton_LugarSinPrecio_DiceCuandoTengaPrecio()
        {
            Montar();
            var ficha = Abrir("sin-precios");
            Assert.AreEqual("Avísame cuando tenga precio", ficha.Avisame.Texto.text);
        }

        [Test]
        public void Boton_Negocio_PuntoLibreYLugarSinServicio_NoSale()
        {
            Montar("negocio");
            var ficha = Abrir();
            Assert.AreEqual(DisplayStyle.None, ficha.FilaAvisame.style.display.value);
            CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Avísame si cambia");
        }

        [Test]
        public void Boton_PuntoLibre_NoSale()
        {
            Montar();
            pantalla.AbrirPunto(new Coordenada(36.78, -6.35)); Disponer();
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.FilaAvisame.style.display.value);
        }

        [Test]
        public void Toque_Activa_YOtroToqueDesactivaConToast()
        {
            Montar();
            var ficha = Abrir();
            Tocar(ficha.Avisame); Disponer();
            Assert.True(vigilancia.Esta("bar-la-plaza"));
            Assert.True(ficha.Avisame.Activo);
            Assert.AreEqual("Te avisaremos", ficha.Avisame.Texto.text);
            Assert.True(ficha.Avisame.ClassListContains(BotonAvisame.ClaseActivo));
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Te avisaremos");
            Tocar(ficha.Avisame); Disponer();
            Assert.False(vigilancia.Esta("bar-la-plaza"));
            Assert.AreEqual("Avísame si cambia", ficha.Avisame.Texto.text);
            Assert.True(pantalla.Toast.Visible);
            Assert.AreEqual("Aviso desactivado", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Tope_ElVeintiunoNoSeActiva_YDiceElLimite()
        {
            Montar(previo: () =>
            {
                for (int i = 0; i < 20; i++)
                    almacen.Poner("usuarios/falsa/vigilados/otro-" + i, new Dictionary<string, object>
                        { ["lugarId"] = "otro-" + i, ["huella"] = "", ["nombre"] = "O" + i, ["creado"] = DateTime.UtcNow.AddMinutes(-i) });
            });
            var ficha = Abrir();
            Tocar(ficha.Avisame); Disponer();
            Assert.False(vigilancia.Esta("bar-la-plaza"));
            Assert.AreEqual("Ya vigilas 20 lugares", pantalla.Toast.Texto.text);
        }

        [Test]
        public async Task SinCuenta_PideCuenta_YAlEntrarActiva()
        {
            Montar(null);
            var ficha = Abrir();
            Assert.AreEqual(DisplayStyle.Flex, ficha.FilaAvisame.style.display.value, "Sin cuenta sí sale.");
            Tocar(ficha.Avisame);
            Assert.True(pantalla.CuentaAbierta);
            await cuentas.EntrarConGoogle(); Disponer();
            Assert.False(pantalla.CuentaAbierta);
            Assert.True(vigilancia.Esta("bar-la-plaza"), "Y vuelta a la acción.");
            Assert.True(pantalla.Ficha.Avisame.Activo);
        }

        [Test]
        public void TalkBack_ElBotonEsUnBotonConEstadoSeleccionado()
        {
            Montar();
            var ficha = Abrir();
            var control = pantalla.Accesibilidad.Recorrido();
            Assert.AreEqual(1, control.Count(t => t == "Avísame si cambia"));
            Tocar(ficha.Avisame); Disponer();
            Assert.AreEqual(1, pantalla.Accesibilidad.Recorrido().Count(t => t == "Te avisaremos"));
            Assert.AreEqual(0, pantalla.Accesibilidad.Recorrido().Count(t => t == "Avísame si cambia"));
        }

        // ── 200 % a 360 dp ──

        [Test]
        public void Al200YEn360dp_ElBotonNoSeSolapa_YLosPreciosConservanAlto()
        {
            Montar();
            EscalaFuente.Forzada = () => 2f;
            raiz.style.width = 360f; Disponer();
            var ficha = Abrir();
            ficha.MostrarAcciones(true);
            ficha.BotonAvisar.style.display = DisplayStyle.Flex; ficha.BotonFavorito.style.display = DisplayStyle.Flex;
            for (int i = 0; i < 6; i++) { EscalaFuente.Aplicar(raiz, 2f); Disponer(); }
            var b = ficha.Avisame;
            Assert.AreEqual(DisplayStyle.Flex, ficha.FilaAvisame.style.display.value);
            Assert.GreaterOrEqual(b.worldBound.height, 44f * 0.99f);
            Assert.GreaterOrEqual(b.worldBound.yMin, ficha.FilaAcciones.worldBound.yMax - 0.5f, "Bajo las acciones.");
            Assert.LessOrEqual(b.worldBound.yMax, ficha.Contenido.worldBound.yMin + 0.5f);
            Assert.GreaterOrEqual(b.worldBound.xMin, ficha.Hoja.worldBound.xMin - 0.5f);
            Assert.LessOrEqual(b.worldBound.xMax, ficha.Hoja.worldBound.xMax + 0.5f, "Cabe en el ancho.");
            Assert.LessOrEqual(b.Texto.worldBound.xMax, b.worldBound.xMax + 0.5f, "El texto no se sale del botón.");
            Assert.GreaterOrEqual(ficha.Contenido.worldBound.height, 100f, "El área de precios conserva alto.");
            Assert.LessOrEqual(ficha.Contenido.worldBound.yMax, ficha.Hoja.worldBound.yMax + 0.5f);
        }

        // ── Sin permiso: toast y punto ──

        [Test]
        public async Task SinPermiso_ToastAlVolver_YPuntoEnTuActividad_ConAvisoParaTalkBack()
        {
            Montar();
            var ficha = Abrir();
            Tocar(ficha.Avisame); Disponer();
            for (int i = 0; i < 3; i++) Fijo("bar-la-plaza", "cafe", 1000);
            notificaciones.Permiso = EstadoNotificaciones.Denegado;
            await vigilancia.Comprobar(); Disponer();
            Assert.IsEmpty(notificaciones.Mostradas);
            StringAssert.StartsWith("Cambió el precio en Bar La Plaza", pantalla.Toast.Texto.text);
            StringAssert.Contains("Activa las notificaciones", pantalla.Toast.Texto.text);
            Assert.AreEqual(1, vigilancia.CambiosSinAvisar);

            pantalla.TocarAvatar(); Disponer();
            var fila = pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila);
            Assert.AreEqual(DisplayStyle.Flex, fila.Punto.style.display.value, "El punto está en la fila de Tu actividad.");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Ver mi actividad. Hay cambios de precio sin avisar");

            pantalla.AbrirActividad(); Disponer();
            Assert.AreEqual(0, vigilancia.CambiosSinAvisar, "Abrir Tu actividad los da por vistos.");
            pantalla.Atras(); Disponer();
            Assert.AreEqual(DisplayStyle.None, pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila).Punto.style.display.value);
        }

        [Test]
        public void SinCambios_LaFilaNoLlevaPunto()
        {
            Montar();
            pantalla.TocarAvatar(); Disponer();
            Assert.AreEqual(DisplayStyle.None, pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila).Punto.style.display.value);
        }

        // ── Tu actividad: Avisos activos ──

        void AbrirActividad(PestanaActividad pestana)
        {
            pantalla.TocarAvatar(); Disponer();
            pantalla.AbrirActividad(); Disponer();
            pantalla.Actividad.Elegir(pestana); Disponer();
        }

        [Test]
        public void Actividad_SinAvisos_NoHayBloque()
        {
            Montar();
            AbrirActividad(PestanaActividad.Favoritos);
            Assert.IsNull(pantalla.Actividad.TituloAvisos);
            Assert.IsEmpty(pantalla.Actividad.FilasAvisos);
        }

        [Test]
        public void Actividad_ConAvisos_BloqueEnFavoritos_ConNombreTextoYDesactivar()
        {
            Montar();
            vigilancia.Activar(lugares.Buscar("bar-la-plaza"));
            vigilancia.Activar(lugares.Buscar("sin-precios"));
            AbrirActividad(PestanaActividad.Favoritos);
            var a = pantalla.Actividad;
            Assert.AreEqual("Avisos activos", a.TituloAvisos.text);
            Assert.AreEqual(2, a.FilasAvisos.Count);
            var textos = string.Join("|", a.Contenido.Query<Label>().ToList().Select(l => l.text));
            StringAssert.Contains("Bar La Plaza", textos); StringAssert.Contains("Si cambia el precio", textos);
            StringAssert.Contains("Sin precios", textos); StringAssert.Contains("Cuando tenga precio", textos);
            Assert.True(a.FilasAvisos.All(f => f.boton.text == "Desactivar"));
            Assert.True(a.FilasAvisos.All(f => f.boton.worldBound.height >= 47.5f), "Zona táctil.");
            // Sobre la lista de favoritos
            Assert.Less(a.TituloAvisos.worldBound.yMin, a.FilasAvisos[0].tarjeta.worldBound.yMin);
            // TalkBack
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Desactivar el aviso de Bar La Plaza");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Avisos activos");
        }

        [Test]
        public void Actividad_Desactivar_QuitaElAvisoYMuestraToast()
        {
            Montar();
            vigilancia.Activar(lugares.Buscar("bar-la-plaza"));
            AbrirActividad(PestanaActividad.Favoritos);
            var fila = pantalla.Actividad.FilasAvisos.Single();
            Tocar(fila.boton); Disponer();
            Assert.False(vigilancia.Esta("bar-la-plaza"));
            Assert.IsNull(pantalla.Actividad.TituloAvisos, "Sin avisos, el bloque se va.");
            Assert.AreEqual("Aviso desactivado", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Actividad_LasOtrasPestanasNoCambian()
        {
            Montar();
            vigilancia.Activar(lugares.Buscar("bar-la-plaza"));
            AbrirActividad(PestanaActividad.Aportes);
            Assert.IsNull(pantalla.Actividad.TituloAvisos);
            pantalla.Actividad.Elegir(PestanaActividad.Pendientes); Disponer();
            Assert.IsNull(pantalla.Actividad.TituloAvisos);
        }

        // ── Notificación tocada ──

        sealed class TocadaFalsa : INotificaciones
        {
            string datos;
            public TocadaFalsa(string datos) { this.datos = datos; }
            public EstadoNotificaciones Estado => EstadoNotificaciones.Concedido;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public string TomarAbierta() { var d = datos; datos = null; return d; }
        }

        [Test]
        public void NotificacionTocada_ConLaPantallaEscuchando_AbreLaFicha()
        {
            Montar();
            Assert.IsFalse(pantalla.FichaAbierta);
            // Se toma por el puerto de notificaciones que tiene el servicio: aquí, el falso con la tocada puesta
            var campo = typeof(ServicioVigilancia).GetField("notificaciones", BindingFlags.Instance | BindingFlags.NonPublic);
            campo.SetValue(vigilancia, new TocadaFalsa(ServicioVigilancia.Datos("falsa", "bar-la-plaza")));
            vigilancia.Revisar(); Disponer();
            Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreEqual("bar-la-plaza", pantalla.Ficha.Lugar.Id);
        }
    }
}
