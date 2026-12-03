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
    /// Historia 8.3, en un panel del tamaño del móvil: el botón «Editar precios» de la ficha del dueño verificado, la lista de
    /// conceptos, declarar uno de la web y uno nuevo, errores junto a su campo, variantes (horas por pasos de 30 min, días y tipo
    /// de cliente), borrar con confirmación, Atrás y TalkBack.
    /// </summary>
    public class PruebasEditorPreciosEnPanel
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
        ServicioDeclaraciones declaraciones;
        ServicioAportesLugares aportes;
        ServicioLugares lugares;
        SynchronizationContext anterior;
        const string Ruta = "lugares/bar-la-plaza/declaraciones/";

        [SetUp]
        public void Crear()
        {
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
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes); textura.Release(); Object.DestroyImmediate(textura);
            Textos.Forzados = null; EscalaFuente.Forzada = null; SynchronizationContext.SetSynchronizationContext(anterior);
        }

        // Arranca la pantalla con una cuenta de negocio (tipo dicho) y el local con la propiedad de ese estado y dueño
        void Montar(string tipo = "negocio", string estado = "verificada", string dueno = "falsa", Action antes = null, IDeclaraciones puertoDeclaraciones = null)
        {
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            auth.Poner(CuentasFalsas.Ana);
            if (estado != null) almacen.Poner("propiedad/bar-la-plaza", new Dictionary<string, object> { ["uid"] = dueno, ["estado"] = estado });
            antes?.Invoke();
            negocio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            declaraciones = new ServicioDeclaraciones(puertoDeclaraciones ?? new DeclaracionesFirestore(almacen), cuentas);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, declaraciones: declaraciones);
            var tema = new ServicioTema(new PreferenciasFalsas(), new SistemaClaro());
            pantalla.Inicializar(new MapaFalso(), tema, lugares, DateTime.UtcNow, raiz, cuentas: cuentas, aportesLugares: aportes);
            tema.Iniciar(); Disponer();
        }

        void Disponer() =>
            raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        EditorPrecios Abrir()
        {
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible, "La ficha de mi local verificado ofrece «Editar precios».");
            pantalla.Ficha.TocarEditarPrecios(); Disponer();
            Assert.IsNotNull(pantalla.EditorVista);
            return pantalla.EditorVista;
        }

        static void Pulsar(Button b) => CamposEditor.Pulsar(b);

        // Abre la ficha y el editor y entra en «Añadir concepto»
        EditorConcepto NuevoConcepto()
        {
            var e = Abrir(); Pulsar(e.Anadir); Disponer();
            Assert.AreEqual(PasoEditor.Concepto, e.Paso);
            return e.Concepto;
        }

        EditorVariante NuevaVariante(EditorConcepto c)
        {
            Pulsar(c.AnadirVariante); Disponer();
            Assert.AreEqual(PasoEditor.Variante, pantalla.EditorVista.Paso);
            return pantalla.EditorVista.Variante;
        }

        Dictionary<string, object> Documento(string id) => almacen.Escrituras.Last(x => x.ruta == Ruta + id).campos.ToDictionary(p => p.Key, p => p.Value);

        // ---- El botón de la ficha

        [TestCase("verificada", "falsa", true)]
        [TestCase("verificada", "otro", false)]
        [TestCase("pendiente", "falsa", false)]
        [TestCase(null, "falsa", false)]
        public void Boton_SoloEnMiLocalVerificado(string estado, string dueno, bool visible)
        {
            Montar(estado: estado, dueno: dueno); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.AreEqual(visible, pantalla.Ficha.EditarPreciosVisible);
            Assert.AreEqual(visible ? DisplayStyle.Flex : DisplayStyle.None, pantalla.Ficha.BotonEditarPrecios.style.display.value);
            if (visible) { Assert.AreEqual("Editar precios", pantalla.Ficha.BotonEditarPrecios.text); Assert.GreaterOrEqual(pantalla.Ficha.BotonEditarPrecios.worldBound.height, 43.5f); }
            Assert.AreEqual(visible, pantalla.Accesibilidad.Recorrido().Contains("Editar precios"));
            pantalla.Ficha.TocarEditarPrecios(); Assert.AreEqual(visible, pantalla.EditorPreciosAbierto);
        }

        [Test] public void PuntoLibre_NoOfreceEditar()
        {
            Montar(); pantalla.Ficha.AbrirPunto(new Coordenada(1, 2), false);
            Assert.IsFalse(pantalla.Ficha.EditarPreciosVisible);
        }

        [Test] public async Task AbrirEditorPrecios_ParaElPanelDeLaOchoCinco_ComprobandoLaPropiedad()
        {
            Montar(); Assert.IsTrue(await pantalla.AbrirEditorPrecios("bar-la-plaza")); Assert.IsTrue(pantalla.EditorPreciosAbierto);
            pantalla.CerrarEditorPrecios();
            almacen.Poner("propiedad/bar-la-plaza", new Dictionary<string, object> { ["uid"] = "falsa", ["estado"] = "pendiente" });
            Assert.IsFalse(await pantalla.AbrirEditorPrecios("bar-la-plaza")); Assert.IsFalse(pantalla.EditorPreciosAbierto);
            Assert.IsFalse(await pantalla.AbrirEditorPrecios("no-existe"));
        }

        // ---- La lista

        [Test] public void Lista_ConceptosDeLaWeb_YAnadir()
        {
            Montar(); var e = Abrir();
            Assert.AreEqual("Mis precios", e.Titulo.text); Assert.AreEqual("Bar La Plaza", e.Subtitulo.text);
            Assert.AreEqual(3, e.BotonesConcepto.Count);
            CollectionAssert.AreEqual(new[] { "Declarar mi precio", "Declarar mi precio", "Declarar mi precio" }, e.BotonesConcepto.Select(b => b.text));
            var textos = e.Lista.Query<Label>().ToList().Select(l => l.text).ToList();
            Assert.IsTrue(textos.Any(t => t.StartsWith("Web · 14")), "Cada concepto dice de dónde viene su precio.");
            Assert.AreEqual("Añadir concepto", e.Anadir.text);
            Assert.AreSame(raiz.Q("hueco-editar-precios"), e.parent);
            Assert.IsTrue(pantalla.ModalUbicacionAbierta);
        }

        // ---- Declarar

        [Test] public void DeclararSobreConceptoDeLaWeb_UsaSuId_Guarda_Y_ManaLoDeclarado()
        {
            Montar(); var e = Abrir(); Pulsar(e.BotonesConcepto[0]); Disponer();
            var c = e.Concepto;
            Assert.AreEqual("Concepto de la web", e.Subtitulo.text); Assert.AreEqual("Café", e.Titulo.text);
            Assert.AreEqual(DisplayStyle.None, c.Nombre.parent == c ? DisplayStyle.Flex : DisplayStyle.None, "El nombre de la web no se cambia.");
            Assert.AreEqual("14,00", c.Precio.Importe.Campo.value, "Parte del precio de la web.");
            c.Precio.Importe.Campo.value = "12"; Pulsar(c.Guardar); Disponer();

            var doc = Documento("cafe");
            Assert.AreEqual("fijo", doc["forma"]); Assert.AreEqual(1200, doc["importeCent"]); Assert.AreEqual("Café", doc["nombre"]);
            Assert.AreEqual(PasoEditor.Lista, e.Paso); Assert.AreEqual("Precio guardado", pantalla.Toast.Texto.text);
            var textos = e.Lista.Query<Label>().ToList().Select(l => l.text).ToList();
            Assert.IsTrue(textos.Any(t => t.StartsWith("Declarado por ti · 12")));
            Assert.AreEqual("Editar", e.BotonesConcepto[0].text);

            var fila = pantalla.Ficha.Contenido.Children().OfType<FilaConcepto>().First();
            StringAssert.Contains("12", fila.Precio.text); Assert.AreEqual("Declarado por el negocio", fila.Origen.text);
        }

        [Test] public void ConceptoNuevo_Guarda_ConSuSlug_Y_AparecePrimeroEnLaLista()
        {
            Montar(); var c = NuevoConcepto();
            Assert.AreEqual("Concepto nuevo", pantalla.EditorVista.Subtitulo.text);
            c.Nombre.value = "Menú del día"; c.Precio.Elegir(FormaDeclarada.Rango);
            c.Precio.Importe.Campo.value = "15"; c.Precio.Maximo.Campo.value = "25,50"; c.Unidad.value = "persona";
            Pulsar(c.Guardar); Disponer();
            var doc = Documento("menu-del-dia");
            Assert.AreEqual("rango", doc["forma"]); Assert.AreEqual(1500, doc["minCent"]); Assert.AreEqual(2550, doc["maxCent"]); Assert.IsNull(doc["importeCent"]);
            Assert.AreEqual("persona", doc["unidad"]); Assert.AreEqual(true, doc["actualizado"] is HoraServidor);
            var e = pantalla.EditorVista; Assert.AreEqual(4, e.BotonesConcepto.Count);
            Assert.AreEqual("Editar", e.BotonesConcepto.Last().text);
        }

        [Test] public void ACosnultar_NoNecesitaImporte()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Peinado"; c.Precio.Elegir(FormaDeclarada.Consultar);
            Assert.AreEqual(DisplayStyle.None, c.Precio.Importe.style.display.value);
            Pulsar(c.Guardar);
            Assert.AreEqual("consultar", Documento("peinado")["forma"]); Assert.AreEqual(true, Documento("peinado")["consultar"]);
        }

        // ---- Errores junto a su campo

        [Test] public void Errores_JuntoACadaCampo_SinBorrarNiGuardar()
        {
            Montar(); var c = NuevoConcepto();
            c.Nombre.value = "Me"; c.Precio.Importe.Campo.value = "0"; c.Unidad.value = "una unidad";
            int escrituras = almacen.Escrituras.Count;
            Pulsar(c.Guardar); Disponer();
            Assert.AreEqual("Escribe al menos 3 letras", c.ErrorNombre.text);
            Assert.AreEqual("El precio tiene que ser mayor que 0", c.Precio.Importe.Error.text);
            Assert.AreEqual("Me", c.Nombre.value); Assert.AreEqual("0", c.Precio.Importe.Campo.value); Assert.AreEqual("una unidad", c.Unidad.value);
            Assert.AreEqual(PasoEditor.Concepto, pantalla.EditorVista.Paso); Assert.AreEqual(escrituras, almacen.Escrituras.Count);
            c.Nombre.value = "Tin"; Assert.AreEqual("", c.ErrorNombre.text, "Al escribir, el error del campo se quita.");
        }

        [Test] public void RangoInvertido_ErrorJuntoAlMaximo()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Menú"; c.Precio.Elegir(FormaDeclarada.Rango);
            c.Precio.Importe.Campo.value = "25"; c.Precio.Maximo.Campo.value = "15"; Pulsar(c.Guardar);
            Assert.AreEqual("El máximo tiene que ser mayor que el mínimo", c.Precio.Maximo.Error.text); Assert.AreEqual("", c.Precio.Importe.Error.text);
        }

        [TestCase("abc", "Escribe un importe, por ejemplo 12,50")]
        [TestCase("", "Escribe un importe, por ejemplo 12,50")]
        [TestCase("-3", "El precio tiene que ser mayor que 0")]
        [TestCase("999999999", "Ese precio es demasiado alto")]
        public void ImporteNoValido_TextoSegunElMotivo(string escrito, string esperado)
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Tinte"; c.Precio.Importe.Campo.value = escrito; Pulsar(c.Guardar);
            Assert.AreEqual(esperado, c.Precio.Importe.Error.text);
        }

        [Test] public void NombreRepetido_Error()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Café"; c.Precio.Importe.Campo.value = "2"; Pulsar(c.Guardar);
            Assert.AreEqual("Ya tienes un concepto con ese nombre", c.ErrorNombre.text);
        }

        // ---- Variantes

        [Test] public void Variante_Horario_PasosDe30Min_CruzaLaMedianoche_YSeGuardaConElConcepto()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Entrada discoteca"; c.Precio.Importe.Campo.value = "10";
            var v = NuevaVariante(c);
            Assert.AreEqual("Nueva variante", pantalla.EditorVista.Titulo.text); Assert.AreEqual("20:00", v.Desde.Valor.text); Assert.AreEqual("00:00", v.Hasta.Valor.text);
            Assert.AreEqual("De 20:00 a 24:00", v.Resumen.text);
            v.Desde.Sumar(SelectorHora.Paso * 4); v.Hasta.Sumar(SelectorHora.Paso * 4);
            Assert.AreEqual("22:00", v.Desde.Valor.text); Assert.AreEqual("02:00", v.Hasta.Valor.text);
            Assert.AreEqual("De 22:00 a 02:00 · cruza la medianoche", v.Resumen.text);
            v.Desde.Sumar(-SelectorHora.Paso); Assert.AreEqual("21:30", v.Desde.Valor.text);
            v.Desde.Sumar(SelectorHora.Paso); v.Precio.Importe.Campo.value = "15";
            Pulsar(v.Guardar); Disponer();
            Assert.AreEqual(PasoEditor.Concepto, pantalla.EditorVista.Paso);
            Assert.AreEqual(1, c.BotonesVariante.Count);
            Assert.AreEqual("Entrada discoteca", c.Nombre.value, "Lo escrito en el concepto se conserva.");
            Pulsar(c.Guardar);
            var variantes = (List<object>)Documento("entrada-discoteca")["variantes"];
            var m = (Dictionary<string, object>)variantes.Single(); var cond = (Dictionary<string, object>)m["condicion"];
            Assert.AreEqual("horario", m["id"]); Assert.AreEqual("horario", cond["tipo"]); Assert.AreEqual(22 * 60, cond["desde"]); Assert.AreEqual(120, cond["hasta"]);
            Assert.AreEqual(1500, m["importeCent"]);
        }

        [Test] public void SelectorHora_DaLaVueltaALas24Horas()
        {
            var s = new SelectorHora("Desde", "t", 23 * 60 + 30); s.Sumar(30); Assert.AreEqual(0, s.Minutos);
            s.Sumar(-30); Assert.AreEqual(23 * 60 + 30, s.Minutos); Assert.AreEqual("23:30", s.Valor.text);
        }

        [Test] public void Variante_HorasIguales_ErrorJuntoALasHoras_SinPerderNada()
        {
            Montar(); var c = NuevoConcepto(); var v = NuevaVariante(c);
            v.Hasta.Poner(20 * 60); v.Precio.Importe.Campo.value = "9"; Pulsar(v.Guardar);
            Assert.AreEqual("Las horas no pueden ser iguales", v.ErrorHoras.text);
            Assert.AreEqual(PasoEditor.Variante, pantalla.EditorVista.Paso); Assert.AreEqual("9", v.Precio.Importe.Campo.value);
        }

        [Test] public void Variante_Dias_AlMenosUno_Y_SeGuardaEnIsoLunesUno()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Corte"; c.Precio.Importe.Campo.value = "12";
            var v = NuevaVariante(c); v.Elegir(TipoCondicion.Dia); v.Precio.Importe.Campo.value = "9";
            Pulsar(v.Guardar); Assert.AreEqual("Elige al menos un día", v.ErrorDias.text);
            v.AlternarDia(DayOfWeek.Monday); v.AlternarDia(DayOfWeek.Sunday); Assert.AreEqual("", v.ErrorDias.text);
            Assert.IsTrue(v.BotonesDia[0].ClassListContains("editor-dia--elegido")); Assert.IsFalse(v.BotonesDia[1].ClassListContains("editor-dia--elegido"));
            Pulsar(v.Guardar); Pulsar(c.Guardar);
            var cond = (Dictionary<string, object>)((Dictionary<string, object>)((List<object>)Documento("corte")["variantes"]).Single())["condicion"];
            CollectionAssert.AreEquivalent(new[] { 1, 7 }, ((List<object>)cond["dias"]).Cast<int>());
        }

        [Test] public void Variante_TipoDeCliente_Texto_Y_Precio()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Corte"; c.Precio.Importe.Campo.value = "12";
            var v = NuevaVariante(c); v.Elegir(TipoCondicion.TipoCliente); v.Precio.Importe.Campo.value = "8";
            Pulsar(v.Guardar); Assert.AreEqual("Escribe el tipo de cliente", v.ErrorCliente.text);
            v.Cliente.value = "Jubilados"; Pulsar(v.Guardar); Disponer();
            StringAssert.StartsWith("Jubilados · 8", c.FilaVariantes.Query<Label>().First().text);
            Pulsar(c.Guardar);
            Assert.AreEqual("cliente-jubilados", ((Dictionary<string, object>)((List<object>)Documento("corte")["variantes"]).Single())["id"]);
        }

        [Test] public void Variante_Editar_Y_Quitar()
        {
            Montar(); var c = NuevoConcepto();
            var v = NuevaVariante(c); v.Precio.Importe.Campo.value = "24"; Pulsar(v.Guardar);
            Pulsar(c.BotonesVariante[0]); Disponer();
            var editada = pantalla.EditorVista.Variante;
            Assert.AreEqual("Variante", pantalla.EditorVista.Titulo.text); Assert.AreEqual("24,00", editada.Precio.Importe.Campo.value);
            editada.Precio.Importe.Campo.value = "26"; Pulsar(editada.Guardar);
            Assert.AreEqual(2600, c.Borrador.Variantes.Single().ImporteCent);
            Pulsar(c.BotonesVariante[0]); Pulsar(pantalla.EditorVista.Variante.Quitar);
            Assert.IsEmpty(c.Borrador.Variantes); Assert.AreEqual(PasoEditor.Concepto, pantalla.EditorVista.Paso);
        }

        [Test] public void Variantes_TopeAlcanzado_OcultaAnadir()
        {
            Montar(); var c = NuevoConcepto();
            for (int i = 0; i < ParametrosNegocio.DeclaracionVariantesMaximo; i++)
            {
                var v = NuevaVariante(c); v.Desde.Poner(i * 60); v.Hasta.Poner(i * 60 + 30); v.Precio.Importe.Campo.value = "5"; Pulsar(v.Guardar);
            }
            Assert.AreEqual(DisplayStyle.None, c.AnadirVariante.style.display.value);
        }

        // ---- Borrar y renombrar

        void DeclararCafe() => new DeclaracionesFirestore(almacen).Guardar("bar-la-plaza",
            new ConceptoDeclarado { Id = "cafe", Nombre = "Café", Unidad = "unidad", ImporteCent = 1100, Actualizado = DateTime.UtcNow }).Wait();

        [Test] public void Borrar_PideConfirmacion_Cancelar_NoBorra_Confirmar_Borra()
        {
            Montar(antes: null); DeclararCafe(); var e = Abrir();
            Assert.AreEqual("Editar", e.BotonesConcepto[0].text); Pulsar(e.BotonesConcepto[0]); var c = e.Concepto;
            Assert.AreEqual("Concepto de la web", pantalla.EditorVista.Subtitulo.text);
            Pulsar(c.Borrar); Disponer();
            Assert.IsNotNull(e.Dialogo); Assert.AreEqual("¿Borrar «Café»?", e.DialogoTitulo.text);
            Pulsar(e.DialogoCancelar); Assert.IsNull(e.Dialogo); Assert.IsEmpty(almacen.Borrados);
            Pulsar(c.Borrar); Pulsar(e.DialogoConfirmar); Disponer();
            CollectionAssert.AreEqual(new[] { Ruta + "cafe" }, almacen.Borrados);
            Assert.IsNull(e.Dialogo); Assert.AreEqual(PasoEditor.Lista, e.Paso); Assert.AreEqual("Precio borrado", pantalla.Toast.Texto.text);
            Assert.AreEqual("Declarar mi precio", e.BotonesConcepto[0].text, "El concepto de la web sigue, sin lo declarado.");
        }

        [Test] public void ConceptoSinDeclaracion_NoOfreceBorrar()
        {
            Montar(); var e = Abrir(); Pulsar(e.BotonesConcepto[1]);
            Assert.AreEqual(DisplayStyle.None, e.Concepto.Borrar.style.display.value);
        }

        [Test] public void Renombrar_UnConceptoDeclarado_CreaElNuevo_YBorraElViejo()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Tinte"; c.Precio.Importe.Campo.value = "35"; Pulsar(c.Guardar);
            var e = pantalla.EditorVista; Pulsar(e.BotonesConcepto.Last()); var editar = e.Concepto;
            Assert.IsTrue(editar.NombreEditable); editar.Nombre.value = "Tinte pelo largo"; Pulsar(editar.Guardar);
            Assert.IsNotNull(Documento("tinte-pelo-largo")); CollectionAssert.Contains(almacen.Borrados, Ruta + "tinte");
            Assert.AreEqual(4, e.BotonesConcepto.Count, "Solo queda el nuevo.");
        }

        // ---- Fallos del servidor

        [Test] public void SinConexion_QuedaEnCola_ConAviso_YLaListaSeActualiza()
        {
            Montar(); var e = Abrir(); Pulsar(e.BotonesConcepto[0]);
            almacen.ResponderEscritura = (_, __) => new TaskCompletionSource<Resultado<bool>>().Task; // el servidor no contesta
            var c = e.Concepto; c.Precio.Importe.Campo.value = "12";
            var t = typeof(ServicioDeclaraciones).GetField("esperar", BindingFlags.Instance | BindingFlags.NonPublic);
            t.SetValue(declaraciones, (Func<int, Task>)(_ => Task.CompletedTask));
            Pulsar(c.Guardar); Disponer();
            Assert.AreEqual("Se enviará cuando haya conexión", pantalla.Toast.Texto.text); Assert.AreEqual(PasoEditor.Lista, e.Paso);
        }

        [Test] public void ErrorDelServidor_MuestraElErrorYConservaLoEscrito()
        {
            Montar(); var e = Abrir(); Pulsar(e.BotonesConcepto[0]);
            almacen.ResponderEscritura = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            var c = e.Concepto; c.Precio.Importe.Campo.value = "12"; Pulsar(c.Guardar);
            Assert.AreEqual("No se pudo guardar. Inténtalo de nuevo", c.ErrorEnvio.text); Assert.AreEqual("12", c.Precio.Importe.Campo.value);
            Assert.AreSame(c, pantalla.EditorVista.Concepto); Assert.IsFalse(pantalla.EditorVista.Ocupada);
        }

        [Test] public void SinPermiso_CierraElEditor_ConAviso()
        {
            Montar(); var e = Abrir(); Pulsar(e.BotonesConcepto[0]);
            almacen.ResponderEscritura = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Pulsar(e.Concepto.Guardar);
            Assert.IsFalse(pantalla.EditorPreciosAbierto); Assert.AreEqual("Ya no puedes editar los precios de este local", pantalla.Toast.Texto.text);
        }

        [Test] public void LoDeclaradoPorOtroMovil_PonePuestaAlDiaLaLista()
        {
            Montar(); var e = Abrir();
            DeclararCafe(); Disponer();
            Assert.AreEqual("Editar", e.BotonesConcepto[0].text);
        }

        // ---- Revisión: lectura sin cargar, rechazo tardío, ficha, permisos, ids y conceptos de la web

        sealed class PuertoControlado : IDeclaraciones
        {
            public Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> Escucha; public int Altas;
            public readonly List<ConceptoDeclarado> Guardados = new List<ConceptoDeclarado>();
            public Func<Task<Resultado<bool>>> Responder = () => Task.FromResult(Resultado<bool>.Exito(true));
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> alCambiar) { Altas++; Escucha = alCambiar; return null; }
            public Task<Resultado<bool>> Guardar(string lugarId, ConceptoDeclarado c) { Guardados.Add(c); return Responder(); }
            public Task<Resultado<bool>> Borrar(string lugarId, string id) => Responder();
            public void Llega(params ConceptoDeclarado[] c) => Escucha(Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(c));
            public void Falla() => Escucha(Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.SinConexion));
        }

        [Test] public void SinCargar_MuestraCargando_Bloquea_Y_AlLlegarMuestraLaLista()
        {
            var puerto = new PuertoControlado(); Montar(puertoDeclaraciones: puerto); var e = Abrir();
            Assert.AreEqual("Cargando tus precios…", e.EstadoLectura.text);
            Assert.IsEmpty(e.BotonesConcepto); Assert.IsNull(e.Anadir, "Sin saber qué hay declarado no se puede declarar ni añadir.");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Cargando tus precios…");
            puerto.Llega(); Disponer();
            Assert.IsNull(e.EstadoLectura); Assert.AreEqual(3, e.BotonesConcepto.Count); Assert.IsNotNull(e.Anadir);
        }

        [Test] public void LecturaFallida_Aviso_Reintentar_Y_SinDeclarar()
        {
            var puerto = new PuertoControlado(); Montar(puertoDeclaraciones: puerto); var e = Abrir();
            puerto.Falla(); Disponer();
            StringAssert.StartsWith("No se pudieron cargar", e.EstadoLectura.text); Assert.IsEmpty(e.BotonesConcepto); Assert.IsNotNull(e.Reintentar);
            int altas = puerto.Altas; Pulsar(e.Reintentar); Disponer();
            Assert.AreEqual(altas + 1, puerto.Altas); Assert.AreEqual("Cargando tus precios…", e.EstadoLectura.text);
            puerto.Llega(); Disponer(); Assert.AreEqual(3, e.BotonesConcepto.Count);
        }

        [Test] public void PerderLaLectura_ConElFormularioAbierto_NoDejaGuardar()
        {
            var puerto = new PuertoControlado(); Montar(puertoDeclaraciones: puerto); var e = Abrir(); puerto.Llega(); Disponer();
            Pulsar(e.BotonesConcepto[0]); Disponer(); var c = e.Concepto; c.Precio.Importe.Campo.value = "12";
            puerto.Falla(); Pulsar(c.Guardar); Disponer();
            StringAssert.StartsWith("No se pudieron cargar", c.ErrorEnvio.text); Assert.IsEmpty(puerto.Guardados);
            Assert.AreEqual(PasoEditor.Concepto, e.Paso, "Lo escrito se conserva.");
        }

        [Test] public void EnCola_RechazadaDespues_Toast()
        {
            var puerto = new PuertoControlado(); var pendiente = new TaskCompletionSource<Resultado<bool>>(); puerto.Responder = () => pendiente.Task;
            Montar(puertoDeclaraciones: puerto); var e = Abrir(); puerto.Llega(); Disponer();
            typeof(ServicioDeclaraciones).GetField("esperar", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(declaraciones, (Func<int, Task>)(_ => Task.CompletedTask));
            Pulsar(e.BotonesConcepto[0]); e.Concepto.Precio.Importe.Campo.value = "12"; Pulsar(e.Concepto.Guardar); Disponer();
            Assert.AreEqual("Se enviará cuando haya conexión", pantalla.Toast.Texto.text);
            pendiente.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); Disponer();
            Assert.AreEqual("No se pudo guardar el precio", pantalla.Toast.Texto.text);
        }

        [Test] public void Ficha_ElBotonSeVaAlCambiarDeLugar_YDeSesion()
        {
            Montar(); pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer();
            Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible);
            pantalla.AbrirFicha(lugares.Buscar("casa-te")); Assert.IsFalse(pantalla.Ficha.EditarPreciosVisible, "Otro lugar: el botón se reinicia al momento.");
            pantalla.AbrirFicha(lugares.Buscar("bar-la-plaza")); Disponer(); Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible);
            cuentas.CerrarSesion(); Disponer();
            Assert.IsFalse(pantalla.Ficha.EditarPreciosVisible, "Sin sesión, sin botón.");
        }

        [Test] public void Ficha_LaPropiedadDeOtroLugarNoVale()
        {
            Montar(); pantalla.AbrirFicha(lugares.Buscar("casa-te"));
            pantalla.Ficha.RefrescarNegocio(new Propiedad("falsa", EstadoPropiedad.Verificada), "falsa", "bar-la-plaza");
            Assert.IsFalse(pantalla.Ficha.EditarPreciosVisible);
            pantalla.Ficha.RefrescarNegocio(new Propiedad("falsa", EstadoPropiedad.Verificada), "falsa", "casa-te");
            Assert.IsTrue(pantalla.Ficha.EditarPreciosVisible);
        }

        [Test] public async Task AbrirEditorPrecios_NoAbreConCuentaDeCliente()
        {
            Montar(tipo: "cliente");
            Assert.AreNotEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.IsFalse(await pantalla.AbrirEditorPrecios("bar-la-plaza")); Assert.IsFalse(pantalla.EditorPreciosAbierto);
        }

        [Test] public async Task AbrirEditorPrecios_NoAbreSinSesion()
        {
            Montar(); cuentas.CerrarSesion();
            Assert.IsFalse(await pantalla.AbrirEditorPrecios("bar-la-plaza"));
        }

        [Test] public void IdDeVariante_SeRehaceSiCambiaElTipoOElCliente()
        {
            var original = new VarianteDeclarada { Id = "horario", Tipo = TipoCondicion.Horario, DesdeMinutos = 600, HastaMinutos = 700, ImporteCent = 500 };
            var v = new EditorVariante(original, () => { }, () => { });
            Assert.AreEqual("horario", v.Leer().Id, "Sin cambios conserva su id.");
            v.Elegir(TipoCondicion.Dia); v.AlternarDia(DayOfWeek.Monday);
            Assert.AreEqual("", v.Leer().Id, "Otro tipo de condición: el id viejo ya no vale.");
            var cliente = new VarianteDeclarada { Id = "cliente-jubilados", Tipo = TipoCondicion.TipoCliente, TipoCliente = "Jubilados", ImporteCent = 500 };
            var w = new EditorVariante(cliente, () => { }, () => { });
            Assert.AreEqual("cliente-jubilados", w.Leer().Id);
            w.Cliente.value = "Estudiantes"; Assert.AreEqual("", w.Leer().Id);
            w.Cliente.value = "  JUBILADOS "; Assert.AreEqual("cliente-jubilados", w.Leer().Id, "Mismo cliente con otra forma de escribirlo.");
        }

        [Test] public void IdDeVariante_AlCambiarDeHorarioADias_SeGuardaConElIdNuevo()
        {
            Montar(); var c = NuevoConcepto(); c.Nombre.value = "Corte"; c.Precio.Importe.Campo.value = "12";
            var v = NuevaVariante(c); v.Precio.Importe.Campo.value = "9"; Pulsar(v.Guardar);
            Pulsar(c.BotonesVariante[0]); var editar = pantalla.EditorVista.Variante;
            editar.Elegir(TipoCondicion.Dia); editar.AlternarDia(DayOfWeek.Friday); Pulsar(editar.Guardar); Pulsar(c.Guardar);
            var variante = (Dictionary<string, object>)((List<object>)Documento("corte")["variantes"]).Single();
            Assert.AreEqual("dias", variante["id"]);
        }

        [Test] public void ConceptoDeLaWeb_Te_SeDeclaraSinErroresInvisibles()
        {
            Montar(); pantalla.AbrirFicha(lugares.Buscar("casa-te")); Disponer();
            almacen.Poner("propiedad/casa-te", new Dictionary<string, object> { ["uid"] = "falsa", ["estado"] = "verificada" });
            pantalla.Ficha.RefrescarNegocio(new Propiedad("falsa", EstadoPropiedad.Verificada), "falsa", "casa-te"); Disponer();
            pantalla.Ficha.TocarEditarPrecios(); Disponer();
            var e = pantalla.EditorVista; Pulsar(e.BotonesConcepto[0]); Disponer();
            var c = e.Concepto; Assert.IsFalse(c.NombreEditable);
            c.Precio.Importe.Campo.value = "2"; Pulsar(c.Guardar); Disponer();
            Assert.AreEqual(PasoEditor.Lista, e.Paso, "Se guardó: nada de errores sin campo.");
            var doc = almacen.Escrituras.Last(x => x.ruta == "lugares/casa-te/declaraciones/te").campos;
            Assert.AreEqual("Té", doc["nombre"]); Assert.AreEqual(200, doc["importeCent"]);
            Assert.AreEqual("Precio guardado", pantalla.Toast.Texto.text);
        }

        // ---- Atrás, sesión y TalkBack

        [Test] public void Atras_DelDialogoALaHoja_DeLaVarianteAlConcepto_DelConceptoALaLista_YDeLaListaAlMapa()
        {
            Montar(); DeclararCafe(); var e = Abrir(); var antes = pantalla.Accesibilidad.Exclusivo;
            Pulsar(e.BotonesConcepto[0]); Pulsar(e.Concepto.Borrar);
            Assert.IsTrue(pantalla.Atras()); Assert.IsNull(e.Dialogo); Assert.AreEqual(PasoEditor.Concepto, e.Paso);
            var c = e.Concepto; var v = NuevaVariante(c);
            Assert.IsTrue(pantalla.Atras()); Assert.AreEqual(PasoEditor.Concepto, e.Paso); Assert.AreSame(c, e.Concepto);
            Assert.IsTrue(pantalla.Atras()); Assert.AreEqual(PasoEditor.Lista, e.Paso);
            Assert.IsTrue(pantalla.Atras()); Assert.IsFalse(pantalla.EditorPreciosAbierto); Assert.IsTrue(pantalla.FichaAbierta);
            Assert.AreSame(pantalla.Ficha.BotonEditarPrecios, pantalla.Accesibilidad.UltimoFoco);
        }

        [Test] public void CambioDeSesion_CierraElEditor()
        {
            Montar(); Abrir(); cuentas.CerrarSesion();
            Assert.IsFalse(pantalla.EditorPreciosAbierto); Assert.IsFalse(pantalla.ModalUbicacionAbierta);
        }

        [Test] public void TalkBack_Modal_Foco_Orden_Ajustables_Y_Botones_ConSuConcepto()
        {
            Montar(); var e = Abrir();
            Assert.AreSame(e.Titulo, pantalla.Accesibilidad.UltimoFoco);
            CollectionAssert.AreEqual(new[] { "Mis precios", "Bar La Plaza", "Cerrar mis precios" }.Take(2), pantalla.Accesibilidad.Recorrido().Take(2));
            var lista = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(lista, "Declarar mi precio, Café"); CollectionAssert.Contains(lista, "Añadir concepto");
            CollectionAssert.Contains(lista, "Cerrar mis precios");
            Pulsar(e.Anadir); Disponer(); var c = e.Concepto;
            lista = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(lista, "Nombre"); CollectionAssert.Contains(lista, "Volver"); CollectionAssert.Contains(lista, "Guardar");
            var v = NuevaVariante(c); lista = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(lista, "Desde"); CollectionAssert.Contains(lista, "Hasta");
            v.Elegir(TipoCondicion.Dia); pantalla.Accesibilidad.Reconstruir();
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "lun");
            Assert.AreEqual(1, pantalla.Accesibilidad.RecorridoConEstado().Count(x => x.etiqueta == "Días" && x.seleccionada));
        }

        [Test] public void TalkBack_DialogoDeBorrar_SoloElDialogo()
        {
            Montar(); DeclararCafe(); var e = Abrir(); Pulsar(e.BotonesConcepto[0]); Pulsar(e.Concepto.Borrar); Disponer();
            var lista = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(lista, "¿Borrar «Café»?"); CollectionAssert.Contains(lista, "Borrar"); CollectionAssert.Contains(lista, "Cancelar");
            CollectionAssert.DoesNotContain(lista, "Guardar");
        }

        [Test] public void Cerrar_ConLaLetraNormalYAl200_TieneZonaTactilDe44()
        {
            Montar(); var e = Abrir(); Disponer();
            Assert.GreaterOrEqual(e.Cerrar.worldBound.width, 43.9f); Assert.GreaterOrEqual(e.Cerrar.worldBound.height, 43.9f);
            EscalaFuente.Forzada = () => 2f; EscalaFuente.Aplicar(raiz, 2f); Disponer();
            Assert.GreaterOrEqual(e.Cerrar.worldBound.width, 43.9f); Assert.GreaterOrEqual(e.Cerrar.worldBound.height, 43.9f);
        }

        [Test] public void Fuente200_BotonesDeLasHoras_ConZonaTactil()
        {
            Montar(); EscalaFuente.Forzada = () => 2f;
            var c = NuevoConcepto(); var v = NuevaVariante(c);
            EscalaFuente.Aplicar(raiz, 2f); Disponer();
            Assert.GreaterOrEqual(v.Desde.Menos.worldBound.width, 47.5f); Assert.GreaterOrEqual(v.Desde.Mas.worldBound.height, 47.5f);
            Assert.LessOrEqual(v.Desde.worldBound.yMax, v.Hasta.worldBound.yMin + 40f);
            Assert.GreaterOrEqual(v.Guardar.worldBound.height, 47.5f);
        }
    }
}
