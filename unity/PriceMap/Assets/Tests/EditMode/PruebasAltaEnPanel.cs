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
    /// Alta en un panel de móvil: formulario, navegación, resultados y accesibilidad.
    /// </summary>
    public class PruebasAltaEnPanel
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
        ServicioAltas altas;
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
            objeto = new GameObject("Negocio en panel"); objeto.SetActive(false);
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
        void Montar(string tipo = "negocio", Func<int, Task> esperar = null)
        {
            if (tipo != null)
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
                auth.Poner(CuentasFalsas.Ana);
            }
            almacen.Poner("contactosLugares/bar-la-plaza", new Dictionary<string, object> { ["email"] = "ana@example.com" });
            servicio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            altas = new ServicioAltas(cuentas, new LugaresFirestore(almacen), lugares, esperar);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(mapa, tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, geocodificador: geocodificador, ubicacion: new ServicioUbicacion(gps, new PreferenciasFalsas()));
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
            v.Nombre.value = "Bar Pepe"; v.ElegirTipo("Bar"); pantalla.FijarPuntoAlta(Sanlucar); v.Correo.value = "pepe@example.com";
            Disponer(); return v;
        }
        [TestCase("cliente", false)] [TestCase("negocio", true)] [TestCase(null, false)]
        public void Entrada_SoloNegocioDisponible(string tipo, bool visible)
        {
            Montar(tipo); pantalla.TocarAvatar(); Disponer();
            var fila = pantalla.Perfil.FilaDe(ClavesTexto.AltaTitulo);
            Assert.AreEqual(visible, fila.style.display != DisplayStyle.None);
            pantalla.AbrirAlta(); Assert.AreEqual(visible, pantalla.AltaAbierta);
        }
        [Test] public void Errores_TodosJuntos_SinBorrar()
        {
            Montar(); pantalla.AbrirAlta(); var v = pantalla.AltaVista;
            v.Nombre.value = "Ba"; v.Correo.value = "pepe@"; v.PulsarCrear();
            Assert.AreEqual(4, v.Errores.Count(e => e.Value.style.display != DisplayStyle.None));
            Assert.AreEqual("Elige la ubicación del local", v.Errores[ErrorAlta.FueraDeZona].text);
            Assert.AreEqual("Ba", v.Nombre.value); Assert.AreEqual("pepe@", v.Correo.value);
            Assert.IsFalse(altas.YaDioDeAlta);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Escribe un correo válido");
        }
        [Test] public void FueraDeZona_JuntoALaUbicacion()
        {
            Montar(); var v = Rellenar(); pantalla.FijarPuntoAlta(new Coordenada(40.4, -3.7)); v.PulsarCrear();
            Assert.AreEqual("La ubicación tiene que estar en Sanlúcar", v.Errores[ErrorAlta.FueraDeZona].text);
            Assert.IsTrue(pantalla.AltaAbierta);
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
            Assert.AreSame(v, pantalla.AltaVista); Assert.AreEqual("Bar Pepe", v.Nombre.value);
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
        [Test] public void Creada_AbreFichaConRevision_YOcultaEntrada()
        {
            Montar(); var v = Rellenar(); v.PulsarCrear();
            Assert.IsFalse(pantalla.AltaAbierta); Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreEqual("Bar Pepe", pantalla.Ficha.Lugar.Nombre);
            Assert.AreEqual("Tu solicitud está en revisión", pantalla.Ficha.EstadoNegocio.Texto.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.Ficha.EstadoNegocio.style.display.value);
            Assert.IsFalse(pantalla.AltaDisponible);
            pantalla.CerrarFicha(); pantalla.TocarAvatar();
            Assert.AreEqual(DisplayStyle.None, pantalla.Perfil.FilaDe(ClavesTexto.AltaTitulo).style.display.value);
        }
        [TestCase(ErroresServidor.SinPermiso, "Ya diste de alta un local")]
        [TestCase(ErroresServidor.Desconocido, "No se pudo dar de alta el local")]
        public void Fallo_ConservaCamposYPermiteReintentar(string error, string mensaje)
        {
            Montar(); almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(error));
            var v = Rellenar(); v.PulsarCrear();
            Assert.AreSame(v, pantalla.AltaVista); Assert.AreEqual(mensaje, v.ErrorEnvio.text);
            Assert.AreEqual("Reintentar", v.Principal.text); Assert.AreEqual("Bar Pepe", v.Nombre.value);
            almacen.ResponderLote = null; v.PulsarCrear(); Assert.IsTrue(pantalla.FichaAbierta);
        }
        [Test] public async Task EnCola_AbreFicha_YRechazoTardioAvisa()
        {
            Montar(esperar: _ => Task.CompletedTask);
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            Rellenar().PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta); Assert.IsFalse(pantalla.AltaAbierta);
            Assert.AreEqual("Tu solicitud está en revisión", pantalla.Ficha.EstadoNegocio.Texto.text);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Delay(50);
            Assert.AreEqual("No se pudo dar de alta el local", pantalla.Toast.Texto.text);
            Assert.IsFalse(pantalla.FichaAbierta); Assert.IsTrue(pantalla.AltaDisponible);
        }
        [Test] public void AltaAjena_PendienteDeVerificar()
        {
            Montar(); var lugar = new Lugar(ReglaAlta.NuevoId(), "Bar de otro", "Bar", Plantilla.Hosteleria, Sanlucar);
            almacen.Poner("propiedad/" + lugar.Id, new Dictionary<string, object> { ["uid"] = "otro", ["estado"] = "pendiente" });
            pantalla.AbrirFicha(lugar);
            Assert.AreEqual("Pendiente de verificar", pantalla.Ficha.EstadoNegocio.Texto.text);
            Assert.AreEqual(DisplayStyle.Flex, pantalla.Ficha.EstadoNegocio.style.display.value);
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Pendiente de verificar");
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
            v.Nombre.value = "Bar Pepe"; pantalla.UsarPosicionAlta();
            Assert.IsTrue(pantalla.ExplicacionAbierta); Assert.IsNull(v.Posicion);
            pantalla.Atras(); Assert.IsFalse(pantalla.ExplicacionAbierta); Assert.AreSame(v, pantalla.AltaVista);
            Assert.AreSame(v, pantalla.Accesibilidad.Exclusivo); Assert.AreEqual("Bar Pepe", v.Nombre.value);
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
            Assert.AreEqual("Bar Pepe", pantalla.Ficha.Lugar.Nombre);
        }
        [Test] public void Reintentar_LimpiaMensajeYBoton_AntesDeValidarYTrasExito()
        {
            Montar(); var v = Rellenar();
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            v.PulsarCrear(); Assert.IsNotEmpty(v.ErrorEnvio.text); Assert.AreEqual("Reintentar", v.Principal.text);
            v.Nombre.value = "Ba"; v.PulsarCrear();
            Assert.IsEmpty(v.ErrorEnvio.text); Assert.AreEqual("Dar de alta", v.Principal.text);
            Assert.IsNotEmpty(v.Errores[ErrorAlta.NombreCorto].text);
            v.Nombre.value = "Bar Pepe"; v.PulsarCrear(); Assert.IsNotEmpty(v.ErrorEnvio.text);
            almacen.ResponderLote = null; v.PulsarCrear();
            Assert.IsTrue(pantalla.FichaAbierta); Assert.IsEmpty(v.ErrorEnvio.text); Assert.AreEqual("Dar de alta", v.Principal.text);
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
