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
    /// Historia 8.5, en un panel del tamaño del móvil: la fila «Mi negocio» del perfil (solo negocio), el panel con los precios y su
    /// estado, los avisos y las ofertas, el local pendiente, el vacío, los chips, los accesos al editor y Atrás.
    /// </summary>
    public class PruebasPanelNegocioEnPanel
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
                new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), "Calle Ancha 10", conceptos: new[]
                {
                    Concepto("cafe", "Café"), Concepto("tostada", "Tostada"), Concepto("cerveza", "Cerveza"),
                }),
                new Lugar("bar-sol", "Bar Sol", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0), "Plaza del Cabildo 3"),
            });
            static Concepto Concepto(string id, string nombre) =>
                new Concepto(id, "", nombre, "unidad", PruebasFlujoPregunta.Fuente(ValorPrecio.Fijo(1400)));
        }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        ServicioCuentas cuentas;
        CuentasFalsas auth;
        AlmacenEnMemoria almacen;
        ServicioNegocio negocio;
        ServicioDeclaraciones declaraciones;
        ServicioOfertas ofertas;
        ServicioAportesLugares aportes;
        ServicioSitios sitios;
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
            objeto = new GameObject("Panel de negocio en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new PreferenciasFalsas(), Task.Delay, almacen);
            lugares = new ServicioLugares(new Lugares()); lugares.Cargar();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            sitios?.Dispose(); sitios = null;
            negocio?.Dispose(); negocio = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        const string Lugar1 = "bar-la-plaza", Lugar2 = "bar-sol";

        sealed class PuertoDeclaraciones : IDeclaraciones
        {
            public Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> Escucha; public int Altas;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> alCambiar) { Altas++; Escucha = alCambiar; return null; }
            public Task<Resultado<bool>> Guardar(string lugarId, ConceptoDeclarado c) => Task.FromResult(Resultado<bool>.Exito(true));
            public Task<Resultado<bool>> Borrar(string lugarId, string id) => Task.FromResult(Resultado<bool>.Exito(true));
        }

        sealed class PuertoOfertas : IOfertas
        {
            public Action<Resultado<IReadOnlyList<Oferta>>> Escucha; public int Altas;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Oferta>>> alCambiar) { Altas++; Escucha = alCambiar; return null; }
            public Task<Resultado<bool>> Publicar(string lugarId, Oferta oferta) => Task.FromResult(Resultado<bool>.Exito(true));
            public Task<Resultado<bool>> Borrar(string lugarId, string ofertaId) => Task.FromResult(Resultado<bool>.Exito(true));
        }

        void Montar(string tipo = "negocio", params (string id, string estado)[] locales) => MontarCon(null, null, tipo, locales);

        void MontarCon(IDeclaraciones puertoDeclaraciones, IOfertas puertoOfertas, string tipo = "negocio", params (string id, string estado)[] locales)
        {
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            foreach (var (id, estado) in locales)
            {
                almacen.Poner("usuarios/falsa/locales/" + id, new Dictionary<string, object> { ["creado"] = DateTime.UtcNow });
                almacen.Poner("propiedad/" + id, new Dictionary<string, object> { ["uid"] = "falsa", ["estado"] = estado });
            }
            auth.Poner(CuentasFalsas.Ana);
            negocio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            declaraciones = new ServicioDeclaraciones(puertoDeclaraciones ?? new DeclaracionesFirestore(almacen), cuentas);
            ofertas = new ServicioOfertas(puertoOfertas ?? new OfertasFirestore(almacen), new AvisosPublicosAlmacen(almacen), cuentas);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, declaraciones: declaraciones, ofertas: ofertas);
            new ServicioRevision(new AvisosPublicosAlmacen(almacen), aportes);
            sitios = new ServicioSitios(cuentas, new SitiosFirestore(almacen), lugares);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, aportesLugares: aportes);
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        static int Indice(VisualElement e) => e.parent.IndexOf(e);

        static bool SeVe(VisualElement e) => e != null && e.style.display.value != DisplayStyle.None;

        PantallaPanelNegocio AbrirPanel()
        {
            pantalla.TocarAvatar(); Disponer();
            var fila = pantalla.Perfil.FilaDe(ClavesTexto.PanelFila);
            Assert.IsTrue(SeVe(fila), "La fila «Mi negocio» se ve.");
            pantalla.AbrirPanelNegocio(); Disponer();
            Assert.IsTrue(pantalla.PanelNegocioAbierto);
            return pantalla.PanelNegocio;
        }

        static IEnumerable<string> Textos_(VisualElement e) => e.Query<Label>().ToList().Select(l => l.text);

        void PonerDeclarado(string id, string nombre, long cent) =>
            almacen.Poner("lugares/" + Lugar1 + "/declaraciones/" + id, new Dictionary<string, object>
            {
                ["nombre"] = nombre, ["actualizado"] = DateTime.UtcNow, ["forma"] = "fijo", ["importeCent"] = cent, ["consultar"] = false,
            });

        void PonerAviso(string id, string concepto, string tipo, long peso, double horas) =>
            almacen.Poner("lugares/" + Lugar1 + "/avisos/" + id, new Dictionary<string, object>
            {
                ["lugarId"] = Lugar1, ["conceptoId"] = concepto, ["tipo"] = tipo, ["peso"] = peso, ["creado"] = DateTime.UtcNow.AddHours(-horas),
            });

        void PonerOferta(string id, string texto, int finDias, long? cent = null)
        {
            var d = new Dictionary<string, object>
                { ["texto"] = texto, ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(finDias)), ["creado"] = DateTime.UtcNow.AddHours(-2) };
            if (cent.HasValue) d["precioCent"] = cent.Value;
            almacen.Poner("lugares/" + Lugar1 + "/ofertas/" + id, d);
        }

        const string Id1 = "abcdefghij0123456789", Id2 = "klmnopqrst0123456789";

        // ---- Fila del perfil

        [Test] public void Cliente_NoVeMiNegocio()
        {
            Montar("cliente");
            pantalla.TocarAvatar(); Disponer();
            Assert.IsFalse(SeVe(pantalla.Perfil.FilaDe(ClavesTexto.PanelFila)));
            pantalla.AbrirPanelNegocio();
            Assert.IsFalse(pantalla.PanelNegocioAbierto);
        }

        [Test] public void Negocio_VeLaFila_EnLaSeccionDeSuNegocio_AntesDeDarDeAlta()
        {
            Montar("negocio", (Lugar1, "verificada"));
            pantalla.TocarAvatar(); Disponer();
            var perfil = pantalla.Perfil;
            Assert.IsTrue(SeVe(perfil.FilaDe(ClavesTexto.PanelFila)));
            var orden = perfil.Query<FilaPerfil>().ToList();
            Assert.Less(orden.IndexOf(perfil.FilaDe(ClavesTexto.PanelFila)), orden.IndexOf(perfil.FilaDe(ClavesTexto.SitioTitulo)));
        }

        [Test] public void Abre_EncimaDelPerfil_ConElFocoEnSuTitulo_YAtrasVuelveAlPerfil()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            Assert.AreSame(pantalla.Perfil.parent, panel.parent);
            Assert.AreSame(panel.Titulo, pantalla.Accesibilidad.Enfocado);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.PanelNegocioAbierto); Assert.IsTrue(pantalla.PerfilAbierto);
            Assert.AreSame(pantalla.Perfil.FilaDe(ClavesTexto.PanelFila), pantalla.Accesibilidad.Enfocado);
            Assert.IsTrue(pantalla.Atras()); Assert.IsFalse(pantalla.PerfilAbierto);
        }

        [Test] public void CerrarElPerfil_CierraElPanel()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            var perfil = pantalla.Perfil;
            Assert.IsTrue(pantalla.PerfilAbierto);
            // Cierra el propio perfil: AbrirAlta ya no es una vía de cierre (entrada retirada en 6a).
            // PantallaMapa.Atras cerraría solo el panel, que es lo que comprueba la prueba anterior.
            Assert.IsTrue(perfil.Atras());
            Disponer();
            Assert.IsFalse(pantalla.PerfilAbierto);
            Assert.IsFalse(pantalla.PanelNegocioAbierto);
            Assert.IsNull(perfil.parent);
            Assert.IsNull(panel.parent);
        }

        // ---- Local verificado

        [Test] public void Verificado_CabeceraYPestanasConSusNumeros()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerAviso(Id1, "cafe", "precio_cambiado", 1, 5); PonerAviso(Id2, "tostada", "no_se_ofrece", 1, 30);
            PonerOferta(Id1, "2x1 en cañas", 5, 990);
            var panel = AbrirPanel(); Disponer();
            Assert.AreEqual("Bar La Plaza", panel.Nombre.text);
            Assert.AreEqual("Bar · Calle Ancha 10", panel.Detalle.text);
            Assert.AreEqual("Verificado", panel.Estado.text);
            var pestanas = panel.Pestanas.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.AreEqual(new[] { "Precios", "Avisos 2", "Ofertas 1" }, pestanas);
            Assert.IsFalse(SeVe(panel.Chips), "Con un solo local no hace falta elegir.");
            Assert.IsNotNull(panel.EditarPrecios);
        }

        [Test] public void Precios_EstadoDeCadaConcepto()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerDeclarado("cafe", "Café", 150);
            for (int i = 0; i < 4; i++)
                almacen.Poner("lugares/" + Lugar1 + "/aportes/" + Id1.Substring(0, 19) + i, new Dictionary<string, object>
                    { ["lugarId"] = Lugar1, ["conceptoId"] = "tostada", ["forma"] = "fijo", ["importeCent"] = 250L, ["creado"] = DateTime.UtcNow.AddDays(-i - 1) });
            PonerAviso(Id1, "cerveza", "precio_cambiado", 2, 4); PonerAviso(Id2, "cerveza", "no_se_ofrece", 1, 6);
            var panel = AbrirPanel();
            var estados = panel.FilasPrecios.ToDictionary(f => f.datos.ConceptoId, f => f.estado);
            Assert.AreEqual("Declarado por ti", estados["cafe"]);
            Assert.AreEqual("Según 4 clientes", estados["tostada"]);
            Assert.AreEqual("En revisión (3 puntos)", estados["cerveza"]);
            var anuncio = panel.FilasPrecios.Single(f => f.datos.ConceptoId == "cerveza").anuncio;
            StringAssert.Contains("Cerveza", anuncio); StringAssert.Contains("En revisión (3 puntos)", anuncio);
            StringAssert.Contains(FormatoPrecio.Euros(1400), anuncio);
        }

        [Test] public void Precios_SinPrecio_EnElLocalSinConceptos()
        {
            Montar("negocio", (Lugar2, "verificada"));
            var panel = AbrirPanel();
            Assert.IsNotNull(panel.Vacio);
            Assert.AreEqual("Aún no hay precios en tu local. Declara los tuyos.", panel.Vacio.text);
            Assert.IsNotNull(panel.EditarPrecios, "Aun sin precios se pueden declarar.");
        }

        [Test] public void Avisos_AgrupadosSinAutor()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerAviso(Id1, "cafe", "precio_cambiado", 1, 48); PonerAviso(Id2, "cafe", "no_se_ofrece", 1, 24 * 5);
            var panel = AbrirPanel();
            panel.Elegir(PestanaPanel.Avisos); Disponer();
            Assert.AreEqual(1, panel.TitulosAvisos.Count);
            Assert.AreEqual("Café", panel.TitulosAvisos[0].texto);
            var lineas = panel.FilasAvisos.Select(f => f.anuncio).ToList();
            CollectionAssert.AreEqual(new[] { "Café, El precio ha cambiado · hace 2 días", "Café, Ya no se ofrece · hace 5 días" }, lineas);
            Assert.IsNull(panel.EditarPrecios);
        }

        [Test] public void Avisos_SinNinguno_DiceSuTexto()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Avisos);
            Assert.AreEqual("Ningún aviso en los últimos 6 meses.", panel.Vacio.text);
        }

        [Test] public void Ofertas_VigentesYCaducadas_ConBorrar()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerOferta(Id1, "2x1 en cañas", 5, 990); PonerOferta(Id2, "Tapa gratis", -3);
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Ofertas); Disponer();
            Assert.AreEqual(2, panel.FilasOfertas.Count);
            var primera = panel.FilasOfertas[0]; var segunda = panel.FilasOfertas[1];
            StringAssert.Contains("2x1 en cañas", primera.anuncio); StringAssert.Contains("Hasta el", primera.anuncio);
            StringAssert.Contains("Por " + FormatoPrecio.Euros(990), primera.anuncio);
            StringAssert.Contains("Tapa gratis", segunda.anuncio); StringAssert.Contains("Caducada el", segunda.anuncio);
            Assert.AreEqual("Borrar", primera.borrar.text);
            Assert.AreEqual("Borrar la oferta Tapa gratis", segunda.anuncioBorrar);
            Assert.IsNotNull(panel.PublicarOferta);
        }

        [Test] public void Ofertas_Borrar_LaQuitaDelServidor_YDelPanel()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerOferta(Id1, "2x1 en cañas", 5);
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Ofertas);
            panel.PulsarBorrar(panel.FilasOfertas[0].ofertaId);
            Assert.IsFalse(almacen.Borrados.Count == 0, "Se pidió borrar.");
            StringAssert.Contains("lugares/" + Lugar1 + "/ofertas/" + Id1, almacen.Borrados.Last());
            Assert.AreEqual("Oferta borrada", pantalla.Toast.Texto.text);
            Assert.AreEqual(0, panel.FilasOfertas.Count);
        }

        // ---- Lectura sin cargar o fallida

        [Test] public void Precios_SinCargar_DiceCargando_YNoQueNoHayPrecios_Y_Falla_ConReintentar()
        {
            var puerto = new PuertoDeclaraciones();
            MontarCon(puerto, null, "negocio", (Lugar2, "verificada"));
            var panel = AbrirPanel(); Disponer();
            Assert.IsNull(panel.Vacio, "Mientras carga no se dice que no hay precios.");
            Assert.AreEqual("Cargando tu local…", panel.Aviso.text);
            puerto.Escucha(Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.SinConexion)); Disponer();
            Assert.IsNull(panel.Vacio); StringAssert.StartsWith("No se pudo cargar", panel.Aviso.text);
            Assert.IsNotNull(panel.Reintentar);
            int altas = puerto.Altas;
            panel.Pulsar(panel.Reintentar); Disponer();
            Assert.AreEqual(altas + 1, puerto.Altas, "Vuelve a leer.");
            puerto.Escucha(Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(new ConceptoDeclarado[0])); Disponer();
            Assert.IsNull(panel.Aviso); Assert.IsNotNull(panel.Vacio);
        }

        [Test] public void Ofertas_SinCargar_DiceCargando_YNoQueNoHayOfertas_Y_Falla_ConReintentar()
        {
            var puerto = new PuertoOfertas();
            MontarCon(null, puerto, "negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Ofertas); Disponer();
            Assert.IsNull(panel.Vacio);
            Assert.AreEqual("Cargando tu local…", panel.Aviso.text);
            puerto.Escucha(Resultado<IReadOnlyList<Oferta>>.Fallo(ErroresServidor.SinConexion)); Disponer();
            Assert.IsNull(panel.Vacio); StringAssert.StartsWith("No se pudo cargar", panel.Aviso.text);
            Assert.IsNotNull(panel.Reintentar);
            int altas = puerto.Altas;
            panel.Pulsar(panel.Reintentar); Disponer();
            Assert.AreEqual(altas + 1, puerto.Altas);
            puerto.Escucha(Resultado<IReadOnlyList<Oferta>>.Exito(new Oferta[0])); Disponer();
            Assert.IsNull(panel.Aviso); Assert.IsNotNull(panel.Vacio);
        }

        [Test] public void AlCambiarLosDatos_SeConservanLaPestana_YElDesplazamiento()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Avisos);
            panel.Contenido.scrollOffset = new Vector2(0, 40);
            var antes = panel.Contenido.scrollOffset;
            panel.Actualizar(); Disponer();
            Assert.AreEqual(PestanaPanel.Avisos, panel.Pestana);
            Assert.AreEqual(antes.y, panel.Contenido.scrollOffset.y, 0.5f);
        }

        // ---- Oferta retirada por avisos y permisos

        [Test] public void Avisos_DeUnaOfertaRetirada_LlevanElTextoDeLaOferta_Y_LaOfertaSaleRetirada()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerOferta(Id1, "2x1 en cañas", 5);
            string concepto = ReglaOferta.ConceptoAviso(Id1);
            PonerAviso("aaaaaaaaaa0000000001", concepto, "oferta_caducada", 1, 0.5);
            PonerAviso("aaaaaaaaaa0000000002", concepto, "oferta_caducada", 1, 0.6);
            PonerAviso("aaaaaaaaaa0000000003", concepto, "oferta_caducada", 1, 0.7);
            var panel = AbrirPanel(); panel.Elegir(PestanaPanel.Ofertas); Disponer();
            var o = pantalla.ServicioPanel.Ofertas(Lugar1).Single();
            Assert.IsFalse(o.Vigente); Assert.IsFalse(o.Caducada);
            StringAssert.Contains("Retirada por avisos de clientes", panel.FilasOfertas[0].anuncio);
            panel.Elegir(PestanaPanel.Avisos); Disponer();
            Assert.AreEqual("2x1 en cañas", panel.TitulosAvisos.Single().texto);
        }

        [Test] public void SinPermiso_NoHayEditarPrecios_PublicarOferta_NiBorrar_YSinAltaDisponible_NoHayDarDeAlta()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerOferta(Id1, "2x1 en cañas", 5);
            var servicio = new ServicioPanelNegocio(cuentas, lugares, aportes);
            var panel = new PantallaPanelNegocio(servicio, () => false, () => false, c => PrepararInterfaz.TextosEs[c]);
            servicio.Leer().GetAwaiter().GetResult();
            cuentas.Ofertas.Retener(Lugar1);
            Assert.IsNull(panel.EditarPrecios);
            panel.Elegir(PestanaPanel.Ofertas);
            Assert.IsNull(panel.PublicarOferta);
            Assert.AreEqual(1, panel.FilasOfertas.Count); Assert.IsNull(panel.FilasOfertas[0].borrar);
            Assert.IsFalse(panel.Controles().Any(c => c.Etiqueta() == "Borrar la oferta 2x1 en cañas"));
            panel.Olvidar(); servicio.Dispose();

            almacen.Borrar("usuarios/falsa/locales/" + Lugar1);
            var vacio = new ServicioPanelNegocio(cuentas, lugares, aportes);
            var sin = new PantallaPanelNegocio(vacio, () => false, () => false, c => PrepararInterfaz.TextosEs[c]);
            vacio.Leer().GetAwaiter().GetResult();
            Assert.IsNull(sin.Alta);
            sin.Olvidar(); vacio.Dispose();
        }

        // ---- Accesos

        [Test] public void EditarPrecios_AbreElEditor_PorEncimaDelPanel_YAlVolverSigueElPanel()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            panel.Pulsar(panel.EditarPrecios); Disponer();
            Assert.IsTrue(pantalla.EditorPreciosAbierto);
            var hueco = raiz.Q("hueco-editar-precios");
            Assert.Greater(Indice(hueco), Indice(raiz.Q("hueco-perfil")), "El editor sale encima del perfil y del panel.");
            Assert.IsTrue(pantalla.Atras()); Disponer();
            Assert.IsFalse(pantalla.EditorPreciosAbierto); Assert.IsTrue(pantalla.PanelNegocioAbierto);
            Assert.Less(Indice(hueco), Indice(raiz.Q("hueco-perfil")), "El hueco vuelve a su sitio.");
            Assert.IsTrue(pantalla.PerfilAbierto);
        }

        [Test] public void PublicarOferta_AbreElFormularioDeLaOferta()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            panel.Elegir(PestanaPanel.Ofertas);
            panel.Pulsar(panel.PublicarOferta); Disponer();
            Assert.IsTrue(pantalla.EditorPreciosAbierto);
            Assert.AreEqual(PasoEditor.Oferta, pantalla.EditorVista.Paso);
        }

        [Test] public void AlCambiarLasOfertas_ElPanelSePoneAlDia()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            Assert.AreEqual("Ofertas", panel.Pestanas.Query<Label>().ToList().Last().text);
            PonerOferta(Id1, "2x1 en cañas", 5);
            Assert.AreEqual("Ofertas 1", panel.Pestanas.Query<Label>().ToList().Last().text);
        }

        // ---- Pendiente, vacío y varios locales

        [Test] public void Pendiente_SoloCabecera_Explicacion_YReenviar()
        {
            Montar("negocio", (Lugar1, "pendiente"));
            var panel = AbrirPanel();
            Assert.AreEqual("Pendiente de verificar", panel.Estado.text);
            Assert.AreEqual("Para gestionar tu local, confirma el enlace que enviamos a tu correo o espera la revisión manual.", panel.Explicacion.text);
            Assert.IsNotNull(panel.Reenviar);
            Assert.IsNull(panel.Pestanas); Assert.IsNull(panel.EditarPrecios); Assert.IsNull(panel.PublicarOferta);
            int enviados = 0;
            auth.ResponderVerificacion = (_, __) => { enviados++; return Task.FromResult(Resultado<bool>.Exito(true)); };
            panel.Pulsar(panel.Reenviar);
            Assert.AreEqual(1, enviados);
            Assert.AreEqual("Solicitud enviada", pantalla.Toast.Texto.text);
        }

        [Test] public void Pendiente_ElReenvioQueFalla_DaElAvisoDeError()
        {
            Montar("negocio", (Lugar1, "pendiente"));
            var panel = AbrirPanel();
            auth.ResponderVerificacion = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.InicioReciente));
            panel.Pulsar(panel.Reenviar);
            Assert.AreEqual("Por seguridad, vuelve a entrar con tu cuenta y repite este paso.", pantalla.Toast.Texto.text);
        }

        [Test] public void SinLocal_Explica_YNoOfreceElAltaRetirada()
        {
            Montar("negocio");
            var panel = AbrirPanel();
            Assert.AreEqual("Aún no tienes un local", panel.Aviso.text);
            Assert.AreEqual("Reclama el tuyo desde su ficha o añade el sitio desde el buscador.", panel.AvisoDetalle.text);
            // 6a retira «Dar de alta mi local»; 6b lo sustituye por «Añadir un sitio» en el perfil, no en el panel.
            Assert.IsNull(panel.Alta);
            Assert.IsNull(panel.Pestanas);
            Assert.IsFalse(pantalla.AltaAbierta);
            Assert.IsTrue(pantalla.PanelNegocioAbierto);
            Assert.IsTrue(pantalla.PerfilAbierto);
        }

        [Test] public void VariosLocales_ChipsConSuEstado_YElPendienteSoloExplica()
        {
            Montar("negocio", (Lugar1, "verificada"), (Lugar2, "pendiente"));
            var panel = AbrirPanel(); Disponer();
            Assert.IsTrue(SeVe(panel.Chips));
            Assert.AreEqual(2, panel.FilasChips.Count);
            var anuncios = panel.FilasChips.Select(c => c.anuncio).ToList();
            CollectionAssert.Contains(anuncios, "Bar La Plaza, verificado");
            CollectionAssert.Contains(anuncios, "Bar Sol, pendiente de verificar");
            panel.ElegirLocal(Lugar2); Disponer();
            Assert.AreEqual("Bar Sol", panel.Nombre.text);
            Assert.IsNotNull(panel.Reenviar); Assert.IsNull(panel.Pestanas);
            panel.ElegirLocal(Lugar1); Disponer();
            Assert.AreEqual("Bar La Plaza", panel.Nombre.text); Assert.IsNotNull(panel.Pestanas);
        }

        [Test] public void ElUltimoAbierto_SeRecuerdaAlVolverAAbrir()
        {
            Montar("negocio", (Lugar1, "verificada"), (Lugar2, "pendiente"));
            var panel = AbrirPanel();
            var otro = panel.FilasChips.First(c => c.lugarId != panel.LugarId).lugarId;
            panel.ElegirLocal(otro);
            Assert.IsTrue(pantalla.Atras());
            pantalla.AbrirPanelNegocio();
            Assert.AreEqual(otro, pantalla.PanelNegocio.LugarId);
        }

        // ---- Sesión y TalkBack

        [Test] public void CerrarSesion_QuitaElPanel()
        {
            Montar("negocio", (Lugar1, "verificada"));
            AbrirPanel();
            cuentas.CerrarSesion(); Disponer();
            Assert.IsFalse(pantalla.PanelNegocioAbierto);
        }

        [Test] public void TalkBack_EncabezadosYCadaPrecioLeidoCompleto()
        {
            Montar("negocio", (Lugar1, "verificada"));
            PonerDeclarado("cafe", "Café", 150);
            AccesibilidadPantalla.LectorForzado = () => true;
            var panel = AbrirPanel(); Disponer();
            var recorrido = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(recorrido, "Mi negocio");
            Assert.IsTrue(recorrido.Any(r => r.StartsWith("Café, ") && r.Contains("Declarado por ti")), string.Join(" | ", recorrido));
            CollectionAssert.Contains(recorrido, "Editar precios");
            Assert.IsTrue(recorrido.Any(r => r.StartsWith("Bar La Plaza")), "La cabecera se lee con su tipo, dirección y estado.");
        }

        [Test] public void Escala200_LasPestanasUnaDebajoDeOtra()
        {
            Montar("negocio", (Lugar1, "verificada"));
            var panel = AbrirPanel();
            panel.PonerEscala(2f);
            Assert.IsTrue(panel.ClassListContains(PantallaPanelNegocio.ClaseGrande));
            panel.PonerEscala(1f);
            Assert.IsFalse(panel.ClassListContains(PantallaPanelNegocio.ClaseGrande));
        }
    }
}
