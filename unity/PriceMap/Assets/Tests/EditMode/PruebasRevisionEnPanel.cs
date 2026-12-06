using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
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
    /// Historia 7.2 en un panel del tamaño del móvil: la etiqueta «En revisión» de la ficha (en el sitio de la frescura, con su
    /// explicación al tocarla y «Puede que haya cerrado»), TalkBack y la pregunta de llegada (primero y marcado, «¿Sigue
    /// costando X €?»).
    /// </summary>
    public class PruebasRevisionEnPanel
    {
        static readonly DateTime Ahora = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        const string Lugar = "clinica-areas", Sesion = "fisioterapia-sesion-de-fisioterapia";

        class MapaFalso : IMapa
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

        class PreferenciasFalsas : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        class SistemaClaro : ITemaSistema { public bool EsOscuro => false; }

        GameObject objeto;
        PanelSettings ajustes;
        RenderTexture textura;
        VisualElement raiz;
        PantallaMapa pantalla;
        AlmacenEnMemoria almacen;
        ServicioLugares lugares;
        ServicioAportesLugares aportes;
        ServicioRevision revision;
        int siguiente;

        [SetUp]
        public void Crear()
        {
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura; ajustes.scaleMode = PanelScaleMode.ConstantPixelSize; ajustes.scale = 2.75f;
            objeto = new GameObject("Revision en panel"); objeto.SetActive(false);
            var doc = objeto.AddComponent<UIDocument>(); doc.panelSettings = ajustes;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            pantalla = objeto.AddComponent<PantallaMapa>(); objeto.SetActive(true); raiz = doc.rootVisualElement;
            var prefs = new PreferenciasFalsas();
            lugares = new ServicioLugares(new RepositorioLugaresJson());
            Assert.IsTrue(lugares.Cargar().Ok);
            almacen = new AlmacenEnMemoria();
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, new CatalogoConceptosJson(),
                () => PrepararInterfaz.TextosEs[ClavesTexto.FichaGastoPersona], () => PrepararInterfaz.TextosEs[ClavesTexto.FichaGastoUnidad], () => Ahora);
            revision = new ServicioRevision(new AvisosPublicosAlmacen(almacen), aportes, () => Ahora);
            var tema = new ServicioTema(prefs, new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, Ahora, raiz, aportesLugares: aportes);
            tema.Iniciar();
            Disponer();
        }

        [TearDown]
        public void Limpiar()
        {
            AccesibilidadPantalla.LectorForzado = null;
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null;
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Aviso(string concepto, double peso, double diasAtras, string tipo = "precio_cambiado") =>
            almacen.Poner(AvisosPublicosAlmacen.Coleccion(Lugar) + "/" + (siguiente++).ToString("D20"), new Dictionary<string, object>
            {
                ["lugarId"] = Lugar, ["conceptoId"] = concepto, ["tipo"] = tipo, ["peso"] = peso, ["creado"] = Ahora.AddDays(-diasAtras),
            });

        void Tres(string concepto) { for (int i = 0; i < 3; i++) Aviso(concepto, 1, 2 - i * 0.1); }

        void Aporte(string concepto, double diasAtras, int cent = 4000) =>
            almacen.Poner(AportesPublicosAlmacen.Coleccion(Lugar) + "/p" + (siguiente++), new Dictionary<string, object>
            {
                ["lugarId"] = Lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["creado"] = Ahora.AddDays(-diasAtras),
            });

        FichaLugar Abrir()
        {
            pantalla.AbrirFicha(lugares.Buscar(Lugar));
            Disponer();
            return pantalla.Ficha;
        }

        static string T(string clave) => PrepararInterfaz.TextosEs[clave];

        // ── Ficha ──

        [Test]
        public void EnRevision_ElChipOcupaElSitioDeLaFrescura_YElPrecioSigueVisible()
        {
            var ficha = Abrir();
            Assert.IsNull(ficha.Fila(Sesion).Etiqueta, "Sin avisos, nada cambia.");
            Assert.IsNotNull(ficha.Fila(Sesion).Frescura);

            Tres(Sesion);
            Disponer();
            var fila = ficha.Fila(Sesion);
            Assert.IsNotNull(fila.Etiqueta);
            Assert.AreEqual("En revisión", fila.Etiqueta.Texto.text);
            Assert.IsNull(fila.Frescura, "No convive con «Al día».");
            Assert.IsNull(fila.PuntoFrescura);
            Assert.IsTrue(fila.PrecioMostrado.EnRevision);
            Assert.IsTrue(fila.PrecioMostrado.TienePrecio, "El precio se sigue mostrando.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(fila.Precio.text));
            Assert.AreNotEqual(T(ClavesTexto.FichaConsultar), fila.Precio.text);
            Assert.IsNotNull(ficha.Filas.First(f => f != fila && f.Etiqueta == null).Frescura, "Los demás conceptos, igual.");
            Assert.IsFalse(ficha.Cierre.visible && ficha.Cierre.style.display == DisplayStyle.Flex, "Sin cierre.");
            Assert.AreEqual(PickingMode.Position, fila.Etiqueta.pickingMode, "Se puede tocar aunque la fila no capture toques.");
            Assert.GreaterOrEqual(fila.Etiqueta.worldBound.height, 43.5f, "La zona que se toca mide unos 44 dp.");
            Assert.AreEqual(1, ficha.Filas.Count(f => f.Etiqueta != null));
        }

        [Test]
        public void Tocarla_DespliegaLaExplicacion_YOtraVezLaPliega()
        {
            var ficha = Abrir(); Tres(Sesion); Disponer();
            var fila = ficha.Fila(Sesion);
            Assert.IsNull(ficha.Explicacion(Sesion));
            fila.Etiqueta.Pulsar();
            var texto = ficha.Explicacion(Sesion);
            Assert.IsNotNull(texto);
            Assert.AreEqual("Varios clientes dicen que este precio ha cambiado. Si vas, confírmalo y ganarás monedas.", texto.text);
            var hijos = ficha.Contenido.Children().ToList();
            Assert.AreEqual(hijos.IndexOf(fila) + 1, hijos.IndexOf(texto), "Bajo la fila.");
            fila.Etiqueta.Pulsar();
            Assert.IsNull(ficha.Explicacion(Sesion));
        }

        [Test]
        public void LaExplicacionDesplegada_SobreviveAlRepintar_YSeOlvidaAlAbrirOtraFicha()
        {
            var ficha = Abrir(); Tres(Sesion); Disponer();
            ficha.Fila(Sesion).Etiqueta.Pulsar();
            Aviso(Sesion, 2, 0.5); // llega otro aviso: se repinta
            Disponer();
            Assert.IsNotNull(ficha.Explicacion(Sesion), "Sigue abierta.");
            Assert.IsNotNull(ficha.Fila(Sesion).Etiqueta);
            pantalla.CerrarFicha();
            Abrir();
            Assert.IsNull(ficha.Explicacion(Sesion), "Una ficha nueva empieza plegada.");
        }

        [Test]
        public void PosibleCierre_CabeceraYTodosLosConceptosEnRevision()
        {
            var ficha = Abrir();
            Aviso("*", 2, 2, "cerrado"); Aviso("*", 2, 1, "cerrado");
            Disponer();
            Assert.AreEqual(DisplayStyle.Flex, ficha.Cierre.style.display.value);
            Assert.AreEqual("Puede que haya cerrado", ficha.Cierre.Texto.text);
            Assert.IsFalse(ficha.Cierre.Pulsable, "Es solo texto.");
            Assert.IsTrue(ficha.Filas.Count > 1);
            Assert.IsTrue(ficha.Filas.All(f => f.Etiqueta != null), "Todos en revisión.");
            Assert.IsTrue(ficha.Filas.All(f => f.PrecioMostrado.PosibleCierre));
            StringAssert.Contains("Puede que haya cerrado", string.Join("|", ficha.TextosTalkBack().Select(t => t.texto)));
        }

        [Test]
        public void UnAporteNuevo_QuitaLaEtiqueta_AunqueElPrecioNoCambie()
        {
            var ficha = Abrir(); Tres(Sesion); Disponer();
            Assert.IsNotNull(ficha.Fila(Sesion).Etiqueta);
            Aporte(Sesion, 0.01); // la confirmación publicada, posterior a los avisos
            Disponer();
            Assert.IsNull(ficha.Fila(Sesion).Etiqueta);
            Assert.IsNotNull(ficha.Fila(Sesion).Frescura);
        }

        FichaLugar AbrirConCierreA(float escala)
        {
            EscalaFuente.Forzada = () => escala;
            raiz.style.width = 360f; Disponer(); // ancho de 360 dp (el panel de la prueba mide 392)
            Aviso("*", 2, 2, "cerrado"); Aviso("*", 2, 1, "cerrado");
            var ficha = Abrir();
            ficha.MostrarAcciones(true);
            // Peor caso: con sesión salen los tres botones redondos
            ficha.BotonAvisar.style.display = DisplayStyle.Flex; ficha.BotonFavorito.style.display = DisplayStyle.Flex;
            for (int i = 0; i < 6; i++) { EscalaFuente.Aplicar(raiz, escala); Disponer(); }
            Assert.AreEqual(DisplayStyle.Flex, ficha.Cierre.style.display.value);
            return ficha;
        }

        [Test]
        public void Al200YEn360dp_ElAreaDePreciosTieneAlto_YNadaSeSolapa()
        {
            var ficha = AbrirConCierreA(2f);
            Assert.IsTrue(ficha.ClassListContains(FichaLugar.ClaseEscalaGrande));
            var hoja = ficha.Hoja.worldBound;
            var titulo = ficha.Titulo.worldBound;
            var botones = new VisualElement[] { ficha.BotonAvisar, ficha.BotonFavorito, ficha.BotonCerrar }
                .Where(b => b.resolvedStyle.display != DisplayStyle.None).ToArray();
            Assert.AreEqual(3, botones.Length);
            foreach (var b in botones)
            {
                Assert.GreaterOrEqual(b.worldBound.width, 47.5f); Assert.GreaterOrEqual(b.worldBound.height, 47.5f);
                Assert.GreaterOrEqual(b.worldBound.yMin, ficha.Direccion.worldBound.yMax - 0.5f, "Los botones van bajo el texto.");
                Assert.LessOrEqual(b.worldBound.xMax, hoja.xMax + 0.5f);
            }
            Assert.Greater(titulo.width, hoja.width * 0.8f, "El nombre usa casi todo el ancho.");
            for (int i = 1; i < botones.Length; i++)
            {
                Assert.AreEqual(botones[0].worldBound.yMin, botones[i].worldBound.yMin, 0.5f, "Todos en la misma fila.");
                Assert.LessOrEqual(botones[i - 1].worldBound.xMax, botones[i].worldBound.xMin + 0.5f, "Sin solape.");
            }
            Assert.LessOrEqual(botones[0].worldBound.yMax, ficha.Cierre.worldBound.yMin + 0.5f);
            Assert.LessOrEqual(ficha.Cierre.worldBound.yMax, ficha.FilaAcciones.worldBound.yMin + 0.5f);
            Assert.LessOrEqual(ficha.FilaAcciones.worldBound.yMax, ficha.Contenido.worldBound.yMin + 0.5f);
            Assert.GreaterOrEqual(ficha.Contenido.worldBound.height, 120f, "El área de precios (o su scroll) conserva alto.");
            Assert.LessOrEqual(ficha.Contenido.worldBound.yMax, hoja.yMax + 0.5f);
        }

        [Test]
        public void ALaEscalaNormal_LaCabeceraEsLaDeSiempre()
        {
            var ficha = AbrirConCierreA(1f);
            Assert.IsFalse(ficha.ClassListContains(FichaLugar.ClaseEscalaGrande));
            var hoja = ficha.Hoja.worldBound;
            Assert.AreEqual(ficha.Titulo.worldBound.yMin, ficha.BotonCerrar.worldBound.yMin, 24f, "Botones a la derecha del nombre.");
            Assert.Less(ficha.Titulo.worldBound.xMax, ficha.BotonFavorito.worldBound.xMin, "A la derecha, no debajo.");
            Assert.Less(ficha.Titulo.worldBound.width, hoja.width * 0.8f);
        }

        [Test]
        public void SinAvisos_LaFichaNoCambia()
        {
            var ficha = Abrir();
            Assert.IsTrue(ficha.Filas.All(f => f.Etiqueta == null));
            Assert.AreNotEqual(DisplayStyle.Flex, ficha.Cierre.style.display.value);
            Assert.IsFalse(ficha.Contenido.Query<Label>(className: "ficha__revision-texto").ToList().Any(l => l.style.display != DisplayStyle.None),
                "Solo cuenta lo que se ve: la explicación de «Sin confirmar» vive oculta en el contenido (6b).");
        }

        [Test]
        public void SoloSeEscuchanLosAvisosDeLaFichaYDeLaPregunta()
        {
            Abrir();
            CollectionAssert.AreEqual(new[] { Lugar }, revision.Escuchados);
            pantalla.CerrarFicha();
            typeof(PantallaMapa).GetMethod("ActualizarAportes", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pantalla, null);
            Assert.AreEqual(0, revision.Escuchados.Count, "Con la ficha cerrada no se escucha ninguno, aunque haya marcadores a la vista.");
        }

        [Test]
        public void TalkBack_ElChipEsUnBoton_YLaExplicacionSeLee()
        {
            var ficha = Abrir(); Tres(Sesion); Disponer();
            var fila = ficha.Fila(Sesion);
            StringAssert.Contains("En revisión", fila.Anuncio);
            StringAssert.DoesNotContain("Al día", fila.Anuncio, "Ni «Al día» ni «En revisión» a la vez.");
            var recorrido = pantalla.Accesibilidad.Recorrido();
            int i = recorrido.IndexOf(fila.Anuncio);
            Assert.GreaterOrEqual(i, 0);
            Assert.AreEqual("En revisión, toca para ver el motivo", recorrido[recorrido.IndexOf("En revisión, toca para ver el motivo")]);
            CollectionAssert.DoesNotContain(recorrido, T(ClavesTexto.RevisionExplicacion));

            fila.Etiqueta.Pulsar();
            var tras = pantalla.Accesibilidad.Recorrido();
            int boton = tras.IndexOf("En revisión, toca para ver el motivo");
            Assert.GreaterOrEqual(boton, 0);
            Assert.AreEqual(T(ClavesTexto.RevisionExplicacion), tras[boton + 1], "La explicación va justo detrás del botón.");
        }

        [Test]
        public void ElChip_SeVeConElColorDeAviso_EnLosDosTemas()
        {
            var ficha = Abrir(); Tres(Sesion); Disponer();
            var chip = ficha.Fila(Sesion).Etiqueta.Q("etiqueta-revision-pastilla");
            var claro = chip.resolvedStyle.backgroundColor;
            Assert.AreNotEqual(Color.clear, claro);
            Assert.Greater(claro.r, 0.9f, "Fondo ámbar claro.");
            raiz.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", true); Disponer();
            var oscuro = chip.resolvedStyle.backgroundColor;
            Assert.Less(oscuro.r, 0.5f, "Fondo ámbar oscuro en el tema oscuro.");
            Assert.AreNotEqual(claro, oscuro);
        }

        // ── Pregunta de llegada ──

        static Concepto Fijo(string id, string nombre, int cent = 4000, ValorPrecio? valor = null) =>
            new Concepto(id, "", nombre, "sesión", PruebasFlujoPregunta.Fuente(valor ?? ValorPrecio.Fijo(cent)));

        static Func<Revision> En(params string[] ids)
        {
            var avisos = new List<Aviso>();
            foreach (var id in ids) for (int i = 0; i < 3; i++) avisos.Add(new Aviso(Lugar, id, TipoAviso.PrecioCambiado, 1, PruebasFlujoPregunta.Ahora.AddDays(-1)));
            return () => ReglaRevision.Calcular(avisos, null, PruebasFlujoPregunta.Ahora);
        }

        static (HojaPregunta hoja, FlujoPregunta flujo) Hoja(Lugar lugar, Func<Revision> revision)
        {
            var flujo = new FlujoPregunta(lugar, PruebasFlujoPregunta.Ahora, null, revision);
            var hoja = new HojaPregunta(new Visita(Lugar, PruebasFlujoPregunta.Ahora), lugar, () => { });
            return (hoja, flujo);
        }

        static Lugar Clinica(params Concepto[] c) => new Lugar(Lugar, "Clínica Areas", "Clínica", Plantilla.ServicioLocal, default, conceptos: c);

        [Test]
        public void Pregunta_ElConceptoEnRevisionSaleElPrimero_ConLaEtiqueta()
        {
            var lugar = Clinica(Fijo("a", "Tratamiento Vossman", 4500), Fijo("b", "Sesión de fisioterapia"), Fijo("c", "Ondas de choque", 5000));
            var (hoja, flujo) = Hoja(lugar, En("b"));
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            var opciones = hoja.Botones.Where(b => b.boton.ClassListContains("pregunta-opcion")).ToList();
            Assert.AreEqual(3, opciones.Count);
            StringAssert.StartsWith("Sesión de fisioterapia", opciones[0].anuncio);
            StringAssert.EndsWith("En revisión", opciones[0].anuncio, "TalkBack lo dice.");
            Assert.IsTrue(opciones[0].boton.ClassListContains("pregunta-opcion--revision"));
            var chip = opciones[0].boton.Q<EtiquetaRevision>();
            Assert.IsNotNull(chip); Assert.AreEqual("En revisión", chip.Texto.text);
            Assert.IsFalse(chip.Pulsable, "En la pregunta es solo una marca.");
            Assert.IsNull(opciones[1].boton.Q<EtiquetaRevision>()); Assert.IsNull(opciones[2].boton.Q<EtiquetaRevision>());
            StringAssert.DoesNotContain("En revisión", opciones[1].anuncio);
        }

        [Test]
        public void Pregunta_SinRevision_NoHayEtiquetaNiOrdenNuevo()
        {
            var lugar = Clinica(Fijo("a", "Uno"), Fijo("b", "Dos"));
            var (hoja, flujo) = Hoja(lugar, En());
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            var opciones = hoja.Botones.Where(b => b.boton.ClassListContains("pregunta-opcion")).ToList();
            StringAssert.StartsWith("Uno", opciones[0].anuncio);
            Assert.IsEmpty(hoja.Contenido.Query<EtiquetaRevision>().ToList());
        }

        [Test]
        public void Pregunta_TeCosto_EnRevision_SigueCostando_ConSiYOtroPrecio()
        {
            var lugar = Clinica(Fijo("a", "Sesión de fisioterapia", 4000));
            var (hoja, flujo) = Hoja(lugar, En("a"));
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            string euros = FormatoPrecio.Euros(4000);
            Assert.AreEqual("¿Sigue costando " + euros + "?", hoja.Titulo.text);
            var botones = hoja.Botones.Select(b => b.boton.text).ToList();
            CollectionAssert.Contains(botones, "Sí, " + euros);
            CollectionAssert.Contains(botones, "Otro precio");
            CollectionAssert.DoesNotContain(botones, "No, fueron…");
        }

        [Test]
        public void Pregunta_TeCosto_SinRevision_EsLaDeSiempre()
        {
            var lugar = Clinica(Fijo("a", "Sesión de fisioterapia", 4000));
            var (hoja, flujo) = Hoja(lugar, En());
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            Assert.AreEqual("¿Te costó " + FormatoPrecio.Euros(4000) + "?", hoja.Titulo.text);
            CollectionAssert.Contains(hoja.Botones.Select(b => b.boton.text).ToList(), "No, fueron…");
        }

        [Test]
        public void Pregunta_TeCosto_Desde_EnRevision_PreguntaNormal()
        {
            var lugar = Clinica(Fijo("a", "Sesión de fisioterapia", valor: ValorPrecio.Desde(4000)));
            var (hoja, flujo) = Hoja(lugar, En("a"));
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            StringAssert.StartsWith("¿Te costó", hoja.Titulo.text, "Con «desde» la pregunta de precio es la normal.");
            CollectionAssert.Contains(hoja.Botones.Select(b => b.boton.text).ToList(), "No, fueron…");
        }

        [Test]
        public void Pregunta_ElSiConfirmaConElMismoValor_YElOtroPrecioVaALaRegla()
        {
            var lugar = Clinica(Fijo("a", "Sesión de fisioterapia", 4000));
            var (hoja, flujo) = Hoja(lugar, En("a"));
            flujo.HasIdo(true); hoja.Pintar(flujo, null, false);
            Assert.AreEqual(4000, flujo.ImporteCent);
            var otro = hoja.Botones.First(b => b.boton.text == "Otro precio");
            otro.accion();
            Assert.AreEqual(PasoPregunta.TeCosto, flujo.Paso, "Sin servicio, el botón no avanza el flujo por sí solo.");
            flujo.OtroPrecio(); hoja.Pintar(flujo, null, false);
            Assert.AreEqual(4000, hoja.Valor, "La regla parte del precio mostrado.");
        }
    }
}
