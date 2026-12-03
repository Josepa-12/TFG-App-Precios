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
    /// Historia 8.4, en un panel del tamaño del móvil: el bloque «Ofertas» de la ficha con «¿Ya no está vigente?», la etiqueta «%»
    /// del marcador y la sección «Ofertas» del editor del dueño verificado (publicar, errores junto al campo, borrar y Atrás).
    /// </summary>
    public class PruebasOfertasEnPanel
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
                new Lugar("casa-te", "Casa del Té", "Tetería", Plantilla.Hosteleria, new Coordenada(0, 0), conceptos: new[] { Concepto("te", "Té") }),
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
        ServicioAvisos avisos;
        readonly AvisosFalsos avisosFalsos = new AvisosFalsos();
        ServicioDeclaraciones declaraciones;
        ServicioOfertas ofertas;
        ServicioAportesLugares aportes;
        ServicioLugares lugares;
        SynchronizationContext anterior;

        [SetUp]
        public void Crear()
        {
            avisosFalsos.Creados.Clear(); // NUnit reutiliza la instancia entre pruebas
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Editor de precios en panel"); objeto.SetActive(false);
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
            negocio?.Dispose(); negocio = null;
            avisos?.Dispose(); avisos = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }


        sealed class AvisosFalsos : IAvisos
        {
            public readonly List<Aviso> Creados = new List<Aviso>();
            public Task<Resultado<bool>> Crear(string uid, Aviso aviso) { Creados.Add(aviso); return Task.FromResult(Resultado<bool>.Exito(true)); }
        }

        const string IdLugar = "bar-la-plaza";
        static string Coleccion => "lugares/" + IdLugar + "/ofertas/";

        void Montar(string tipo = "cliente", string estado = "verificada", bool avisosActivos = true)
        {
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            auth.Poner(CuentasFalsas.Ana);
            if (estado != null) almacen.Poner("propiedad/" + IdLugar, new Dictionary<string, object> { ["uid"] = "falsa", ["estado"] = estado });
            negocio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            declaraciones = new ServicioDeclaraciones(new DeclaracionesFirestore(almacen), cuentas);
            ofertas = new ServicioOfertas(new OfertasFirestore(almacen), new AvisosPublicosAlmacen(almacen), cuentas);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, declaraciones: declaraciones, ofertas: ofertas);
            if (avisosActivos) avisos = new ServicioAvisos(cuentas, avisosFalsos);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, aportesLugares: aportes);
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        static DateTime Dia(int mas) => DateTime.Now.Date.AddDays(mas);
        static readonly string Id1 = "abcdefghij0123456789", Id2 = "klmnopqrst0123456789";

        void PonerOferta(string id = null, string texto = "2x1 en cañas", long? cent = null, int finDias = 5, double creadoHoras = -1)
        {
            var d = new Dictionary<string, object>
            {
                ["texto"] = texto, ["fin"] = ReglaOferta.FinDelDia(Dia(finDias)), ["creado"] = DateTime.UtcNow.AddHours(creadoHoras),
            };
            if (cent.HasValue) d["precioCent"] = cent.Value;
            almacen.Poner(Coleccion + (id ?? Id1), d);
        }

        void PonerAvisoCaducada(string ofertaId, string avisoId) =>
            almacen.Poner("lugares/" + IdLugar + "/avisos/" + avisoId, new Dictionary<string, object>
            {
                ["lugarId"] = IdLugar, ["conceptoId"] = "oferta-" + ofertaId, ["tipo"] = "oferta_caducada", ["peso"] = 1L, ["creado"] = DateTime.UtcNow,
            });

        FichaLugar AbrirFicha()
        {
            pantalla.AbrirFicha(lugares.Buscar(IdLugar)); Disponer();
            return pantalla.Ficha;
        }

        static List<string> Textos_(VisualElement e) => e.Query<Label>().ToList().Select(l => l.text).ToList();

        // ---- Ficha

        [Test] public void Ficha_MuestraElBloque_ConTextoPrecioYFin()
        {
            Montar(); PonerOferta(cent: 990);
            var f = AbrirFicha();
            Assert.IsNotNull(f.Ofertas); Assert.AreEqual("Ofertas", f.Ofertas.Titulo.text);
            var textos = Textos_(f.Ofertas);
            CollectionAssert.Contains(textos, "2x1 en cañas");
            CollectionAssert.Contains(textos, "Por " + FormatoPrecio.Euros(990));
            CollectionAssert.Contains(textos, "Hasta el " + Dia(5).ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture));
            Assert.AreSame(f.Contenido.contentContainer.Children().First(), f.Ofertas, "Va lo primero bajo la fila de acciones.");
            Assert.AreEqual("¿Ya no está vigente?", f.Ofertas.Avisos.Single().text);
        }

        [Test] public void Ficha_SinPrecio_NoDiceNada_DePrecio()
        {
            Montar(); PonerOferta();
            CollectionAssert.IsEmpty(Textos_(AbrirFicha().Ofertas).Where(t => t.StartsWith("Por ")));
        }

        [Test] public void Ficha_OfertaCaducada_NoSale()
        {
            Montar(); PonerOferta(finDias: -1); AbrirFicha();
            Assert.IsNull(pantalla.Ficha.Ofertas);
        }

        [Test] public void Ficha_SinOfertas_SinBloque()
        {
            Montar(); AbrirFicha();
            Assert.IsNull(pantalla.Ficha.Ofertas);
        }

        [Test] public void Ficha_ConTresAvisos_Desaparece_ConDos_Sigue_YSePintaSinCerrarse()
        {
            Montar(); PonerOferta(); AbrirFicha();
            PonerAvisoCaducada(Id1, "AAAAAAAAAAAAAAAAAAAA"); PonerAvisoCaducada(Id1, "BBBBBBBBBBBBBBBBBBBB"); Disponer();
            Assert.IsNotNull(pantalla.Ficha.Ofertas, "Con dos avisos sigue.");
            PonerAvisoCaducada(Id1, "CCCCCCCCCCCCCCCCCCCC"); Disponer();
            Assert.IsNull(pantalla.Ficha.Ofertas, "Con tres desaparece de la ficha."); Assert.IsTrue(pantalla.FichaAbierta);
        }

        [Test] public void Avisar_ElClienteDaUnAvisoDeOfertaCaducada_YSaleElToast()
        {
            Montar(); PonerOferta(); var f = AbrirFicha();
            Assert.AreEqual(DisplayStyle.Flex, f.Ofertas.Avisos.Single().style.display.value);
            f.Ofertas.Avisar(f.Ofertas.Ofertas.Single());
            var a = avisosFalsos.Creados.Single();
            Assert.AreEqual(TipoAviso.OfertaCaducada, a.Tipo); Assert.AreEqual("oferta-" + Id1, a.ConceptoId); Assert.AreEqual(IdLugar, a.LugarId);
            StringAssert.StartsWith("Gracias", pantalla.Toast.Texto.text);
        }

        [Test] public void Avisar_ElDuenoDeUnNegocio_NoVeElBoton()
        {
            Montar(tipo: "negocio"); PonerOferta(); var f = AbrirFicha();
            Assert.AreEqual(DisplayStyle.None, f.Ofertas.Avisos.Single().style.display.value);
            f.Ofertas.Avisar(f.Ofertas.Ofertas.Single()); Assert.IsEmpty(avisosFalsos.Creados);
        }

        [Test] public void TalkBack_LeeLaOfertaEntera_YElBotonDeAvisar()
        {
            Montar(); PonerOferta(cent: 990); AbrirFicha();
            var recorrido = pantalla.Accesibilidad.Recorrido();
            Assert.IsTrue(recorrido.Any(t => t.StartsWith("2x1 en cañas. Por ") && t.Contains("Hasta el ")), string.Join(" | ", recorrido));
            CollectionAssert.Contains(recorrido, "¿Ya no está vigente?, 2x1 en cañas");
        }

        // ---- Marcador

        [Test] public void Marcador_PonePorcentajeArribaALaIzquierda_Y_AnadeConOfertaAlAnuncio()
        {
            var lugar = lugares.Buscar(IdLugar);
            var m = new MarcadorLugar(lugar, ResumenLugar.SinPrecio);
            Assert.IsNull(m.EtiquetaOferta); StringAssert.DoesNotContain("con oferta", m.Anuncio);
            m.CambiarOferta(true);
            Assert.IsNotNull(m.EtiquetaOferta); Assert.IsTrue(m.ConOferta); StringAssert.EndsWith(", con oferta", m.Anuncio);
            Assert.AreSame(m.Cuerpo, m.EtiquetaOferta.parent); Assert.IsTrue(m.EtiquetaOferta.ClassListContains("marcador__oferta"));
            m.CambiarOferta(true); Assert.AreEqual(1, m.Cuerpo.Children().Count(e => e.ClassListContains("marcador__oferta")));
            m.CambiarResumen(ResumenLugar.SinPrecio); StringAssert.EndsWith(", con oferta", m.Anuncio, "Un cambio de precio conserva la oferta.");
            m.CambiarOferta(false);
            Assert.IsNull(m.EtiquetaOferta); StringAssert.DoesNotContain("con oferta", m.Anuncio);
        }

        [Test] public void Marcador_UnLugarPublico_NuncaTieneOferta()
        {
            var parque = new Lugar("parque", "Parque", "Parque", Plantilla.ServicioLocal, new Coordenada(0, 0), publico: true);
            var m = new MarcadorLugar(parque, ResumenLugar.SinPrecio); m.CambiarOferta(true);
            Assert.IsFalse(m.ConOferta); Assert.IsNull(m.EtiquetaOferta);
        }

        [Test] public void Marcador_EnLaPantalla_TieneElPorcentajeMientrasHayOfertaVigente()
        {
            Montar(); AbrirFicha();
            var marcador = pantalla.Capa.Marcadores.First(x => x.Lugar.Id == IdLugar);
            Assert.IsFalse(marcador.ConOferta);
            PonerOferta(); Disponer();
            Assert.IsTrue(marcador.ConOferta); StringAssert.EndsWith(", con oferta", marcador.Anuncio);
            almacen.Poner(Coleccion + Id1, null); Disponer();
        }

        // ---- Editor del dueño

        void AbrirEditor()
        {
            AbrirFicha();
            Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible); pantalla.Ficha.TocarEditarPrecios(); Disponer();
            Assert.IsNotNull(pantalla.EditorVista);
        }

        static void Pulsar(Button b) => CamposEditor.Pulsar(b);

        [Test] public void Editor_LaListaTieneLaSeccionOfertas_ConNuevaOferta()
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista;
            Assert.AreEqual("Ofertas", e.SeccionOfertas.text); Assert.IsNotNull(e.NuevaOferta); Assert.AreEqual("+ Nueva oferta", e.NuevaOferta.text);
            CollectionAssert.Contains(Textos_(e.Lista), "Aún no has publicado ninguna oferta.");
        }

        [Test] public void Editor_Publica_EscribeLasClavesDeLasReglas_Y_LaListaLaMuestraConBorrar()
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista;
            Pulsar(e.NuevaOferta); Disponer();
            Assert.AreEqual(PasoEditor.Oferta, e.Paso); Assert.AreEqual("Nueva oferta", e.Titulo.text);
            var o = e.Oferta; Assert.AreEqual(Dia(7), o.Fin.Dia, "Por defecto, una semana.");
            o.Texto.value = "  Café + tostada  "; o.Precio.Campo.value = "2,50"; o.Fin.Sumar(3);
            Pulsar(o.Publicar); Disponer();
            var doc = almacen.Escrituras.Last(x => x.ruta.StartsWith(Coleccion));
            CollectionAssert.AreEquivalent(new[] { "texto", "precioCent", "fin", "creado" }, doc.campos.Keys);
            Assert.AreEqual("Café + tostada", doc.campos["texto"]); Assert.AreEqual(250, doc.campos["precioCent"]);
            Assert.AreEqual(ReglaOferta.FinDelDia(Dia(10)), (DateTime)doc.campos["fin"]);
            Assert.IsTrue(ReglaOferta.IdValido(doc.ruta.Substring(Coleccion.Length)));
            Assert.AreEqual(PasoEditor.Lista, e.Paso); Assert.AreEqual("Oferta publicada", pantalla.Toast.Texto.text);
            Assert.AreEqual(1, e.BotonesBorrarOferta.Count); Assert.AreEqual("Borrar", e.BotonesBorrarOferta[0].text);
            CollectionAssert.Contains(Textos_(e.Lista), "Café + tostada");
        }

        [Test] public void Editor_SinPrecio_NoEscribeLaClavePrecio()
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista; Pulsar(e.NuevaOferta); Disponer();
            e.Oferta.Texto.value = "2x1 en cañas"; Pulsar(e.Oferta.Publicar);
            CollectionAssert.DoesNotContain(almacen.Escrituras.Last(x => x.ruta.StartsWith(Coleccion)).campos.Keys, "precioCent");
        }

        [TestCase("-5", "El precio tiene que ser mayor que 0")]
        [TestCase("0", "El precio tiene que ser mayor que 0")]
        [TestCase("abc", "Escribe un importe, por ejemplo 12,50")]
        public void Editor_PrecioMalo_ErrorJuntoAlCampo_SinEscribirNiBorrarLoDemas(string precio, string esperado)
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista; Pulsar(e.NuevaOferta); Disponer();
            var o = e.Oferta; o.Texto.value = "2x1 en cañas"; o.Precio.Campo.value = precio; int antes = almacen.Escrituras.Count;
            Pulsar(o.Publicar); Disponer();
            Assert.AreEqual(esperado, o.Precio.Error.text); Assert.AreEqual(antes, almacen.Escrituras.Count);
            Assert.AreEqual(PasoEditor.Oferta, e.Paso); Assert.AreEqual("2x1 en cañas", o.Texto.value); Assert.AreEqual(precio, o.Precio.Campo.value);
            o.Precio.Campo.value = "3"; Assert.AreEqual("", o.Precio.Error.text, "Al escribir, el error se quita.");
        }

        [Test] public void Editor_TextoCorto_ErrorJuntoAlTexto()
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista; Pulsar(e.NuevaOferta);
            e.Oferta.Texto.value = "abc"; Pulsar(e.Oferta.Publicar);
            Assert.AreEqual("Escribe al menos 5 letras.", e.Oferta.ErrorTexto.text);
        }

        [Test] public void Editor_LaFechaVaDeHoyAHoyMasNoventa_Y_NoSalePorDebajo()
        {
            var s = new SelectorDia("Termina el", "t", Dia(0), Dia(0));
            s.Sumar(-1); Assert.AreEqual(Dia(0), s.Dia);
            s.Sumar(200); Assert.AreEqual(Dia(90), s.Dia);
            s.Sumar(-1); Assert.AreEqual(Dia(89), s.Dia);
        }

        [Test] public void Editor_ConTresVigentes_NoDejaPublicarOtra()
        {
            Montar(tipo: "negocio");
            PonerOferta(Id1); PonerOferta(Id2); PonerOferta("uvwxyz01234567890123");
            AbrirEditor(); var e = pantalla.EditorVista; Pulsar(e.NuevaOferta); Disponer();
            e.Oferta.Texto.value = "Otra oferta"; int antes = almacen.Escrituras.Count; Pulsar(e.Oferta.Publicar);
            Assert.AreEqual("Ya tienes 3 ofertas vigentes. Borra una para publicar otra.", e.Oferta.ErrorEnvio.text);
            Assert.AreEqual(antes, almacen.Escrituras.Count);
        }

        [Test] public void Editor_Borra_LaOferta_Y_DesapareceDeLaLista()
        {
            Montar(tipo: "negocio"); PonerOferta(); AbrirEditor(); var e = pantalla.EditorVista;
            Assert.AreEqual(1, e.BotonesBorrarOferta.Count);
            Pulsar(e.BotonesBorrarOferta[0]); Disponer();
            Assert.AreEqual("Oferta borrada", pantalla.Toast.Texto.text); Assert.AreEqual(0, e.BotonesBorrarOferta.Count);
            CollectionAssert.Contains(almacen.Borrados, Coleccion + Id1);
        }

        [Test] public void Editor_ElDuenoVeUnaOfertaQuitadaPorAvisos_ParaBorrarla()
        {
            Montar(tipo: "negocio"); PonerOferta();
            AbrirFicha();
            PonerAvisoCaducada(Id1, "AAAAAAAAAAAAAAAAAAAA"); PonerAvisoCaducada(Id1, "BBBBBBBBBBBBBBBBBBBB"); PonerAvisoCaducada(Id1, "CCCCCCCCCCCCCCCCCCCC");
            Assert.IsFalse(ofertas.Hay(IdLugar));
            Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible); pantalla.Ficha.TocarEditarPrecios(); Disponer();
            Assert.AreEqual(1, pantalla.EditorVista.BotonesBorrarOferta.Count);
        }

        [Test] public void Editor_Atras_DelFormularioVuelveALaLista()
        {
            Montar(tipo: "negocio"); AbrirEditor(); var e = pantalla.EditorVista; Pulsar(e.NuevaOferta); Disponer();
            Assert.IsTrue(pantalla.Atras()); Disponer();
            Assert.AreEqual(PasoEditor.Lista, e.Paso); Assert.IsTrue(pantalla.EditorPreciosAbierto);
        }

        [Test] public void Editor_SoloElDuenoVerificado_PublicaEnElServicio()
        {
            Montar(tipo: "cliente");
            Assert.IsFalse(ofertas.Puede);
            Assert.AreEqual(EstadoOferta.NoPermitido, ofertas.Publicar(IdLugar, "2x1 en cañas", null, Dia(3)).Result.Estado);
        }
    }
}
