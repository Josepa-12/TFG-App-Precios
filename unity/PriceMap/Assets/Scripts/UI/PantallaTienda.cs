using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Lo que se ve de la tienda: la tienda o, encima, la hoja de confirmar una compra.</summary>
    public enum VistaTienda { Tienda, Confirmar }

    /// <summary>
    /// La tienda de cosméticos (historia 5.1, parte 2; FR50; maqueta A del 02/12/2026), encima del perfil: barra con «‹»,
    /// «Tienda» y el saldo en una pastilla con su moneda; secciones «Tu posición» y «Línea de la ruta», cada una con una
    /// rejilla de dos por dos para posición y tres para ruta (vista previa, nombre, precio y estado). Comprar pide confirmación en
    /// una hoja; equipar, no. Todo sale de ServicioProgreso y se repinta con su Cambiado. La pone, la sigue y la quita
    /// PantallaMapa. Nada se anima.
    /// </summary>
    public class PantallaTienda : VisualElement
    {
        public const string ClaseGrande = "tienda--grande";
        public const string ClaseEquipada = "tienda__tarjeta--equipada";
        public const string ClasePrincipal = "tienda__boton--principal";
        public const string ClaseSecundario = "tienda__boton--secundario";
        public const string ClaseDesactivado = "tienda__boton--desactivado";

        readonly ServicioProgreso progreso;
        readonly Func<string, string> textos;
        readonly List<TarjetaCosmetico> tarjetas = new List<TarjetaCosmetico>();
        readonly Dictionary<TarjetaCosmetico, string> etiquetas = new Dictionary<TarjetaCosmetico, string>();
        string saldoVisto;

        public VistaTienda Vista { get; private set; }

        // ── Tienda ──
        public VisualElement PaginaTienda { get; }
        public VisualElement BotonAtras { get; }
        public Label Titulo { get; }
        /// <summary>La pastilla del saldo (moneda y número).</summary>
        public VisualElement Saldo { get; }
        public Label SaldoTexto { get; }
        public ScrollView Contenido { get; }
        public Label SeccionPosicion { get; }
        public Label SeccionRuta { get; }
        public IReadOnlyList<TarjetaCosmetico> Tarjetas => tarjetas;

        // ── Confirmar ──
        public VisualElement HojaConfirmar { get; }
        public VisualElement TarjetaConfirmar { get; }
        public VistaPreviaCosmetico VistaConfirmar { get; }
        public Label TituloConfirmar { get; }
        public Label ParaConfirmar { get; }
        public Button ConfirmarComprar { get; }
        public Button CancelarComprar { get; }
        /// <summary>El cosmético de la hoja; null sin ella.</summary>
        public string Elegido { get; private set; }
        /// <summary>El último cosmético cuya hoja se abrió (al cerrarla, el foco vuelve a su tarjeta).</summary>
        public string UltimoElegido { get; private set; }

        /// <summary>Atrás (o «‹») en la tienda: se vuelve al perfil.</summary>
        public event Action Volver;
        /// <summary>Ha cambiado Vista.</summary>
        public event Action VistaCambiada;
        /// <summary>Ha cambiado lo que TalkBack dice de ese elemento (una tarjeta, el saldo).</summary>
        public event Action<VisualElement> EtiquetaCambiada;

        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public PantallaTienda(ServicioProgreso progreso, Func<string, string> textos = null)
        {
            this.progreso = progreso ?? throw new ArgumentNullException(nameof(progreso));
            this.textos = textos ?? (c => Textos.T(c));
            name = "tienda";
            AddToClassList("perfil"); // opaca y a pantalla completa, como el perfil
            AddToClassList("tienda");
            pickingMode = PickingMode.Position;
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            // ── Tienda ──
            PaginaTienda = Nuevo(this, "tienda-pagina", "perfil__pagina");
            var barra = Nuevo(PaginaTienda, "tienda-pagina-cabecera", "perfil__barra");
            BotonAtras = new VisualElement { name = "tienda-atras", focusable = true, pickingMode = PickingMode.Position };
            BotonAtras.AddToClassList("bienvenida__atras");
            BotonAtras.AddToClassList("perfil__atras");
            BotonAtras.Add(new IconoBienvenida(GlifoBienvenida.Atras));
            BotonAtras.AddManipulator(new Clickable(() => Atras()));
            BotonAtras.RegisterCallback<NavigationSubmitEvent>(_ => Atras());
            barra.Add(BotonAtras);
            Titulo = Etiqueta(barra, "tienda-titulo", "perfil__titulo", "t-title", this.textos(ClavesTexto.TiendaTitulo));
            Saldo = Nuevo(barra, "tienda-saldo", "tienda__saldo");
            Nuevo(Saldo, "tienda-saldo-moneda", "tienda__moneda");
            SaldoTexto = Etiqueta(Saldo, "tienda-saldo-texto", "tienda__saldo-texto", "t-label", "");
            Contenido = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "tienda-contenido",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Contenido.AddToClassList("perfil__contenido");
            PaginaTienda.Add(Contenido);

            SeccionPosicion = Seccion(TipoCosmetico.Posicion, ClavesTexto.TiendaPosicion);
            SeccionRuta = Seccion(TipoCosmetico.Ruta, ClavesTexto.TiendaRuta);

            // ── Confirmar: hoja desde abajo sobre un velo (como «¿Cerrar sesión?») ──
            HojaConfirmar = Nuevo(this, "tienda-hoja", "perfil-hoja");
            HojaConfirmar.pickingMode = PickingMode.Position;
            TarjetaConfirmar = Nuevo(HojaConfirmar, "tienda-hoja-tarjeta", "perfil-hoja__tarjeta", "tienda-hoja__tarjeta");
            TarjetaConfirmar.pickingMode = PickingMode.Position;
            Nuevo(TarjetaConfirmar, "tienda-hoja-asa", "cuenta__asa");
            var textoHoja = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "tienda-hoja-texto",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            textoHoja.AddToClassList("perfil-hoja__texto");
            TarjetaConfirmar.Add(textoHoja);
            VistaConfirmar = new VistaPreviaCosmetico(CatalogoCosmeticos.Todos[0]) { name = "tienda-hoja-vista" };
            VistaConfirmar.AddToClassList("tienda-hoja__vista");
            textoHoja.Add(VistaConfirmar);
            TituloConfirmar = Etiqueta(textoHoja, "tienda-hoja-titulo", "perfil-hoja__titulo", "t-title", "");
            TituloConfirmar.AddToClassList("tienda-hoja__titulo");
            ParaConfirmar = Etiqueta(textoHoja, "tienda-hoja-para", "perfil-hoja__para", "t-body", "");
            ParaConfirmar.AddToClassList("tienda-hoja__para");
            var pie = Nuevo(TarjetaConfirmar, "tienda-hoja-pie", "perfil__pie");
            ConfirmarComprar = PantallaBienvenida.NuevoBoton("tienda-confirmar", this.textos(ClavesTexto.TiendaConfirmarComprar),
                Confirmar, principal: true);
            HojaCuenta.Boton(ConfirmarComprar);
            pie.Add(ConfirmarComprar);
            CancelarComprar = new Button(Cancelar) { name = "tienda-cancelar", text = this.textos(ClavesTexto.TiendaCancelar), focusable = true };
            CancelarComprar.AddToClassList("bienvenida__enlace");
            CancelarComprar.AddToClassList("perfil__cancelar");
            CancelarComprar.AddToClassList("t-heading");
            pie.Add(CancelarComprar);

            this.progreso.Cambiado += Actualizar;
            // Con la fuente grande: lo que sale después se dispone entonces
            this.Query<TextElement>().ForEach(t => t.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema)));
            Actualizar();
        }

        /// <summary>Deja de escuchar al progreso (al quitarla).</summary>
        public void Olvidar() => progreso.Cambiado -= Actualizar;

        // Título de la sección y su rejilla con las tarjetas de ese tipo, en el orden del catálogo
        Label Seccion(TipoCosmetico tipo, string claveTitulo)
        {
            string clave = CatalogoCosmeticos.Clave(tipo);
            var titulo = Etiqueta(Contenido, "tienda-seccion-" + clave, "perfil__seccion", "t-titulo-menu", textos(claveTitulo).ToUpperInvariant());
            var rejilla = Nuevo(Contenido, "tienda-rejilla-" + clave, "tienda__rejilla");
            var deTipo = CatalogoCosmeticos.DeTipo(tipo).ToList();
            for (int i = 0; i < deTipo.Count; i++)
            {
                if (tipo == TipoCosmetico.Posicion && i == 2)
                    rejilla = Nuevo(Contenido, "tienda-rejilla-posicion-segunda", "tienda__rejilla");
                var c = deTipo[i];
                var tarjeta = new TarjetaCosmetico(c, Nombre(c), () => Pulsar(c.Id));
                tarjeta.EnableInClassList("tienda__tarjeta--ultima", i == deTipo.Count - 1 || (tipo == TipoCosmetico.Posicion && i == 1));
                rejilla.Add(tarjeta);
                tarjetas.Add(tarjeta);
            }
            return titulo;
        }

        static VisualElement Nuevo(VisualElement padre, string nombre, params string[] clases)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            foreach (var c in clases) e.AddToClassList(c);
            padre.Add(e);
            return e;
        }

        static Label Etiqueta(VisualElement padre, string nombre, string clase, string tipografia, string texto)
        {
            var l = new Label(texto) { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            padre.Add(l);
            return l;
        }

        // ───────────────────────── Textos ─────────────────────────

        string F(string clave, params object[] args) => Textos.Formatear(textos(clave), args);

        /// <summary>El nombre del cosmético («Dorada»).</summary>
        public string Nombre(Cosmetico c) => textos(ClaveNombre(c));

        /// <summary>Clave del texto del nombre: «tienda.nombre.» + lo que va tras «/» en su id.</summary>
        public static string ClaveNombre(Cosmetico c) => ClavesTexto.TiendaNombre + c.Id.Substring(c.Id.IndexOf('/') + 1);

        /// <summary>«240 monedas» (o «1 moneda»).</summary>
        public string Monedas(long n) => F(n == 1 ? ClavesTexto.TiendaMoneda : ClavesTexto.TiendaMonedas, n);

        /// <summary>Lo que dice TalkBack del saldo.</summary>
        public string SaldoLector => Monedas(progreso.Monedas);

        /// <summary>
        /// Lo que dice TalkBack de una tarjeta: nombre, tipo, precio y estado («Dorada, cosmético de posición, 150 monedas,
        /// te faltan 40 monedas, desactivado»).
        /// </summary>
        public string EtiquetaDe(TarjetaCosmetico tarjeta)
        {
            var c = tarjeta.Cosmetico;
            var estado = progreso.Estado(c.Id) ?? new EstadoCosmetico(AccionCosmetico.Equipado);
            var partes = new List<string>
            {
                Nombre(c),
                textos(c.Tipo == TipoCosmetico.Posicion ? ClavesTexto.TiendaTipoPosicion : ClavesTexto.TiendaTipoRuta),
                c.Gratis ? textos(ClavesTexto.TiendaGratis).ToLowerInvariant()
                    : EsSuya(c) ? textos(ClavesTexto.TiendaTuya).ToLowerInvariant() : Monedas(c.Precio),
            };
            switch (estado.Accion)
            {
                case AccionCosmetico.Equipado:
                    partes.Add(textos(ClavesTexto.TiendaEquipado).ToLowerInvariant());
                    partes.Add(textos(ClavesTexto.TiendaLectorDesactivado));
                    break;
                case AccionCosmetico.Equipar: partes.Add(textos(ClavesTexto.TiendaEquipar).ToLowerInvariant()); break;
                case AccionCosmetico.Comprar: partes.Add(textos(ClavesTexto.TiendaLectorComprar)); break;
                default:
                    partes.Add(F(estado.Faltan == 1 ? ClavesTexto.TiendaLectorFalta : ClavesTexto.TiendaLectorFaltan, estado.Faltan));
                    partes.Add(textos(ClavesTexto.TiendaLectorDesactivado));
                    break;
            }
            return string.Join(", ", partes);
        }

        bool EsSuya(Cosmetico c) => ReglaTienda.EsSuyo(c, progreso.Compras.ToArray());

        // ───────────────────────── Uso ─────────────────────────

        /// <summary>La tarjeta de ese cosmético; null si no está.</summary>
        public TarjetaCosmetico TarjetaDe(string id) => tarjetas.FirstOrDefault(t => t.Cosmetico.Id == id);

        /// <summary>El botón de una tarjeta (o su doble toque en TalkBack): comprar abre la hoja; equipar equipa; lo demás, nada.</summary>
        public void Pulsar(string id)
        {
            if (Vista != VistaTienda.Tienda) return;
            var estado = progreso.Estado(id);
            if (estado == null) return;
            switch (estado.Value.Accion)
            {
                case AccionCosmetico.Comprar:
                    Elegido = UltimoElegido = id;
                    Ir(VistaTienda.Confirmar);
                    break;
                case AccionCosmetico.Equipar:
                    UltimoElegido = id;
                    progreso.Equipar(id);
                    break;
            }
        }

        /// <summary>«Comprar» de la hoja: compra (el saldo baja al momento) y vuelve a la tienda.</summary>
        public void Confirmar()
        {
            if (Vista != VistaTienda.Confirmar || Elegido == null) return;
            var id = Elegido;
            Elegido = null;
            progreso.Comprar(id);
            Ir(VistaTienda.Tienda);
        }

        /// <summary>«Cancelar» de la hoja: se cierra sin escribir nada.</summary>
        public void Cancelar()
        {
            if (Vista != VistaTienda.Confirmar) return;
            Elegido = null;
            Ir(VistaTienda.Tienda);
        }

        void Ir(VistaTienda vista)
        {
            if (Vista == vista) return;
            Vista = vista;
            if (vista == VistaTienda.Tienda) Elegido = null;
            Actualizar();
            VistaCambiada?.Invoke();
        }

        /// <summary>Atrás de Android o «‹»: de la hoja a la tienda; de la tienda, al perfil. Devuelve true (siempre lo gestiona).</summary>
        public bool Atras()
        {
            if (Vista == VistaTienda.Confirmar) Cancelar();
            else Volver?.Invoke();
            return true;
        }

        /// <summary>Enseña el saldo y el estado de cada tarjeta como están ahora (también tras un cambio de fuera o un rechazo).</summary>
        public void Actualizar()
        {
            SaldoTexto.text = progreso.Monedas.ToString();
            string saldo = SaldoLector;
            if (saldoVisto != null && saldoVisto != saldo) EtiquetaCambiada?.Invoke(Saldo);
            saldoVisto = saldo;

            foreach (var t in tarjetas)
            {
                var c = t.Cosmetico;
                var estado = progreso.Estado(c.Id) ?? new EstadoCosmetico(AccionCosmetico.Equipado);
                t.PrecioTexto.text = c.Gratis ? textos(ClavesTexto.TiendaGratis) : EsSuya(c) ? textos(ClavesTexto.TiendaTuya) : c.Precio.ToString();
                t.Moneda.style.display = PantallaBienvenida.Ver(!c.Gratis && !EsSuya(c));
                string texto;
                string clase;
                switch (estado.Accion)
                {
                    case AccionCosmetico.Equipado: texto = textos(ClavesTexto.TiendaEquipado); clase = ClaseDesactivado; break;
                    case AccionCosmetico.Equipar: texto = textos(ClavesTexto.TiendaEquipar); clase = ClaseSecundario; break;
                    case AccionCosmetico.Comprar: texto = F(ClavesTexto.TiendaComprar, c.Precio); clase = ClasePrincipal; break;
                    default:
                        texto = F(estado.Faltan == 1 ? ClavesTexto.TiendaFalta : ClavesTexto.TiendaFaltan, estado.Faltan);
                        clase = ClaseDesactivado;
                        break;
                }
                t.Boton.text = texto;
                foreach (var k in new[] { ClasePrincipal, ClaseSecundario, ClaseDesactivado }) t.Boton.EnableInClassList(k, k == clase);
                t.Boton.SetEnabled(clase != ClaseDesactivado);
                t.EnableInClassList(ClaseEquipada, estado.Accion == AccionCosmetico.Equipado);
                string etiqueta = EtiquetaDe(t);
                if (etiquetas.TryGetValue(t, out var antes) && antes != etiqueta) EtiquetaCambiada?.Invoke(t);
                etiquetas[t] = etiqueta;
            }

            // La hoja: si lo elegido ya no se puede comprar (comprado en otro móvil, saldo que baja), se cierra
            if (Vista == VistaTienda.Confirmar)
            {
                var c = CatalogoCosmeticos.De(Elegido);
                if (c == null || progreso.Estado(c.Id)?.Accion != AccionCosmetico.Comprar)
                {
                    Ir(VistaTienda.Tienda);
                    return;
                }
                VistaConfirmar.Cosmetico = c;
                TituloConfirmar.text = F(ClavesTexto.TiendaConfirmarTitulo, Nombre(c), c.Precio);
                long quedan = Math.Max(0, progreso.Monedas - c.Precio);
                ParaConfirmar.text = F(quedan == 1 ? ClavesTexto.TiendaQuedara : ClavesTexto.TiendaQuedaran, quedan);
            }
            HojaConfirmar.style.display = PantallaBienvenida.Ver(Vista == VistaTienda.Confirmar);
        }

        /// <summary>Lo que recorre TalkBack, en orden: título, saldo, cada sección con sus tarjetas y «‹»; en la hoja, sus textos y botones.</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            bool EnTienda() => Vista == VistaTienda.Tienda;
            yield return Control(Titulo, () => Titulo.text, null, EnTienda);
            yield return Control(Saldo, () => SaldoLector, null, EnTienda);
            foreach (var (seccion, tipo) in new[] { (SeccionPosicion, TipoCosmetico.Posicion), (SeccionRuta, TipoCosmetico.Ruta) })
            {
                var s = seccion;
                var clave = tipo == TipoCosmetico.Posicion ? ClavesTexto.TiendaPosicion : ClavesTexto.TiendaRuta;
                yield return Control(s, () => textos(clave), null, EnTienda);
                foreach (var t in tarjetas.Where(t => t.Cosmetico.Tipo == tipo))
                {
                    var tarjeta = t;
                    yield return Control(tarjeta, () => EtiquetaDe(tarjeta), () => Pulsar(tarjeta.Cosmetico.Id), EnTienda);
                }
            }
            yield return Control(BotonAtras, () => textos(ClavesTexto.BienvenidaAtras), () => Atras(), EnTienda);

            bool EnHoja() => Vista == VistaTienda.Confirmar;
            yield return Control(TituloConfirmar, () => TituloConfirmar.text, null, EnHoja);
            yield return Control(ParaConfirmar, () => ParaConfirmar.text, null, EnHoja);
            yield return Control(ConfirmarComprar, () => ConfirmarComprar.text, Confirmar, EnHoja);
            yield return Control(CancelarComprar, () => CancelarComprar.text, Cancelar, EnHoja);
        }

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta, Action accion, Func<bool> visible) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Accion = accion, Visible = visible };

        /// <summary>El título de lo que se ve.</summary>
        public Label TituloVisto => Vista == VistaTienda.Confirmar ? TituloConfirmar : Titulo;

        /// <summary>Deja a la vista ese elemento de la página (foco de TalkBack).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            if (elemento != null && Contenido.panel != null && Contenido.contentContainer.Contains(elemento)) Contenido.ScrollTo(elemento);
        }

        /// <summary>Con el texto del sistema grande (≥ 140 %), una tarjeta por fila: nada se corta.</summary>
        public void PonerEscala(float escala) => EnableInClassList(ClaseGrande, escala >= PantallaBienvenida.EscalaGrande);

        /// <summary>Vuelve a dibujar los iconos y las vistas previas (su color llega con el estilo del tema).</summary>
        public void Repintar()
        {
            this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());
            this.Query<VistaPreviaCosmetico>().ForEach(v => v.MarkDirtyRepaint());
        }

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa). La hoja llega al borde de abajo.</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            PaginaTienda.style.paddingTop = Mathf.Max(0f, arriba);
            PaginaTienda.style.paddingLeft = Mathf.Max(0f, izquierda);
            PaginaTienda.style.paddingRight = Mathf.Max(0f, derecha);
            PaginaTienda.style.paddingBottom = Mathf.Max(0f, abajo);
            HojaConfirmar.style.paddingTop = Mathf.Max(0f, arriba);
            TarjetaConfirmar.style.paddingLeft = Mathf.Max(0f, izquierda);
            TarjetaConfirmar.style.paddingRight = Mathf.Max(0f, derecha);
            TarjetaConfirmar.style.paddingBottom = Mathf.Max(0f, abajo);
        }
    }

    /// <summary>Una tarjeta de la tienda: vista previa, nombre, precio (con moneda, «Gratis» o «Tuya») y un botón de 48 dp.</summary>
    public class TarjetaCosmetico : VisualElement
    {
        readonly Action alPulsar;

        public Cosmetico Cosmetico { get; }
        public VistaPreviaCosmetico Vista { get; }
        public Label Nombre { get; }
        public VisualElement Precio { get; }
        public VisualElement Moneda { get; }
        public Label PrecioTexto { get; }
        public Button Boton { get; }

        public TarjetaCosmetico(Cosmetico cosmetico, string nombre, Action alPulsar)
        {
            Cosmetico = cosmetico ?? throw new ArgumentNullException(nameof(cosmetico));
            this.alPulsar = alPulsar;
            name = "tienda-" + cosmetico.Id.Replace('/', '-');
            AddToClassList("tienda__tarjeta");
            pickingMode = PickingMode.Ignore;
            var caja = new VisualElement { name = name + "-caja", pickingMode = PickingMode.Ignore };
            caja.AddToClassList("tienda__caja-vista");
            Vista = new VistaPreviaCosmetico(cosmetico) { name = name + "-vista" };
            caja.Add(Vista);
            Add(caja);
            Nombre = new Label(nombre) { name = name + "-nombre", pickingMode = PickingMode.Ignore };
            Nombre.AddToClassList("tienda__nombre");
            Nombre.AddToClassList("t-label");
            Add(Nombre);
            Precio = new VisualElement { name = name + "-precio", pickingMode = PickingMode.Ignore };
            Precio.AddToClassList("tienda__precio");
            Moneda = new VisualElement { name = name + "-moneda", pickingMode = PickingMode.Ignore };
            Moneda.AddToClassList("tienda__moneda");
            Moneda.AddToClassList("tienda__moneda--pequena");
            Precio.Add(Moneda);
            PrecioTexto = new Label { name = name + "-precio-texto", pickingMode = PickingMode.Ignore };
            PrecioTexto.AddToClassList("tienda__precio-texto");
            PrecioTexto.AddToClassList("t-meta");
            Precio.Add(PrecioTexto);
            Add(Precio);
            Boton = new Button(Pulsar) { name = name + "-boton", focusable = true };
            Boton.AddToClassList("tienda__boton");
            Boton.AddToClassList("t-meta-fuerte");
            Add(Boton);
        }

        /// <summary>Lo que hace su botón.</summary>
        public void Pulsar() => alPulsar?.Invoke();
    }

    /// <summary>
    /// Vista previa de un cosmético (Painter2D o atlas para el coche), en un viewBox de 60 × 44 que se ajusta a su caja:
    /// la posición, un disco blanco con el punto de su color (neón con un halo); la ruta, una curva con borde (clásica y
    /// dorada) o discontinua. Colores de --vista-* (cambian con el tema).
    /// </summary>
    public sealed class VistaPreviaCosmetico : VisualElement
    {
        static readonly CustomStyleProperty<Color> PropPosicion = new CustomStyleProperty<Color>("--vista-posicion");
        static readonly CustomStyleProperty<Color> PropPosicionBorde = new CustomStyleProperty<Color>("--vista-posicion-borde");
        static readonly CustomStyleProperty<Color> PropDorado = new CustomStyleProperty<Color>("--vista-dorado");
        static readonly CustomStyleProperty<Color> PropDoradoBorde = new CustomStyleProperty<Color>("--vista-dorado-borde");
        static readonly CustomStyleProperty<Color> PropNeon = new CustomStyleProperty<Color>("--vista-neon");
        static readonly CustomStyleProperty<Color> PropNeonBrillo = new CustomStyleProperty<Color>("--vista-neon-brillo");
        static readonly CustomStyleProperty<Color> PropRuta = new CustomStyleProperty<Color>("--vista-ruta");
        static readonly CustomStyleProperty<Color> PropRutaBorde = new CustomStyleProperty<Color>("--vista-ruta-borde");

        public const float TrazoRuta = ConstantesCosmeticos.TrazoRuta, HuecoRuta = ConstantesCosmeticos.HuecoRuta;
        public const float ProporcionRellenoRuta = ConstantesCosmeticos.RellenoRuta;

        const float Ancho = 60f, Alto = 44f;
        static readonly Vector2 P0 = new Vector2(6, 34), P1 = new Vector2(20, 34), P2 = new Vector2(22, 10), P3 = new Vector2(54, 10);

        Cosmetico cosmetico;

        /// <summary>El cosmético que dibuja (la hoja de confirmar lo cambia).</summary>
        public Cosmetico Cosmetico
        {
            get => cosmetico;
            set { if (value == null || value == cosmetico) return; cosmetico = value; ActualizarCoche(); MarkDirtyRepaint(); }
        }

        readonly ImagenCoche coche = new ImagenCoche();

        void ActualizarCoche() => coche.Mostrar(cosmetico.Id == CatalogoCosmeticos.PosicionCoche);

        public VistaPreviaCosmetico(Cosmetico cosmetico)
        {
            this.cosmetico = cosmetico ?? throw new ArgumentNullException(nameof(cosmetico));
            AddToClassList("tienda__vista");
            pickingMode = PickingMode.Ignore;
            coche.style.position = Position.Absolute;
            coche.style.width = Length.Percent(100); coche.style.height = Length.Percent(100);
            coche.style.left = 0; coche.style.top = 0;
            coche.Rumbo = 35;
            Add(coche);
            ActualizarCoche();
            generateVisualContent += Dibujar;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        Color Leer(CustomStyleProperty<Color> p) => customStyle.TryGetValue(p, out var c) ? c : Color.clear;

        /// <summary>El color principal resuelto (para las pruebas: dorado, neón, el de la posición o el de la ruta).</summary>
        public Color ColorPrincipal
        {
            get
            {
                switch (cosmetico.Id)
                {
                    case CatalogoCosmeticos.PosicionDorada:
                    case CatalogoCosmeticos.RutaDorada: return Leer(PropDorado);
                    case CatalogoCosmeticos.PosicionNeon: return Leer(PropNeon);
                    case CatalogoCosmeticos.PosicionClasica: return Leer(PropPosicion);
                    default: return Leer(PropRuta);
                }
            }
        }

        static Vector2 Bezier(float t)
        {
            float u = 1f - t;
            return u * u * u * P0 + 3f * u * u * t * P1 + 3f * u * t * t * P2 + t * t * t * P3;
        }

        void Dibujar(MeshGenerationContext mgc)
        {
            if (cosmetico.Id == CatalogoCosmeticos.PosicionCoche) return;
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            float s = Mathf.Min(r.width / Ancho, r.height / Alto);
            var origen = new Vector2(r.x + (r.width - Ancho * s) * .5f, r.y + (r.height - Alto * s) * .5f);
            Vector2 V(Vector2 p) => origen + p * s;
            var p2 = mgc.painter2D;

            void Disco(Vector2 centro, float radio, Color color)
            {
                p2.fillColor = color;
                p2.BeginPath();
                p2.Arc(V(centro), radio * s, 0f, 360f);
                p2.Fill();
            }

            void Curva(float grosor, Color color)
            {
                p2.lineWidth = grosor * s;
                p2.lineCap = LineCap.Round;
                p2.lineJoin = LineJoin.Round;
                p2.strokeColor = color;
                p2.BeginPath();
                p2.MoveTo(V(P0));
                p2.BezierCurveTo(V(P1), V(P2), V(P3));
                p2.Stroke();
            }

            if (cosmetico.Tipo == TipoCosmetico.Posicion)
            {
                var centro = new Vector2(30, 22);
                if (cosmetico.Id == CatalogoCosmeticos.PosicionNeon) Disco(centro, 17f, Leer(PropNeonBrillo));
                Disco(centro, 12f, Leer(PropPosicionBorde));
                Disco(centro, 8.5f, ColorPrincipal);
                return;
            }

            if (cosmetico.Id == CatalogoCosmeticos.RutaDiscontinua)
            {
                // Painter2D no hace trazos discontinuos: la curva se parte en trazos de corte recto, cada uno con el borde de
                // la clásica (historia 5.2, opción B, como en el mapa): proporciones de MapaVectorial (trazo 1,17 y hueco
                // 0,83 anchos; relleno al 78 %, recortado por los extremos lo que mide el borde)
                const float AnchoLinea = 7f, Trazo = TrazoRuta * AnchoLinea, Hueco = HuecoRuta * AnchoLinea, Relleno = ProporcionRellenoRuta;
                float margen = AnchoLinea * (1f - Relleno) * .5f;
                Trazos(AnchoLinea, Leer(PropRutaBorde), 0f, Trazo);
                Trazos(AnchoLinea * Relleno, Leer(PropRuta), margen, Trazo - 2f * margen);
                return;

                // Cada periodo (trazo + hueco), lo que va de «desde» a «desde + largo» por la curva
                void Trazos(float grosor, Color color, float desde, float largo)
                {
                    const int Pasos = 240;
                    p2.lineWidth = grosor * s;
                    p2.lineCap = LineCap.Butt;
                    p2.lineJoin = LineJoin.Round;
                    p2.strokeColor = color;
                    float recorrido = 0f;
                    bool abierto = false;
                    var antes = Bezier(0f);
                    for (int i = 1; i <= Pasos; i++)
                    {
                        var punto = Bezier(i / (float)Pasos);
                        float medio = recorrido + Vector2.Distance(antes, punto) * .5f;
                        float enPeriodo = Mathf.Repeat(medio - desde, Trazo + Hueco);
                        bool dentro = enPeriodo < largo;
                        if (dentro && !abierto) { p2.BeginPath(); p2.MoveTo(V(antes)); abierto = true; }
                        if (dentro) p2.LineTo(V(punto));
                        if (!dentro && abierto) { p2.Stroke(); abierto = false; }
                        recorrido += Vector2.Distance(antes, punto);
                        antes = punto;
                    }
                    if (abierto) p2.Stroke();
                }
            }

            bool dorada = cosmetico.Id == CatalogoCosmeticos.RutaDorada;
            Curva(9f, Leer(dorada ? PropDoradoBorde : PropRutaBorde));
            Curva(5.5f, Leer(dorada ? PropDorado : PropRuta));
        }
    }
}
