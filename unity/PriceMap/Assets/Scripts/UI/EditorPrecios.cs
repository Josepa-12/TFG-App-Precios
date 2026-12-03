using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public enum PasoEditor { Lista, Concepto, Variante, Oferta }

    /// <summary>Un concepto de la lista del editor (historia 8.3): su id, su nombre y lo que se sabe de su precio.</summary>
    public sealed class ItemEditor
    {
        public string Id { get; }
        public string Nombre { get; }
        /// <summary>«Web · 10 €», «Declarado por ti · 35 €» o «Sin precio».</summary>
        public string Estado { get; }
        /// <summary>El negocio ya declaró este concepto.</summary>
        public bool Declarado { get; }
        public ItemEditor(string id, string nombre, string estado, bool declarado) { Id = id; Nombre = nombre; Estado = estado; Declarado = declarado; }
    }

    /// <summary>Una oferta publicada, en la sección «Ofertas» del editor (historia 8.4): su id, su texto y «Por 9,90 € · Hasta el 30/11».</summary>
    public sealed class ItemOferta
    {
        public string Id { get; }
        public string Texto { get; }
        public string Detalle { get; }
        public ItemOferta(string id, string texto, string detalle) { Id = id; Texto = texto; Detalle = detalle; }
    }

    /// <summary>
    /// Hoja «Mis precios» del dueño de un local verificado (historia 8.3): la lista de conceptos del local, el formulario de un
    /// concepto y el de una variante, uno cada vez, más el diálogo de borrar. Solo presenta; las operaciones son de la pantalla.
    /// </summary>
    public sealed class EditorPrecios : VisualElement
    {
        public Lugar Lugar { get; }
        public Label Titulo { get; }
        public Label Subtitulo { get; }
        public Button Cerrar { get; }
        public ScrollView Lista { get; }
        public PasoEditor Paso { get; private set; } = PasoEditor.Lista;
        internal EditorConcepto Concepto { get; private set; }
        internal EditorVariante Variante { get; private set; }
        internal EditorOferta Oferta { get; private set; }
        /// <summary>«+ Nueva oferta» (historia 8.4); null si la sección no se ve o aún no hay ofertas leídas.</summary>
        public Button NuevaOferta { get; private set; }
        /// <summary>Texto «Cargando ofertas…» o aviso de lectura fallida de la sección «Ofertas» (null con ellas cargadas).</summary>
        public Label EstadoOfertas { get; private set; }
        public Label SeccionOfertas { get; private set; }
        public readonly List<Button> BotonesBorrarOferta = new List<Button>();
        public VisualElement Dialogo { get; private set; }
        public Button DialogoConfirmar { get; private set; }
        public Button DialogoCancelar { get; private set; }
        public Label DialogoTitulo { get; private set; }
        public Label DialogoTexto { get; private set; }
        public Button Anadir { get; private set; }
        /// <summary>«Reintentar» de la lista cuando falló la lectura de lo declarado (null si no hace falta).</summary>
        public Button Reintentar { get; private set; }
        /// <summary>El texto «Cargando…» o el aviso de lectura fallida (null con lo declarado ya cargado).</summary>
        public Label EstadoLectura { get; private set; }
        public readonly List<Button> BotonesConcepto = new List<Button>();
        public bool Ocupada { get; private set; }
        /// <summary>Cambió lo que se ve (para que TalkBack rehaga su recorrido).</summary>
        public event Action Cambiado;
        readonly VisualElement hoja;
        readonly List<VisualElement> elementosOfertas = new List<VisualElement>();

        public EditorPrecios(Lugar lugar, Action atras)
        {
            Lugar = lugar ?? throw new ArgumentNullException(nameof(lugar));
            name = "editor-precios"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this && !Ocupada && Dialogo == null) atras(); });
            hoja = new VisualElement(); hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("alta-hoja"); hoja.AddToClassList("editor-hoja"); Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            var textos = new VisualElement(); textos.AddToClassList("editor-cabecera-textos"); cabecera.Add(textos);
            Titulo = HojaPregunta.Texto("", "t-title"); Titulo.name = "editor-titulo"; textos.Add(Titulo);
            Subtitulo = HojaPregunta.Texto("", "t-meta"); Subtitulo.name = "editor-subtitulo"; textos.Add(Subtitulo);
            Action cerrar = () => { if (!Ocupada && Dialogo == null) atras(); };
            Cerrar = new Button(cerrar) { name = "editor-cerrar", text = "✕" };
            CamposEditor.Registrar(Cerrar, cerrar);
            Cerrar.AddToClassList("pregunta-boton"); Cerrar.AddToClassList("pregunta-secundario"); Cerrar.AddToClassList("alta-cerrar"); Cerrar.AddToClassList("t-label");
            cabecera.Add(Cerrar);
            Lista = new ScrollView { name = "editor-lista" }; Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
        }

        /// <summary>Lo que lee TalkBack en el botón de cerrar o volver, según el paso.</summary>
        public string EtiquetaCerrar => Textos.T(Paso == PasoEditor.Lista ? ClavesTexto.EditorCerrar : ClavesTexto.EditorVolver);

        public void PonerOcupada(bool valor)
        {
            Ocupada = valor;
            Lista.SetEnabled(!valor);
            Cerrar.SetEnabled(!valor);
        }

        void Cambia() => Cambiado?.Invoke();

        void Vaciar()
        {
            BotonesConcepto.Clear(); Anadir = null; Reintentar = null; EstadoLectura = null;
            BotonesBorrarOferta.Clear(); NuevaOferta = null; EstadoOfertas = null; SeccionOfertas = null;
            if (Concepto != null) Concepto.Cambiado -= Cambia;
            if (Oferta != null) Oferta.Cambiado -= Cambia;
            elementosOfertas.Clear();
            Lista.Clear();
        }

        /// <summary>La lista de conceptos del local, con «Declarar mi precio» o «Editar» en cada uno y «Añadir concepto» al final.</summary>
        public void MostrarLista(IReadOnlyList<ItemEditor> items, Action<ItemEditor> elegir, Action nuevo,
            Aplicacion.EstadoLectura lectura = Aplicacion.EstadoLectura.Cargada, Action reintentar = null)
        {
            Vaciar(); Concepto = null; Variante = null; Oferta = null; Paso = PasoEditor.Lista;
            Titulo.text = Textos.T(ClavesTexto.EditorTitulo); Subtitulo.text = Lugar.Nombre;
            // Sin lo declarado leído no se sabe qué hay: nada de lista vacía ni de declarar (se pisaría sin saberlo)
            if (lectura != Aplicacion.EstadoLectura.Cargada)
            {
                bool fallo = lectura == Aplicacion.EstadoLectura.Fallida;
                EstadoLectura = HojaPregunta.Texto(Textos.T(fallo ? ClavesTexto.EditorNoCargado : ClavesTexto.EditorCargando), "t-body");
                EstadoLectura.name = "editor-lectura"; Lista.Add(EstadoLectura);
                if (fallo) { Reintentar = CamposEditor.Boton(ClavesTexto.EditorReintentar, () => reintentar?.Invoke(), nombre: "editor-reintentar"); Lista.Add(Reintentar); }
                Cambia();
                return;
            }
            if (items.Count == 0) Lista.Add(HojaPregunta.Texto(Textos.T(ClavesTexto.EditorSinConceptos), "t-body"));
            foreach (var item in items)
            {
                var fila = new VisualElement(); fila.AddToClassList("editor-fila"); Lista.Add(fila);
                var izquierda = new VisualElement(); izquierda.AddToClassList("editor-fila__texto"); fila.Add(izquierda);
                izquierda.Add(HojaPregunta.Texto(item.Nombre, "t-body"));
                izquierda.Add(HojaPregunta.Texto(item.Estado, "t-meta"));
                var capturado = item;
                var b = CamposEditor.Boton(item.Declarado ? ClavesTexto.EditorEditar : ClavesTexto.EditorDeclarar, () => elegir(capturado),
                    nombre: "editor-concepto-" + item.Id);
                b.userData = item.Nombre; // TalkBack lee «Declarar mi precio, Corte de pelo»
                b.AddToClassList("editor-mini"); if (item.Declarado) b.AddToClassList("editor-mini--hecho");
                fila.Add(b); BotonesConcepto.Add(b);
            }
            Anadir = CamposEditor.Boton(ClavesTexto.EditorAnadir, nuevo, nombre: "editor-anadir"); Lista.Add(Anadir);
            Lista.scrollOffset = UnityEngine.Vector2.zero;
            Cambia();
        }

        internal void MostrarConcepto(EditorConcepto concepto, string subtitulo)
        {
            Vaciar(); Variante = null; Oferta = null; Concepto = concepto; Paso = PasoEditor.Concepto;
            Titulo.text = string.IsNullOrWhiteSpace(concepto.Borrador.Nombre) ? Textos.T(ClavesTexto.EditorConceptoNuevo) : concepto.Borrador.Nombre;
            Subtitulo.text = subtitulo;
            concepto.Cambiado += Cambia;
            Lista.Add(concepto); Lista.scrollOffset = UnityEngine.Vector2.zero;
            Cambia();
        }

        internal void MostrarVariante(EditorVariante variante)
        {
            Vaciar(); Oferta = null; Variante = variante; Paso = PasoEditor.Variante;
            Titulo.text = Textos.T(variante.Original == null ? ClavesTexto.EditorVarianteNueva : ClavesTexto.EditorVarianteTitulo);
            Subtitulo.text = Concepto?.Borrador.Nombre ?? "";
            Lista.Add(variante); Lista.scrollOffset = UnityEngine.Vector2.zero;
            Cambia();
        }

        /// <summary>
        /// Historia 8.4: la sección «Ofertas» al final de la lista de conceptos: cada oferta con «Borrar» y «+ Nueva oferta».
        /// Hay que llamarlo tras <see cref="MostrarLista"/>; no hace nada si la lista no se ve (sin lo declarado leído).
        /// </summary>
        public void MostrarOfertas(IReadOnlyList<ItemOferta> items, Action<ItemOferta> borrar, Action nueva,
            Aplicacion.EstadoLectura lectura, Action reintentar)
        {
            if (Paso != PasoEditor.Lista || Anadir == null) return;
            foreach (var e in elementosOfertas) e.RemoveFromHierarchy();
            elementosOfertas.Clear(); BotonesBorrarOferta.Clear(); NuevaOferta = null; EstadoOfertas = null;
            SeccionOfertas = CamposEditor.Etiqueta(ClavesTexto.OfertaEditorSeccion); SeccionOfertas.name = "editor-ofertas";
            SeccionOfertas.AddToClassList("editor-seccion");
            Lista.Add(SeccionOfertas); elementosOfertas.Add(SeccionOfertas);
            if (lectura != Aplicacion.EstadoLectura.Cargada)
            {
                bool fallo = lectura == Aplicacion.EstadoLectura.Fallida;
                EstadoOfertas = HojaPregunta.Texto(Textos.T(fallo ? ClavesTexto.OfertaEditorNoCargado : ClavesTexto.OfertaEditorCargando), "t-body");
                EstadoOfertas.name = "editor-ofertas-lectura"; Lista.Add(EstadoOfertas); elementosOfertas.Add(EstadoOfertas);
                if (fallo) { var r = CamposEditor.Boton(ClavesTexto.EditorReintentar, () => reintentar?.Invoke(), nombre: "editor-ofertas-reintentar"); Lista.Add(r); elementosOfertas.Add(r); }
                Cambia();
                return;
            }
            if (items.Count == 0)
            {
                EstadoOfertas = HojaPregunta.Texto(Textos.T(ClavesTexto.OfertaEditorSinOfertas), "t-body"); EstadoOfertas.name = "editor-ofertas-vacia";
                Lista.Add(EstadoOfertas); elementosOfertas.Add(EstadoOfertas);
            }
            foreach (var item in items)
            {
                var fila = new VisualElement { name = "editor-oferta-" + item.Id }; fila.AddToClassList("editor-fila"); Lista.Add(fila); elementosOfertas.Add(fila);
                var izquierda = new VisualElement(); izquierda.AddToClassList("editor-fila__texto"); fila.Add(izquierda);
                izquierda.Add(HojaPregunta.Texto(item.Texto, "t-body"));
                izquierda.Add(HojaPregunta.Texto(item.Detalle, "t-meta"));
                var capturado = item;
                var b = CamposEditor.Boton(ClavesTexto.OfertaEditorBorrar, () => { if (!Ocupada) borrar(capturado); }, nombre: "editor-oferta-borrar-" + item.Id);
                b.userData = item.Texto; // TalkBack lee «Borrar, 2x1 en cañas»
                b.AddToClassList("editor-mini"); b.AddToClassList("editor-borrar");
                fila.Add(b); BotonesBorrarOferta.Add(b);
            }
            NuevaOferta = CamposEditor.Boton(ClavesTexto.OfertaEditorNueva, nueva, nombre: "editor-oferta-nueva"); Lista.Add(NuevaOferta); elementosOfertas.Add(NuevaOferta);
            Cambia();
        }

        internal void MostrarOferta(EditorOferta oferta)
        {
            Vaciar(); Variante = null; Concepto = null; Oferta = oferta; Paso = PasoEditor.Oferta;
            Titulo.text = Textos.T(ClavesTexto.OfertaEditorTitulo);
            Subtitulo.text = Lugar.Nombre;
            oferta.Cambiado += Cambia;
            Lista.Add(oferta); Lista.scrollOffset = UnityEngine.Vector2.zero;
            Cambia();
        }

        /// <summary>Vuelve del formulario de una variante al del concepto (que se conserva tal como estaba).</summary>
        internal void VolverAlConcepto(string subtitulo) => MostrarConcepto(Concepto, subtitulo);

        /// <summary>Diálogo «¿Borrar “Tinte”?» con Borrar y Cancelar, encima de la hoja.</summary>
        public void MostrarBorrar(string nombre, Action confirmar, Action cancelar)
        {
            QuitarDialogo();
            Dialogo = new VisualElement { name = "editor-dialogo" }; Dialogo.AddToClassList("editor-dialogo-velo");
            var tarjeta = new VisualElement(); tarjeta.AddToClassList("editor-dialogo"); Dialogo.Add(tarjeta);
            DialogoTitulo = HojaPregunta.Texto(Textos.T(ClavesTexto.EditorBorrarPregunta, nombre), "t-title"); tarjeta.Add(DialogoTitulo);
            DialogoTexto = HojaPregunta.Texto(Textos.T(ClavesTexto.EditorBorrarTexto), "t-body"); tarjeta.Add(DialogoTexto);
            DialogoConfirmar = CamposEditor.Boton(ClavesTexto.EditorBorrarConfirmar, () => { if (!Ocupada) confirmar(); }, true, "editor-dialogo-borrar");
            DialogoConfirmar.AddToClassList("editor-borrar");
            DialogoCancelar = CamposEditor.Boton(ClavesTexto.EditorCancelar, cancelar, false, "editor-dialogo-cancelar");
            tarjeta.Add(DialogoConfirmar); tarjeta.Add(DialogoCancelar);
            Add(Dialogo); Cambia();
        }

        public void QuitarDialogo()
        {
            if (Dialogo == null) return;
            Dialogo.RemoveFromHierarchy(); Dialogo = null;
            DialogoConfirmar = DialogoCancelar = null; DialogoTitulo = DialogoTexto = null;
            Cambia();
        }
    }
}
