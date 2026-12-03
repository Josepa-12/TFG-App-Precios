using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Las tres pestañas del panel de un local verificado.</summary>
    public enum PestanaPanel { Precios, Avisos, Ofertas }

    /// <summary>
    /// «Mi negocio» (historia 8.5, FR47, UX-DR16; maqueta B de tres pestañas del 03/12/2026), encima del perfil de una cuenta de
    /// negocio: barra con «‹» y el título, un chip por local si hay más de uno (marca su estado), la cabecera del local (nombre,
    /// tipo y dirección, «Verificado» o «Pendiente de verificar») y, si está verificado, las pestañas «Precios», «Avisos N» y
    /// «Ofertas N». Sin verificar solo explica qué falta («Reenviar enlace»); sin local, «Dar de alta». Solo lee de
    /// <see cref="ServicioPanelNegocio"/> y avisa de lo que se pulsa; la pone, la sigue y la quita PantallaMapa. Nada se anima.
    /// </summary>
    public class PantallaPanelNegocio : VisualElement
    {
        public const string ClaseSeleccionada = "panel__pestana--elegida";
        public const string ClaseGrande = "panel--grande";

        readonly ServicioPanelNegocio servicio;
        readonly Func<bool> altaDisponible;
        readonly Func<bool> puedeEscribir;
        readonly Func<string, string> textos;
        readonly Dictionary<PestanaPanel, (VisualElement caja, Label texto)> pestanas = new Dictionary<PestanaPanel, (VisualElement, Label)>();
        string ultimoLocal;
        Action accionReintentar;

        public PestanaPanel Pestana { get; private set; } = PestanaPanel.Precios;

        public VisualElement PaginaPanel { get; }
        public VisualElement BotonAtras { get; }
        public Label Titulo { get; }
        /// <summary>Una chip por local (solo si hay más de uno).</summary>
        public VisualElement Chips { get; }
        public ScrollView Contenido { get; }

        /// <summary>El local que se ve; null sin ninguno.</summary>
        public string LugarId => servicio.Elegido;

        public readonly List<(VisualElement chip, string lugarId, string anuncio)> FilasChips = new List<(VisualElement, string, string)>();
        public Label Nombre { get; private set; }
        public Label Detalle { get; private set; }
        public Label Estado { get; private set; }
        public Label Explicacion { get; private set; }
        /// <summary>Texto de «cargando», de error o de «sin local» (título); null si no hay.</summary>
        public Label Aviso { get; private set; }
        public Label AvisoDetalle { get; private set; }
        public VisualElement Pestanas { get; private set; }
        public Button EditarPrecios { get; private set; }
        public Button PublicarOferta { get; private set; }
        public Button Reenviar { get; private set; }
        public Button Alta { get; private set; }
        public Button Reintentar { get; private set; }
        /// <summary>Texto de «vacío» de la pestaña (o de «sin precios»); null si no está vacía.</summary>
        public Label Vacio { get; private set; }
        public readonly List<(VisualElement fila, FilaPrecioPanel datos, string estado, string anuncio)> FilasPrecios =
            new List<(VisualElement, FilaPrecioPanel, string, string)>();
        public readonly List<(VisualElement titulo, string texto)> TitulosAvisos = new List<(VisualElement, string)>();
        public readonly List<(VisualElement fila, string anuncio)> FilasAvisos = new List<(VisualElement, string)>();
        public readonly List<(VisualElement tarjeta, string anuncio, Button borrar, string ofertaId, string anuncioBorrar)> FilasOfertas =
            new List<(VisualElement, string, Button, string, string)>();

        /// <summary>Atrás (o «‹»): se vuelve al perfil.</summary>
        public event Action Volver;
        /// <summary>«Editar precios»: el id del local.</summary>
        public event Action<string> PedirEditarPrecios;
        /// <summary>«Publicar oferta»: el id del local.</summary>
        public event Action<string> PedirPublicarOferta;
        /// <summary>«Reenviar enlace» de un local pendiente.</summary>
        public event Action PedirReenviar;
        /// <summary>«Dar de alta» (sin local).</summary>
        public event Action PedirAlta;
        /// <summary>«Borrar» una oferta: el id del local y el de la oferta.</summary>
        public event Action<string, string> PedirBorrarOferta;
        /// <summary>Se ha vuelto a dibujar (otro local, otra pestaña, datos nuevos): TalkBack redeclara los controles.</summary>
        public event Action Repintada;

        /// <param name="altaDisponible">Si «Dar de alta» tiene sentido (la cuenta aún puede dar de alta un local).</param>
        /// <param name="puedeEscribir">Si el dueño puede editar ahora (sesión de negocio y sin borrar la cuenta).</param>
        public PantallaPanelNegocio(ServicioPanelNegocio servicio, Func<bool> altaDisponible = null, Func<bool> puedeEscribir = null,
            Func<string, string> textos = null)
        {
            this.servicio = servicio ?? throw new ArgumentNullException(nameof(servicio));
            this.altaDisponible = altaDisponible ?? (() => true);
            this.puedeEscribir = puedeEscribir ?? (() => true);
            this.textos = textos ?? (c => Textos.T(c));
            name = "panel-negocio";
            AddToClassList("perfil"); // opaca y a pantalla completa, como el perfil, la tienda y la actividad
            AddToClassList("panel");
            pickingMode = PickingMode.Position;
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            PaginaPanel = Nuevo(this, "panel-pagina", "perfil__pagina");
            var barra = Nuevo(PaginaPanel, "panel-cabecera", "perfil__barra");
            BotonAtras = new VisualElement { name = "panel-atras", focusable = true, pickingMode = PickingMode.Position };
            BotonAtras.AddToClassList("bienvenida__atras");
            BotonAtras.AddToClassList("perfil__atras");
            BotonAtras.Add(new IconoBienvenida(GlifoBienvenida.Atras));
            BotonAtras.AddManipulator(new Clickable(() => Atras()));
            BotonAtras.RegisterCallback<NavigationSubmitEvent>(_ => Atras());
            barra.Add(BotonAtras);
            Titulo = Etiqueta(barra, "panel-titulo", "perfil__titulo", "t-title", this.textos(ClavesTexto.PanelTitulo));

            Chips = Nuevo(PaginaPanel, "panel-chips", "panel__chips");
            Chips.pickingMode = PickingMode.Position;

            Contenido = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "panel-contenido",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Contenido.AddToClassList("perfil__contenido");
            PaginaPanel.Add(Contenido);

            this.servicio.Cambiado += Actualizar;
            Actualizar();
        }

        /// <summary>Deja de escuchar al servicio (al quitarla).</summary>
        public void Olvidar() => servicio.Cambiado -= Actualizar;

        static VisualElement Nuevo(VisualElement padre, string nombre, params string[] clases)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            foreach (var c in clases) e.AddToClassList(c);
            padre?.Add(e);
            return e;
        }

        static Label Etiqueta(VisualElement padre, string nombre, string clase, string tipografia, string texto)
        {
            var l = new Label(texto) { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            padre?.Add(l);
            return l;
        }

        Button Boton(VisualElement padre, string nombre, string texto, bool principal, Action accion)
        {
            var b = new Button(accion) { name = nombre, text = texto, focusable = true };
            b.AddToClassList("panel__boton");
            b.AddToClassList("t-label");
            if (principal) b.AddToClassList("panel__boton--principal");
            padre.Add(b);
            return b;
        }

        string F(string clave, params object[] args) => Textos.Formatear(textos(clave), args);

        // ───────────────────────── Textos ─────────────────────────

        /// <summary>«Declarado por ti», «Según 4 clientes», «Publicado en su web», «En revisión (3 puntos)» o «Sin precio».</summary>
        public string TextoEstado(FilaPrecioPanel f)
        {
            switch (f.Estado)
            {
                case EstadoPrecioPanel.Declarado: return textos(ClavesTexto.PanelPrecioDeclarado);
                case EstadoPrecioPanel.Clientes: return F(ClavesTexto.PanelPrecioClientes, f.Precio.Origen.NClientes.ToString(CultureInfo.InvariantCulture));
                case EstadoPrecioPanel.Web: return textos(ClavesTexto.PanelPrecioWeb);
                case EstadoPrecioPanel.EnRevision:
                    return Math.Abs(f.Puntos - 1) < 0.05 ? textos(ClavesTexto.PanelPrecioRevisionUno)
                        : F(ClavesTexto.PanelPrecioRevision, ReglaPanelNegocio.TextoPuntos(f.Puntos));
                default: return textos(ClavesTexto.PanelPrecioSin);
            }
        }

        /// <summary>El precio como en la ficha («1,80 €», «desde 40 €», «Consultar»); «—» sin precio.</summary>
        public string TextoPrecio(FilaPrecioPanel f) =>
            f.Estado == EstadoPrecioPanel.SinPrecio ? "—" : FilaConcepto.TextoPrecio(f.Precio, textos);

        /// <summary>«hoy», «ayer», «hace 2 días», «hace 1 mes» o «hace 3 meses».</summary>
        public string Cuando(DateTime creado)
        {
            var (unidad, n) = ReglaPanelNegocio.Antiguedad(creado, servicio.Ahora);
            switch (unidad)
            {
                case UnidadAntiguedad.Hoy: return textos(ClavesTexto.PanelCuandoHoy);
                case UnidadAntiguedad.Ayer: return textos(ClavesTexto.PanelCuandoAyer);
                case UnidadAntiguedad.Dias: return F(ClavesTexto.PanelCuandoDias, n.ToString(CultureInfo.InvariantCulture));
                default: return n == 1 ? textos(ClavesTexto.PanelCuandoMes) : F(ClavesTexto.PanelCuandoMeses, n.ToString(CultureInfo.InvariantCulture));
            }
        }

        string TextoTipoAviso(TipoAviso t) => textos(t == TipoAviso.PrecioCambiado ? ClavesTexto.PanelAvisoPrecio
            : t == TipoAviso.NoSeOfrece ? ClavesTexto.PanelAvisoNoSeOfrece
            : t == TipoAviso.Cerrado ? ClavesTexto.PanelAvisoCerrado : ClavesTexto.PanelAvisoOferta);

        string TextoEstadoLocal(EstadoPropiedad? e) => textos(e == EstadoPropiedad.Verificada ? ClavesTexto.PanelLocalVerificado : ClavesTexto.PanelLocalPendiente);

        string Pestana_(PestanaPanel p)
        {
            string id = servicio.Elegido;
            switch (p)
            {
                case PestanaPanel.Precios: return textos(ClavesTexto.PanelPestanaPrecios);
                case PestanaPanel.Avisos:
                    { int n = servicio.NumeroAvisos(id); return n > 0 ? F(ClavesTexto.PanelPestanaN, textos(ClavesTexto.PanelPestanaAvisos), n) : textos(ClavesTexto.PanelPestanaAvisos); }
                default:
                    { int n = servicio.NumeroOfertas(id); return n > 0 ? F(ClavesTexto.PanelPestanaN, textos(ClavesTexto.PanelPestanaOfertas), n) : textos(ClavesTexto.PanelPestanaOfertas); }
            }
        }

        /// <summary>Lo que dice TalkBack de una pestaña («Avisos 3»).</summary>
        public string EtiquetaPestana(PestanaPanel p) => Pestana_(p);

        // ───────────────────────── Uso ─────────────────────────

        /// <summary>Elige otra pestaña (toque, «Intro» o doble toque de TalkBack).</summary>
        public void Elegir(PestanaPanel pestana)
        {
            if (Pestana == pestana) return;
            Pestana = pestana;
            Contenido.scrollOffset = Vector2.zero;
            Pintar();
        }

        /// <summary>Elige otro local (su chip).</summary>
        public void ElegirLocal(string lugarId)
        {
            if (lugarId == servicio.Elegido) return;
            servicio.Elegir(lugarId); // repinta por Cambiado
        }

        /// <summary>Atrás de Android o «‹»: se vuelve al perfil. Devuelve true (siempre lo gestiona).</summary>
        public bool Atras()
        {
            Volver?.Invoke();
            return true;
        }

        /// <summary>Vuelve a dibujar con lo que hay ahora.</summary>
        public void Actualizar() => Pintar();

        void Pintar()
        {
            if (servicio.Elegido != ultimoLocal)
            {
                ultimoLocal = servicio.Elegido;
                Pestana = PestanaPanel.Precios;
                Contenido.scrollOffset = Vector2.zero;
            }
            var desplazamiento = Contenido.scrollOffset; // un cambio de datos no manda al principio
            accionReintentar = null;
            EscalaFuente.Olvidar(Chips);
            EscalaFuente.Olvidar(Contenido);
            Chips.Clear(); Contenido.Clear();
            FilasChips.Clear(); FilasPrecios.Clear(); TitulosAvisos.Clear(); FilasAvisos.Clear(); FilasOfertas.Clear(); pestanas.Clear();
            Nombre = Detalle = Estado = Explicacion = Aviso = AvisoDetalle = Vacio = null;
            Pestanas = null; EditarPrecios = PublicarOferta = Reenviar = Alta = Reintentar = null;

            var locales = servicio.Locales;
            PintarChips(locales);
            string id = servicio.Elegido;
            if (!servicio.Leido && !servicio.FalloLocales) PonerAviso(ClavesTexto.PanelCargando, null);
            else if (servicio.FalloLocales) PintarError();
            else if (locales.Count == 0 || id == null) PintarSinLocal();
            else
            {
                var local = locales.FirstOrDefault(l => l.Id == id);
                if (local == null) PintarSinLocal();
                else if (local.Estado == null) { if (servicio.Fallo(id)) PintarError(); else PonerAviso(ClavesTexto.PanelCargando, null); }
                else PintarLocal(local);
            }
            // Con la fuente grande lo que sale después se dispone entonces
            this.Query<TextElement>().ForEach(t => t.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema)));
            if (desplazamiento != Vector2.zero)
            {
                Contenido.scrollOffset = desplazamiento;
                Contenido.schedule.Execute(() => Contenido.scrollOffset = desplazamiento);
            }
            Repintada?.Invoke();
        }

        void PintarChips(IReadOnlyList<LocalPanel> locales)
        {
            Chips.style.display = locales.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (locales.Count <= 1) return;
            foreach (var l in locales)
            {
                var local = l;
                var chip = new VisualElement { name = "panel-chip-" + local.Id, focusable = true, pickingMode = PickingMode.Position };
                chip.AddToClassList("panel__chip");
                chip.EnableInClassList("panel__chip--elegido", local.Id == servicio.Elegido);
                var punto = Nuevo(chip, null, "panel__chip-punto");
                punto.AddToClassList(local.Estado == EstadoPropiedad.Verificada ? "panel__chip-punto--verificado"
                    : local.Estado == EstadoPropiedad.Pendiente ? "panel__chip-punto--pendiente" : "panel__chip-punto--desconocido");
                Etiqueta(chip, null, "panel__chip-texto", "t-label", local.Nombre);
                chip.AddManipulator(new Clickable(() => ElegirLocal(local.Id)));
                chip.RegisterCallback<NavigationSubmitEvent>(_ => ElegirLocal(local.Id));
                Chips.Add(chip);
                FilasChips.Add((chip, local.Id, local.Estado == null ? local.Nombre : local.Nombre + ", " + TextoEstadoLocal(local.Estado)));
            }
        }

        void PonerAviso(string clave, string detalle)
        {
            Aviso = Etiqueta(Contenido, "panel-aviso", "panel__aviso", "t-title", textos(clave));
            if (detalle != null) AvisoDetalle = Etiqueta(Contenido, "panel-aviso-detalle", "panel__aviso-detalle", "t-body", detalle);
        }

        void PintarError()
        {
            PonerAviso(ClavesTexto.PanelError, null);
            PonerReintentar(() => _ = servicio.Leer());
        }

        void PonerReintentar(Action accion)
        {
            accionReintentar = accion;
            Reintentar = Boton(Contenido, "panel-reintentar", textos(ClavesTexto.PanelReintentar), false, () => accionReintentar?.Invoke());
        }

        /// <summary>Mientras la lectura no esté cargada: «Cargando…» o el error con «Reintentar»; true si se ha puesto uno.</summary>
        bool PintarLectura(EstadoLectura estado, Action reintentar)
        {
            if (estado == EstadoLectura.Cargada) return false;
            if (estado == EstadoLectura.Fallida)
            {
                PonerAviso(ClavesTexto.PanelError, null);
                PonerReintentar(reintentar);
            }
            else PonerAviso(ClavesTexto.PanelCargando, null);
            return true;
        }

        void PintarSinLocal()
        {
            PonerAviso(ClavesTexto.PanelSinLocalTitulo, textos(ClavesTexto.PanelSinLocalDetalle));
            if (altaDisponible())
                Alta = Boton(Contenido, "panel-alta", textos(ClavesTexto.PanelAlta), true, () => PedirAlta?.Invoke());
        }

        void PintarLocal(LocalPanel local)
        {
            var lugar = servicio.LugarDe(local.Id);
            Nombre = Etiqueta(Contenido, "panel-nombre", "panel__nombre", "t-title", local.Nombre);
            var partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(lugar?.Tipo)) partes.Add(lugar.Tipo);
            if (!string.IsNullOrWhiteSpace(lugar?.Direccion)) partes.Add(lugar.Direccion);
            Detalle = Etiqueta(Contenido, "panel-detalle", "panel__detalle", "t-meta", string.Join(" · ", partes));
            if (partes.Count == 0) Detalle.style.display = DisplayStyle.None;
            bool verificado = local.Estado == EstadoPropiedad.Verificada;
            Estado = Etiqueta(Contenido, "panel-estado", "panel__estado", "t-caption", textos(verificado ? ClavesTexto.PanelVerificado : ClavesTexto.PanelPendiente));
            Estado.AddToClassList(verificado ? "panel__estado--verificado" : "panel__estado--pendiente");

            if (!verificado)
            {
                Explicacion = Etiqueta(Contenido, "panel-explicacion", "panel__explicacion", "t-body", textos(ClavesTexto.PanelExplicacion));
                Reenviar = Boton(Contenido, "panel-reenviar", textos(ClavesTexto.PanelReenviar), false, () => PedirReenviar?.Invoke());
                return;
            }

            Pestanas = Nuevo(Contenido, "panel-pestanas", "panel__pestanas");
            Pestanas.pickingMode = PickingMode.Position;
            foreach (var p in new[] { PestanaPanel.Precios, PestanaPanel.Avisos, PestanaPanel.Ofertas })
            {
                var pestana = p;
                var caja = new VisualElement { name = "panel-pestana-" + p.ToString().ToLowerInvariant(), focusable = true, pickingMode = PickingMode.Position };
                caja.AddToClassList("panel__pestana");
                caja.EnableInClassList(ClaseSeleccionada, p == Pestana);
                var texto = Etiqueta(caja, caja.name + "-texto", "panel__pestana-texto", "t-label", Pestana_(p));
                caja.AddManipulator(new Clickable(() => Elegir(pestana)));
                caja.RegisterCallback<NavigationSubmitEvent>(_ => Elegir(pestana));
                Pestanas.Add(caja);
                pestanas[p] = (caja, texto);
            }
            switch (Pestana)
            {
                case PestanaPanel.Precios: PintarPrecios(local.Id); break;
                case PestanaPanel.Avisos: PintarAvisos(local.Id); break;
                default: PintarOfertas(local.Id); break;
            }
        }

        void PintarPrecios(string id)
        {
            var filas = servicio.Precios(id);
            if (PintarLectura(servicio.LecturaPrecios(id), () => servicio.ReintentarPrecios(id))) filas = Array.Empty<FilaPrecioPanel>();
            else if (filas.Count == 0) Vacio = Etiqueta(Contenido, "panel-vacio", "panel__vacio", "t-body", textos(ClavesTexto.PanelPreciosVacio));
            foreach (var f in filas)
            {
                var fila = Nuevo(Contenido, "panel-precio-" + f.ConceptoId, "panel__fila");
                fila.focusable = true;
                var izq = Nuevo(fila, null, "panel__texto");
                Etiqueta(izq, null, "panel__concepto", "t-label", f.Nombre);
                var linea = Nuevo(izq, null, "panel__estado-linea");
                var punto = Nuevo(linea, null, "ficha__frescura-punto");
                string frescura = null;
                if (f.Estado == EstadoPrecioPanel.EnRevision) punto.AddToClassList("panel__punto--revision");
                else if (f.Precio.Frescura.HasValue)
                {
                    punto.AddToClassList(FilaConcepto.ClaseFrescura(f.Precio.Frescura.Value.Estado));
                    frescura = textos(FilaConcepto.ClaveFrescura(f.Precio.Frescura.Value.Estado));
                }
                else punto.style.display = DisplayStyle.None;
                string estado = TextoEstado(f);
                var lbl = Etiqueta(linea, null, "panel__estado-texto", "t-caption", estado);
                if (f.Estado == EstadoPrecioPanel.EnRevision) lbl.AddToClassList("panel__estado-texto--revision");
                string precio = TextoPrecio(f);
                var der = Nuevo(fila, null, "panel__derecha");
                Etiqueta(der, null, "panel__precio", f.Estado == EstadoPrecioPanel.SinPrecio ? "t-label" : "t-price", precio);
                string unidad = f.Estado != EstadoPrecioPanel.SinPrecio && f.Precio.TienePrecio && !string.IsNullOrWhiteSpace(f.Unidad)
                    && !string.Equals(f.Unidad.Trim(), "servicio", StringComparison.OrdinalIgnoreCase) ? f.Unidad.Trim() : null;
                if (unidad != null) Etiqueta(der, null, "panel__unidad", "t-caption", F(ClavesTexto.FichaUnidad, unidad));
                var partes = new List<string> { f.Nombre, unidad == null ? precio : F(ClavesTexto.FichaAnuncioUnidad, precio, unidad), estado };
                if (frescura != null) partes.Add(frescura);
                FilasPrecios.Add((fila, f, estado, string.Join(", ", partes)));
            }
            if (puedeEscribir())
            {
                string lugarId = id;
                EditarPrecios = Boton(Contenido, "panel-editar-precios", textos(ClavesTexto.PreciosEditar), true, () => PedirEditarPrecios?.Invoke(lugarId));
            }
        }

        void PintarAvisos(string id)
        {
            var grupos = servicio.Avisos(id);
            if (grupos.Count == 0) { Vacio = Etiqueta(Contenido, "panel-vacio", "panel__vacio", "t-body", textos(ClavesTexto.PanelAvisosVacio)); return; }
            var ofertas = servicio.Ofertas(id);
            foreach (var g in grupos)
            {
                string nombre = g.EsDelNegocio ? textos(ClavesTexto.PanelAvisosNegocio)
                    : g.EsDeOferta ? (ofertas.FirstOrDefault(o => ReglaOferta.ConceptoAviso(o.Oferta.Id) == g.ConceptoId)?.Oferta.Texto ?? textos(ClavesTexto.PanelAvisosOferta))
                    : g.Nombre;
                var titulo = Etiqueta(Contenido, "panel-aviso-" + g.ConceptoId, "panel__grupo", "t-label", nombre);
                TitulosAvisos.Add((titulo, nombre));
                foreach (var a in g.Avisos)
                {
                    string linea = F(ClavesTexto.PanelAvisoLinea, TextoTipoAviso(a.Tipo), Cuando(a.Creado));
                    var fila = Etiqueta(Contenido, null, "panel__aviso-fila", "t-body", linea);
                    fila.focusable = true;
                    FilasAvisos.Add((fila, nombre + ", " + linea));
                }
            }
        }

        void PintarOfertas(string id)
        {
            var lista = servicio.Ofertas(id);
            if (PintarLectura(servicio.LecturaOfertas(id), () => servicio.ReintentarOfertas(id))) lista = Array.Empty<OfertaPanel>();
            else if (lista.Count == 0) Vacio = Etiqueta(Contenido, "panel-vacio", "panel__vacio", "t-body", textos(ClavesTexto.OfertaEditorSinOfertas));
            foreach (var o in lista)
            {
                var oferta = o.Oferta;
                var tarjeta = Nuevo(Contenido, "panel-oferta-" + oferta.Id, "panel__fila");
                tarjeta.focusable = true;
                tarjeta.EnableInClassList("panel__fila--apagada", !o.Vigente);
                var texto = Nuevo(tarjeta, null, "panel__texto");
                Etiqueta(texto, null, "panel__concepto", "t-label", oferta.Texto);
                string fin = BloqueOfertas.Fecha(ReglaOferta.UltimoDia(oferta));
                string detalle = o.Vigente
                    ? (oferta.PrecioCent.HasValue ? F(ClavesTexto.OfertaPrecio, FormatoPrecio.Euros(oferta.PrecioCent.Value)) + " · " : "") + F(ClavesTexto.OfertaHasta, fin)
                    : o.Caducada ? F(ClavesTexto.PanelOfertaCaducada, fin) : textos(ClavesTexto.PanelOfertaRetirada);
                Etiqueta(texto, null, "panel__detalle-oferta", "t-meta", detalle);
                string lugarId = id, ofertaId = oferta.Id;
                Button borrar = null;
                if (puedeEscribir())
                {
                    borrar = new Button(() => PedirBorrarOferta?.Invoke(lugarId, ofertaId)) { name = "panel-borrar-" + oferta.Id, text = textos(ClavesTexto.OfertaEditorBorrar), focusable = true };
                    borrar.AddToClassList("panel__borrar");
                    borrar.AddToClassList("t-label");
                    tarjeta.Add(borrar);
                }
                FilasOfertas.Add((tarjeta, oferta.Texto + ", " + detalle, borrar, oferta.Id, F(ClavesTexto.PanelOfertaBorrarAnuncio, oferta.Texto)));
            }
            if (puedeEscribir())
            {
                string lugarId = id;
                PublicarOferta = Boton(Contenido, "panel-publicar-oferta", textos(ClavesTexto.PanelOfertaPublicar), true, () => PedirPublicarOferta?.Invoke(lugarId));
            }
        }

        // ───────────────────────── TalkBack ─────────────────────────

        /// <summary>Lo que recorre TalkBack, en orden: título, chips, cabecera del local, pestañas, lo de la pestaña y «‹».</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            yield return Control(Titulo, () => Titulo.text, null, rol: AccessibilityRole.Header);
            foreach (var c in FilasChips)
            {
                var chip = c;
                yield return Control(chip.chip, () => chip.anuncio, () => ElegirLocal(chip.lugarId), seleccionado: () => chip.lugarId == servicio.Elegido);
            }
            if (Aviso != null) { var a = Aviso; yield return Control(a, () => a.text, null, rol: AccessibilityRole.Header); }
            if (AvisoDetalle != null) { var d = AvisoDetalle; yield return Control(d, () => d.text, null); }
            if (Nombre != null)
            {
                var n = Nombre; var det = Detalle; var est = Estado;
                yield return Control(n, () => n.text + (det.style.display == DisplayStyle.None ? "" : ", " + det.text) + ", " + est.text, null, rol: AccessibilityRole.Header);
            }
            if (Explicacion != null) { var x = Explicacion; yield return Control(x, () => x.text, null); }
            if (Pestanas != null)
                foreach (var par in pestanas)
                {
                    var p = par.Key;
                    yield return Control(par.Value.caja, () => EtiquetaPestana(p), () => Elegir(p), seleccionado: () => Pestana == p, rol: AccessibilityRole.TabButton);
                }
            if (Vacio != null) { var v = Vacio; yield return Control(v, () => v.text, null); }
            foreach (var f in FilasPrecios) { var fila = f; yield return Control(fila.fila, () => fila.anuncio, null); }
            foreach (var t in TitulosAvisos) { var titulo = t; yield return Control(titulo.titulo, () => titulo.texto, null, rol: AccessibilityRole.Header); }
            foreach (var f in FilasAvisos) { var fila = f; yield return Control(fila.fila, () => fila.anuncio, null); }
            foreach (var f in FilasOfertas)
            {
                var fila = f;
                string lugarFila = servicio.Elegido; // el local de esta fila, no el que haya cuando se pulse
                yield return Control(fila.tarjeta, () => fila.anuncio, null);
                if (fila.borrar != null)
                    yield return Control(fila.borrar, () => fila.anuncioBorrar, () => PedirBorrarOferta?.Invoke(lugarFila, fila.ofertaId));
            }
            foreach (var b in new[] { EditarPrecios, PublicarOferta, Reenviar, Alta, Reintentar })
            {
                if (b == null) continue;
                var boton = b;
                yield return Control(boton, () => boton.text, () => { if (boton.enabledInHierarchy) Pulsar(boton); });
            }
            yield return Control(BotonAtras, () => textos(ClavesTexto.BienvenidaAtras), () => Atras());
        }

        /// <summary>«Borrar» de una oferta del local que se ve (también su doble toque con TalkBack).</summary>
        public void PulsarBorrar(string ofertaId) => PedirBorrarOferta?.Invoke(servicio.Elegido, ofertaId);

        /// <summary>Pulsa un botón del panel (también su doble toque con TalkBack).</summary>
        public void Pulsar(Button boton)
        {
            if (boton == EditarPrecios) PedirEditarPrecios?.Invoke(servicio.Elegido);
            else if (boton == PublicarOferta) PedirPublicarOferta?.Invoke(servicio.Elegido);
            else if (boton == Reenviar) PedirReenviar?.Invoke();
            else if (boton == Alta) PedirAlta?.Invoke();
            else if (boton == Reintentar) accionReintentar?.Invoke();
        }

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta, Action accion, Func<bool> seleccionado = null,
            AccessibilityRole? rol = null) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Accion = accion, Visible = () => true, Seleccionado = seleccionado, Rol = rol };

        /// <summary>Deja a la vista ese elemento de la página (foco de TalkBack).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            if (elemento != null && Contenido.panel != null && Contenido.contentContainer.Contains(elemento)) Contenido.ScrollTo(elemento);
        }

        /// <summary>Con el texto del sistema grande (≥ 140 %), las pestañas una debajo de otra: ninguna palabra se parte.</summary>
        public void PonerEscala(float escala) => EnableInClassList(ClaseGrande, escala >= PantallaBienvenida.EscalaGrande);

        /// <summary>Vuelve a dibujar los iconos (su color llega con el estilo del tema).</summary>
        public void Repintar() => this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa).</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            PaginaPanel.style.paddingTop = Mathf.Max(0f, arriba);
            PaginaPanel.style.paddingLeft = Mathf.Max(0f, izquierda);
            PaginaPanel.style.paddingRight = Mathf.Max(0f, derecha);
            PaginaPanel.style.paddingBottom = Mathf.Max(0f, abajo);
        }
    }
}
