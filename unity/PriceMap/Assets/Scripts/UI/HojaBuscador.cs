using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Buscador (historia 2.2, parte 1; FR13, UX-DR4 y UX-DR5; prototipo .dock): la cápsula de cristal de abajo con el
    /// campo "Buscar en Sanlúcar" y un avatar genérico de 40 dp, que al tocarla o arrastrarla se despliega en una hoja
    /// que sigue al dedo (FisicaHoja). La cápsula y la hoja son el mismo elemento: con la fracción abierta k, la forma
    /// se mezcla con s = min(1, k / 0,15) (márgenes de 12/12/20 a 0, esquinas de píldora a 24 arriba y 0 abajo, fondo
    /// de la cápsula a surface opaco). Antes de escribir muestra los chips de categorías y "Encuentra cerca": al
    /// tocarlos (historia 2.4) enseña en su lugar la lista de lo cercano de esa categoría (MostrarCerca), con una
    /// cabecera con el título y una X que vuelve a las categorías. Con texto (historia 2.3) muestra en su lugar los resultados que le da
    /// PantallaMapa (o "No hay resultados") y una X en el campo que lo vacía. Plegarla no borra ni el texto ni los
    /// resultados: al volver a abrirla siguen ahí.
    ///
    /// Un movimiento de menos de 6 dp fuera de la lista es un toque: abre la hoja del todo y enfoca el campo (sale el
    /// teclado). Uno mayor es un arrastre: captura el puntero (el campo no recibe el soltar y no saca el teclado).
    /// La abren, pliegan y ocultan PantallaMapa y sus gestos; nada se guarda.
    /// </summary>
    public class HojaBuscador : VisualElement
    {
        /// <summary>Categorías de los chips, en el orden en que se ven (los nombres van en ClavesTexto.Buscador*).</summary>
        public static readonly CategoriaPoi[] Categorias =
        {
            CategoriaPoi.Comer, CategoriaPoi.Bares, CategoriaPoi.Super, CategoriaPoi.Farmacia,
            CategoriaPoi.Gasolina, CategoriaPoi.Deporte, CategoriaPoi.Salud, CategoriaPoi.Cultura,
        };

        /// <summary>Márgenes de la cápsula plegada (izquierda y derecha, abajo) en dp; abierta, 0.</summary>
        public const float MargenLado = 12f, MargenAbajo = 20f;
        /// <summary>Alto mínimo de la cápsula (DESIGN components.capsule): 5 + campo de 46 + 5.</summary>
        public const float AltoCapsulaMin = 56f;
        const float Relleno = 5f;            // plegada, el mismo hueco por encima y por debajo del campo
        const float RellenoArriba = 24f;     // abierta, el tirador tiene su propio hueco
        const float RellenoLado = 14f;       // abierta (prototipo .dock.open)
        /// <summary>Radio de las esquinas superiores de la hoja abierta (--radio-sheet).</summary>
        public const float RadioHoja = 24f;
        /// <summary>Duración de la transición al soltar, abrir o plegar (USS .buscador).</summary>
        public const float Transicion = 0.32f;

        public const string ClaseAbierta = "buscador--abierta";
        public const string ClaseArrastrando = "buscador--arrastrando";
        public const string ClaseAnimando = "buscador--animando";
        /// <summary>"Quitar animaciones" del sistema (UX-DR19): la hoja cambia de altura sin transición.</summary>
        public const string ClaseSinTransicion = "buscador--sin-transicion";

        readonly Func<string, string> textos;
        readonly FisicaHoja fisica = new FisicaHoja();
        readonly List<VisualElement> chips = new List<VisualElement>();
        readonly List<VisualElement> glifos = new List<VisualElement>();
        readonly List<FilaResultado> filas = new List<FilaResultado>();

        float altoPanel = float.NaN;     // alto del hueco (dp); NaN hasta la primera disposición
        float seguraArriba, seguraAbajo; // zonas seguras (dp) que pone PantallaMapa
        int puntero = -1;                // dedo del gesto en curso
        IVisualElementScheduledItem relojAnimacion;
        bool animando;
        float fraccionVisual, origenAnimacion, destinoAnimacion;
        double inicioAnimacionMs;
        float duracionAnimacionMs;
        internal float FraccionVisual => animando ? fraccionVisual : fisica.Fraccion;

        /// <summary>
        /// El usuario empieza a desplegar el buscador (toque o arrastre): PantallaMapa cierra la ficha y el menú
        /// "Precios" (nunca están abiertos a la vez).
        /// </summary>
        public event Action Desplegando;

        /// <summary>Cambia el texto del campo (al teclear, con la X o con Escribir): PantallaMapa busca otra vez.</summary>
        public event Action<string> TextoCambiado;

        /// <summary>Se ha tocado un resultado de la lista.</summary>
        public event Action<ResultadoBusqueda> ResultadoElegido;

        /// <summary>Se ha tocado "Buscar como dirección" (historia 2.3, parte 2): PantallaMapa pide las direcciones ya.</summary>
        public event Action BuscarComoDireccionPedido;

        /// <summary>Se ha tocado un chip (su categoría) o "Encuentra cerca" (null) (historia 2.4).</summary>
        public event Action<CategoriaPoi?> CategoriaElegida;

        /// <summary>Se ha tocado la X de la cabecera de la lista "cerca" ("Quitar categoría"): vuelven las categorías.</summary>
        public event Action CategoriaQuitada;

        public VisualElement AsaZona { get; }
        public VisualElement Asa { get; }
        public VisualElement Interior { get; }
        public VisualElement Linea { get; }
        /// <summary>Caja del campo (fondo redondeado con la lupa y el texto).</summary>
        public VisualElement CajaCampo { get; }
        public TextField Campo { get; }
        public VisualElement Lupa { get; }
        public VisualElement Avatar { get; }
        /// <summary>Zona que recoge el toque del avatar (48 dp); es su nodo de TalkBack.</summary>
        public VisualElement ZonaAvatar { get; }
        /// <summary>Con sesión, la letra del usuario en lugar del glifo genérico.</summary>
        public Label Inicial { get; }
        /// <summary>Con sesión y foto (historia 3.5), la foto en lugar de la letra.</summary>
        public VisualElement FotoAvatar { get; }
        /// <summary>Anillo de XP del nivel (historia 4.11, parte 3) y la insignia con su número.</summary>
        public AnilloNivel Anillo { get; }
        public Label InsigniaNivel { get; }
        readonly VisualElement discoAvatar;
        bool conSesionAvatar;
        string inicialAvatar;
        Texture2D fotoAvatar;
        /// <summary>El toque del avatar, para las pruebas.</summary>
        internal Clickable ToqueAvatar { get; }
        readonly VisualElement glifoAvatar;
        /// <summary>Se ha pulsado el avatar.</summary>
        public event Action AvatarPulsado;
        public ScrollView Panel { get; }
        public SeccionFavoritos Favoritos { get; }
        /// <summary>Chips de categorías en el orden de Categorias.</summary>
        public IReadOnlyList<VisualElement> Chips => chips;
        /// <summary>Fila que contiene los chips (se oculta mientras se busca).</summary>
        public VisualElement FilaChips { get; }
        /// <summary>Entrada "Encuentra cerca".</summary>
        public VisualElement Cerca { get; }
        /// <summary>La X del campo: se ve cuando hay texto y lo vacía.</summary>
        public VisualElement Borrar { get; }
        /// <summary>Lista de resultados (dentro del panel, en lugar de los chips mientras se busca).</summary>
        public VisualElement Resultados { get; }
        /// <summary>"No hay resultados".</summary>
        public Label SinResultados { get; }
        /// <summary>Fila de "No hay resultados" y "Buscar como dirección".</summary>
        public VisualElement FilaSinResultados { get; }
        /// <summary>Botón "Buscar como dirección" (historia 2.3, parte 2), junto a "No hay resultados".</summary>
        public VisualElement BuscarDireccion { get; }
        /// <summary>Cuadro «¿No encuentras el sitio? Añadir un sitio» (historia 6b), al pie de la lista con texto escrito.</summary>
        public VisualElement CuadroSitio { get; }
        public Label TextoSitio { get; }
        public Button BotonSitio { get; }
        /// <summary>Se pulsó «Añadir un sitio».</summary>
        public event Action AnadirSitioPedido;
        bool sitioOfrecido; string sitioTope;
        public bool SitioVisible { get; private set; }
        /// <summary>«Añadir un sitio» a la vista (con texto escrito y resultados o sin ellos).</summary>
        public bool AnadirSitioVisible => SitioVisible && BotonSitio.style.display != DisplayStyle.None;
        public void PulsarAnadirSitio() { if (AnadirSitioVisible) AnadirSitioPedido?.Invoke(); }
        /// <summary>Ofrece el cuadro (o no). Con <paramref name="tope"/> el cuadro solo dice que ya no quedan sitios hoy.</summary>
        public void PonerSitio(bool ofrecer, string tope = null)
        {
            sitioOfrecido = ofrecer; sitioTope = tope;
            PintarSitio();
        }
        void PintarSitio()
        {
            SitioVisible = MostrandoResultados && !MostrandoCerca && sitioOfrecido;
            TextoSitio.text = sitioTope ?? textos(ClavesTexto.SitioCuadro);
            BotonSitio.style.display = sitioTope == null ? DisplayStyle.Flex : DisplayStyle.None;
            CuadroSitio.style.display = SitioVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }
        /// <summary>"Las direcciones necesitan conexión", bajo la lista.</summary>
        public Label AvisoDirecciones { get; }
        /// <summary>Se ve "Buscar como dirección".</summary>
        public bool BuscarDireccionVisible { get; private set; }
        /// <summary>Se ve "Las direcciones necesitan conexión".</summary>
        public bool AvisoDireccionesVisible { get; private set; }
        /// <summary>Filas de direcciones que se ven (van al final de Filas).</summary>
        public int DireccionesVisibles { get; private set; }
        /// <summary>Filas de los resultados que se ven, en orden.</summary>
        public IReadOnlyList<FilaResultado> Filas => filas;
        /// <summary>El campo tiene texto (entonces se ve la X).</summary>
        public bool HayTexto => !string.IsNullOrEmpty(Campo.value);
        /// <summary>El texto tiene letras o números: se muestran resultados en lugar de las categorías.</summary>
        public bool EnBusqueda => ReglaBusqueda.Normalizar(Campo.value).Length > 0;
        /// <summary>Se ve "No hay resultados".</summary>
        public bool SinResultadosVisible { get; private set; }
        /// <summary>Se ven los resultados (o "No hay resultados") en lugar de los chips y "Encuentra cerca".</summary>
        public bool MostrandoResultados { get; private set; }
        /// <summary>Se ve la lista "cerca" de una categoría (historia 2.4) en lugar de los chips y "Encuentra cerca".</summary>
        public bool MostrandoCerca { get; private set; }
        /// <summary>Se ven los chips y "Encuentra cerca" (ni resultados ni lista "cerca").</summary>
        public bool MostrandoCategorias => !MostrandoResultados && !MostrandoCerca;
        /// <summary>Cabecera de la lista "cerca": título, "desde el centro del mapa" y la X.</summary>
        public VisualElement CabeceraCerca { get; }
        /// <summary>Título de la lista "cerca" ("Restaurantes cerca", "Cerca").</summary>
        public Label TituloCerca { get; }
        /// <summary>"desde el centro del mapa" (sin posición del usuario).</summary>
        public Label DesdeCentro { get; }
        /// <summary>La X de la cabecera: "Quitar categoría".</summary>
        public VisualElement QuitarCategoria { get; }
        /// <summary>
        /// "Expandir" y "Contraer" de TalkBack (historia 2.2, parte 2): no se ven ni recogen toques; solo dan el marco
        /// de su nodo (las dos mitades de la zona del tirador).
        /// </summary>
        public VisualElement Expandir { get; }
        public VisualElement Contraer { get; }

        /// <summary>Sin transición al cambiar de altura (animaciones quitadas en el sistema).</summary>
        public bool SinTransicion
        {
            get => ClassListContains(ClaseSinTransicion);
            set
            {
                EnableInClassList(ClaseSinTransicion, value);
                if (value) TerminarAnimacion();
            }
        }

        /// <summary>Física de la hoja (fracción abierta y gesto en curso).</summary>
        public FisicaHoja Fisica => fisica;
        /// <summary>Fracción abierta: 0 plegada (cápsula), 1 abierta del todo.</summary>
        public float Fraccion => fisica.Fraccion;
        /// <summary>Desplegada (más que la cápsula) o con un dedo arrastrándola.</summary>
        public bool Abierta => fisica.Fraccion > 0f || fisica.Arrastrando;
        public bool AbiertaDelTodo => fisica.AbiertaDelTodo;
        public bool Arrastrando => fisica.Arrastrando;
        /// <summary>Se ha pedido el foco del campo (y con él el teclado) con un toque; se quita al arrastrar o plegar.</summary>
        public bool TecladoPedido { get; private set; }
        /// <summary>La cápsula se ve (se oculta mientras la ficha está abierta).</summary>
        public bool Visible { get; private set; } = true;

        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public HojaBuscador(Func<string, string> textos = null)
        {
            this.textos = textos ?? (c => Textos.T(c));
            name = "buscador";
            AddToClassList("buscador");
            pickingMode = PickingMode.Position;

            AsaZona = Nuevo("buscador-asa-zona", "buscador__asa-zona");
            Asa = Nuevo("buscador-asa", "buscador__asa");
            AsaZona.Add(Asa);
            Expandir = Nuevo("buscador-expandir", "buscador__solo-lector");
            Expandir.AddToClassList("buscador__expandir");
            Contraer = Nuevo("buscador-contraer", "buscador__solo-lector");
            Contraer.AddToClassList("buscador__contraer");
            AsaZona.Add(Expandir);
            AsaZona.Add(Contraer);

            Interior = Nuevo("buscador-interior", "buscador__interior");
            Add(Interior);
            Add(AsaZona); // encima del interior: plegada va sobre el borde superior

            Linea = Nuevo("buscador-linea", "buscador__linea");
            Interior.Add(Linea);
            CajaCampo = Nuevo("buscador-caja-campo", "buscador__campo");
            Linea.Add(CajaCampo);
            Lupa = Glifo(IconosLugar.Lupa, "buscador-lupa", "buscador__lupa");
            CajaCampo.Add(Lupa);
            Campo = new TextField { name = "buscador-campo" };
            Campo.AddToClassList("buscador__texto");
            Campo.AddToClassList("t-body");
            Campo.textEdition.placeholder = this.textos(ClavesTexto.BuscadorCampo);
            CajaCampo.Add(Campo);
            Campo.RegisterValueChangedCallback(_ => AlCambiarTexto());
            // Antes de que el campo saque el teclado: sin esto la app pierde el foco, deja de dibujar y apaga el GPS
            Campo.RegisterCallback<FocusInEvent>(_ => TecladoAndroid.PasarToques(true), TrickleDown.TrickleDown);
            Campo.RegisterCallback<FocusOutEvent>(_ => TecladoAndroid.PasarToques(false), TrickleDown.TrickleDown);

            // La X que vacía el campo (historia 2.3): solo con texto
            Borrar = new VisualElement { name = "buscador-borrar", pickingMode = PickingMode.Position };
            Borrar.AddToClassList("buscador__borrar");
            Borrar.Add(Glifo(IconosLugar.Borrar, "buscador-borrar-glifo", "buscador__borrar-glifo"));
            Borrar.AddManipulator(new Clickable(BorrarTexto));
            CajaCampo.Add(Borrar);

            // Avatar: la cuenta (historia 3.3). Captura el toque, que no despliega la hoja
            Avatar = new VisualElement { name = "buscador-avatar", pickingMode = PickingMode.Position };
            Avatar.AddToClassList("buscador__avatar");
            // Anillo de nivel (historia 4.11, parte 3): detrás de todo, por encima del borde; el disco de acento se encoge
            // dentro de él. La insignia con el número va encima de la foto
            InsigniaNivel = new Label { name = "buscador-avatar-insignia", pickingMode = PickingMode.Ignore };
            InsigniaNivel.AddToClassList("buscador__avatar-insignia");
            InsigniaNivel.AddToClassList("insignia-nivel");
            InsigniaNivel.AddToClassList(EscalaFuente.ClaseFija);
            Anillo = new AnilloNivel(InsigniaNivel) { name = "buscador-avatar-anillo" };
            Anillo.AddToClassList("buscador__avatar-anillo");
            Avatar.Add(Anillo);
            discoAvatar = new VisualElement { name = "buscador-avatar-disco", pickingMode = PickingMode.Ignore };
            discoAvatar.AddToClassList("buscador__avatar-disco");
            Avatar.Add(discoAvatar);
            glifoAvatar = Glifo(IconosLugar.Avatar, "buscador-avatar-glifo", "buscador__avatar-glifo");
            Avatar.Add(glifoAvatar);
            Inicial = new Label { name = "buscador-avatar-inicial", pickingMode = PickingMode.Ignore };
            Inicial.AddToClassList("buscador__avatar-inicial");
            Inicial.AddToClassList("t-heading");
            Inicial.style.display = DisplayStyle.None;
            Avatar.Add(Inicial);
            // La foto de la cuenta (historia 3.5), encima de la letra
            FotoAvatar = new VisualElement { name = "buscador-avatar-foto", pickingMode = PickingMode.Ignore };
            FotoAvatar.AddToClassList("buscador__avatar-foto");
            FotoAvatar.style.display = DisplayStyle.None;
            Avatar.Add(FotoAvatar);
            Avatar.Add(InsigniaNivel);
            // El círculo mide 40 dp: 4 más por cada lado recogen también el toque (48 dp) y dan el marco de TalkBack
            ZonaAvatar = new VisualElement { name = "buscador-avatar-zona", pickingMode = PickingMode.Position };
            ZonaAvatar.AddToClassList("buscador__avatar-zona");
            Avatar.Add(ZonaAvatar);
            Avatar.AddManipulator(ToqueAvatar = new Clickable(PulsarAvatar));
            Linea.Add(Avatar);

            // Sin barras de desplazamiento (no hay tema por defecto de Unity que las dibuje): se arrastra con el dedo
            Panel = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "buscador-panel",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Panel.AddToClassList("buscador__panel");
            Interior.Add(Panel);

            Favoritos = new SeccionFavoritos(this.textos);
            Panel.Add(Favoritos);
            Favoritos.Cambiados += () => Favoritos.Mostrar(MostrandoCategorias && !HayTexto);

            var filaChips = FilaChips = Nuevo("buscador-chips", "buscador__chips");
            Panel.Add(filaChips);
            foreach (var categoria in Categorias)
            {
                var chip = new VisualElement { name = "buscador-chip", pickingMode = PickingMode.Position };
                chip.AddToClassList("buscador__chip");
                var icono = Nuevo("buscador-chip-icono", "buscador__chip-icono");
                icono.AddToClassList("buscador__chip-icono--" + Nombre(categoria));
                icono.Add(Glifo(IconosLugar.GlifoDe(categoria), "buscador-chip-glifo", "buscador__chip-glifo"));
                chip.Add(icono);
                var texto = new Label(this.textos(ClaveCategoria(categoria))) { name = "buscador-chip-texto", pickingMode = PickingMode.Ignore };
                texto.AddToClassList("buscador__chip-texto");
                texto.AddToClassList("t-meta-fuerte");
                chip.Add(texto);
                var elegida = categoria;
                chip.AddManipulator(new Clickable(() => ElegirCategoria(elegida)));
                filaChips.Add(chip);
                chips.Add(chip);
            }

            Cerca = new VisualElement { name = "buscador-cerca", pickingMode = PickingMode.Position };
            Cerca.AddToClassList("buscador__cerca");
            Cerca.Add(Glifo(IconosLugar.Generico, "buscador-cerca-glifo", "buscador__cerca-glifo"));
            var textoCerca = new Label(this.textos(ClavesTexto.BuscadorCerca)) { name = "buscador-cerca-texto", pickingMode = PickingMode.Ignore };
            textoCerca.AddToClassList("buscador__cerca-texto");
            textoCerca.AddToClassList("t-label");
            Cerca.Add(textoCerca);
            Cerca.AddManipulator(new Clickable(() => ElegirCategoria(null)));
            Panel.Add(Cerca);

            // Cabecera de la lista "cerca" (historia 2.4): título y "desde el centro del mapa" a la izquierda, la X a la derecha
            CabeceraCerca = Nuevo("buscador-cabecera-cerca", "buscador__cabecera-cerca");
            Panel.Add(CabeceraCerca);
            var titulos = Nuevo("buscador-cabecera-cerca-textos", "buscador__cabecera-cerca-textos");
            CabeceraCerca.Add(titulos);
            TituloCerca = new Label { name = "buscador-titulo-cerca", pickingMode = PickingMode.Ignore };
            TituloCerca.AddToClassList("buscador__titulo-cerca");
            TituloCerca.AddToClassList("t-label");
            titulos.Add(TituloCerca);
            DesdeCentro = new Label(this.textos(ClavesTexto.BuscadorCercaDesdeCentro)) { name = "buscador-desde-centro", pickingMode = PickingMode.Ignore };
            DesdeCentro.AddToClassList("buscador__desde-centro");
            DesdeCentro.AddToClassList("t-caption");
            titulos.Add(DesdeCentro);
            QuitarCategoria = new VisualElement { name = "buscador-quitar-categoria", pickingMode = PickingMode.Position };
            QuitarCategoria.AddToClassList("buscador__quitar-categoria");
            QuitarCategoria.tooltip = this.textos(ClavesTexto.BuscadorQuitarCategoria);
            QuitarCategoria.Add(Glifo(IconosLugar.Borrar, "buscador-quitar-categoria-glifo", "buscador__quitar-categoria-glifo"));
            QuitarCategoria.AddManipulator(new Clickable(PulsarQuitarCategoria));
            CabeceraCerca.Add(QuitarCategoria);

            // Resultados de la búsqueda (historia 2.3): en lugar de los chips y "Encuentra cerca" mientras hay texto
            Resultados = Nuevo("buscador-resultados", "buscador__resultados");
            Panel.Add(Resultados);
            // "No hay resultados" y, a su lado, "Buscar como dirección" (historia 2.3, parte 2); debajo, el aviso
            FilaSinResultados = Nuevo("buscador-fila-sin-resultados", "buscador__fila-sin-resultados");
            Panel.Add(FilaSinResultados);
            SinResultados = new Label(this.textos(ClavesTexto.BuscadorSinResultados)) { name = "buscador-sin-resultados", pickingMode = PickingMode.Ignore };
            SinResultados.AddToClassList("buscador__sin-resultados");
            SinResultados.AddToClassList("t-body");
            FilaSinResultados.Add(SinResultados);
            BuscarDireccion = new VisualElement { name = "buscador-buscar-direccion", pickingMode = PickingMode.Position };
            BuscarDireccion.AddToClassList("buscador__buscar-direccion");
            var textoBuscarDireccion = new Label(this.textos(ClavesTexto.BuscadorBuscarDireccion))
                { name = "buscador-buscar-direccion-texto", pickingMode = PickingMode.Ignore };
            textoBuscarDireccion.AddToClassList("buscador__buscar-direccion-texto");
            textoBuscarDireccion.AddToClassList("t-label");
            BuscarDireccion.Add(textoBuscarDireccion);
            BuscarDireccion.AddManipulator(new Clickable(PulsarBuscarDireccion));
            FilaSinResultados.Add(BuscarDireccion);
            AvisoDirecciones = new Label(this.textos(ClavesTexto.BuscadorDireccionesSinConexion))
                { name = "buscador-aviso-direcciones", pickingMode = PickingMode.Ignore };
            AvisoDirecciones.AddToClassList("buscador__aviso-direcciones");
            AvisoDirecciones.AddToClassList("t-caption");
            Panel.Add(AvisoDirecciones);
            CuadroSitio = Nuevo("buscador-sitio", "buscador__sitio");
            TextoSitio = new Label(this.textos(ClavesTexto.SitioCuadro)) { name = "buscador-sitio-texto", pickingMode = PickingMode.Ignore };
            TextoSitio.AddToClassList("buscador__sitio-texto"); TextoSitio.AddToClassList("t-body");
            CuadroSitio.Add(TextoSitio);
            BotonSitio = new Button(PulsarAnadirSitio) { name = "buscador-sitio-boton", text = this.textos(ClavesTexto.SitioCuadroAccion) };
            BotonSitio.AddToClassList("buscador__sitio-boton"); BotonSitio.AddToClassList("t-label");
            CuadroSitio.Add(BotonSitio);
            CuadroSitio.style.display = DisplayStyle.None;
            Panel.Add(CuadroSitio);
            // Las filas se crean al buscar: la escala de fuente se les aplica al disponerse
            Resultados.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(Resultados, EscalaFuente.Sistema));
            MostrarResultados(null);

            // Gestos: el dedo baja en la hoja (fase de bajada, antes que el campo y la lista). Mover, soltar y cancelar
            // se escuchan también fuera de ella mientras dura el gesto (EscuchaGesto): el dedo puede salir de la cápsula
            // (56 dp) antes de los 6 dp del arrastre y aun así la hoja lo sigue y se entera de que se suelta
            gesto = new EscuchaGesto(AlMover, AlSoltar, AlCancelar);
            RegisterCallback<PointerDownEvent>(AlBajar, TrickleDown.TrickleDown);
            RegisterCallback<DetachFromPanelEvent>(_ => TerminarAnimacion());
            // Con la fuente grande la línea crece: la cápsula plegada la sigue
            Linea.RegisterCallback<GeometryChangedEvent>(_ => MedirLinea());

            Aplicar();
        }

        // ───────────────────────── Medidas ─────────────────────────

        /// <summary>Alto (dp) del hueco donde va la hoja; lo da PantallaMapa al disponerse.</summary>
        public void Medir(float alto)
        {
            altoPanel = alto;
            Recalcular();
        }

        /// <summary>Zonas seguras de arriba (barra de estado) y abajo (barra de gestos), en dp.</summary>
        public void PonerZonaSegura(float arriba, float abajo)
        {
            seguraArriba = Mathf.Max(0f, arriba);
            seguraAbajo = Mathf.Max(0f, abajo);
            Recalcular();
        }

        bool Medida => !float.IsNaN(altoPanel) && altoPanel > 0f;

        /// <summary>Alto de la cápsula plegada: 56 dp, o más si la línea del campo crece con la fuente.</summary>
        public float AltoCapsula
        {
            get
            {
                float linea = float.IsNaN(altoLinea) ? Linea.layout.height : altoLinea;
                return float.IsNaN(linea) ? AltoCapsulaMin : Mathf.Max(AltoCapsulaMin, linea + 2f * Relleno);
            }
        }

        // La línea se redondea a píxeles según dónde esté la hoja (45,8 o 46,2 dp a 2,75): un cambio de un píxel no es que
        // la fuente crezca, y seguirlo movería la hoja, que volvería a cambiarlo, sin que la disposición acabara nunca
        float altoLinea = float.NaN;

        void MedirLinea()
        {
            float alto = Linea.layout.height;
            float pixel = Linea.scaledPixelsPerPoint > 0f ? 1f / Linea.scaledPixelsPerPoint : 1f;
            if (!float.IsNaN(altoLinea) && Mathf.Abs(alto - altoLinea) < 1.5f * pixel) return;
            altoLinea = alto;
            Recalcular();
        }

        /// <summary>Lo que ocupa abajo la cápsula plegada con su margen y la zona segura (dp).</summary>
        public float ReservaInferior => AltoCapsula + MargenAbajo + seguraAbajo;

        /// <summary>Borde superior (dp) de la cápsula plegada y de la hoja abierta del todo.</summary>
        public float TopPlegada => altoPanel - ReservaInferior;
        public float TopAbierta => seguraArriba + FisicaHoja.HuecoArriba;

        void Recalcular()
        {
            if (Medida) fisica.PonerAltoUtil(TopPlegada - TopAbierta);
            Aplicar();
        }

        /// <summary>Borde superior (dp) de la hoja con la fracción actual; NaN sin medida.</summary>
        public float Top => Medida ? TopPlegada - fisica.Fraccion * fisica.AltoUtil : float.NaN;

        /// <summary>Mezcla de cápsula (0) a hoja (1): s = min(1, k / 0,15).</summary>
        public static float Mezcla(float fraccion) => Mathf.Clamp01(fraccion / FisicaHoja.MezclaHasta);

        /// <summary>Pone la forma de la fracción actual: posición, márgenes, esquinas, relleno y clases.</summary>
        void Aplicar()
        {
            float k = FraccionVisual, s = Mezcla(k);
            float capsula = AltoCapsula;
            style.left = MargenLado * (1f - s);
            style.right = MargenLado * (1f - s);
            style.bottom = (MargenAbajo + seguraAbajo) * (1f - s);
            if (Medida)
            {
                style.top = TopPlegada - k * fisica.AltoUtil;
                style.height = StyleKeyword.Null;
            }
            else
            {
                // Antes de la primera disposición: la cápsula, anclada abajo
                style.top = StyleKeyword.Null;
                style.height = capsula;
            }
            float radioPildora = capsula / 2f;
            float arriba = Mathf.Lerp(radioPildora, RadioHoja, s), abajo = Mathf.Lerp(radioPildora, 0f, s);
            style.borderTopLeftRadius = arriba;
            style.borderTopRightRadius = arriba;
            style.borderBottomLeftRadius = abajo;
            style.borderBottomRightRadius = abajo;
            style.paddingTop = Mathf.Lerp(Relleno, RellenoArriba, s);
            style.paddingBottom = Mathf.Lerp(Relleno, seguraAbajo, s);
            style.paddingLeft = Mathf.Lerp(Relleno, RellenoLado, s);
            style.paddingRight = Mathf.Lerp(Relleno, RellenoLado, s);
            EnableInClassList(ClaseAbierta, s >= 1f);
            EnableInClassList(ClaseArrastrando, fisica.Arrastrando);
        }

        // ───────────────────────── Abrir y plegar ─────────────────────────

        /// <summary>Salida cúbica, sin sobrepasar la parada.</summary>
        internal static float Curva(float t)
        {
            float resto = 1f - Mathf.Clamp01(t);
            return 1f - resto * resto * resto;
        }

        /// <summary>Recorrido en fracción de hoja: entre 220 y 380 ms.</summary>
        internal static float DuracionMs(float distancia) => 220f + 160f * Mathf.Clamp01(Mathf.Abs(distancia));

        void AnimarHastaParada()
        {
            if (SinTransicion || Mathf.Approximately(fraccionVisual, fisica.Fraccion))
            {
                TerminarAnimacion();
                return;
            }
            origenAnimacion = fraccionVisual;
            destinoAnimacion = fisica.Fraccion;
            duracionAnimacionMs = DuracionMs(destinoAnimacion - origenAnimacion);
            inicioAnimacionMs = Time.realtimeSinceStartupAsDouble * 1000.0;
            animando = true;
            AddToClassList(ClaseAnimando);
            Aplicar();
            if (relojAnimacion == null) relojAnimacion = schedule.Execute(TickAnimacion).Every(16);
            else relojAnimacion.Resume();
        }

        void TickAnimacion() => AvanzarAnimacion(Time.realtimeSinceStartupAsDouble * 1000.0 - inicioAnimacionMs);

        /// <summary>Mismo paso del reloj, con tiempo transcurrido explícito para pruebas sin esperas.</summary>
        internal void AvanzarAnimacion(double transcurridoMs)
        {
            if (!animando) return;
            if (SinTransicion || transcurridoMs >= duracionAnimacionMs)
            {
                TerminarAnimacion();
                return;
            }
            fraccionVisual = Mathf.Lerp(origenAnimacion, destinoAnimacion, Curva((float)(transcurridoMs / duracionAnimacionMs)));
            Aplicar();
        }

        void DetenerAnimacion()
        {
            relojAnimacion?.Pause();
            animando = false;
            RemoveFromClassList(ClaseAnimando);
        }

        /// <summary>Dibuja la parada lógica y detiene el reloj; no repite eventos ni pide foco.</summary>
        internal void TerminarAnimacion()
        {
            fraccionVisual = fisica.Fraccion;
            Aplicar();
            DetenerAnimacion();
        }

        void InterrumpirAnimacion()
        {
            if (!animando) return;
            // Conserva exactamente lo último dibujado, sin avanzar el reloj al tocar.
            fisica.Poner(fraccionVisual);
            DetenerAnimacion();
        }

        /// <summary>Abre la hoja del todo (sin gesto).</summary>
        public void Abrir()
        {
            fisica.Poner(1f);
            TerminarAnimacion();
        }

        /// <summary>Deja la hoja en esa fracción (sin gesto; la captura la deja a media altura).</summary>
        public void Poner(float fraccion)
        {
            fisica.Poner(fraccion);
            TerminarAnimacion();
        }

        /// <summary>
        /// Pliega la hoja en la cápsula: quita el foco del campo (y el teclado). El texto y los resultados se quedan
        /// (decisión del 19/11/2026): al volver a abrirla siguen ahí.
        /// </summary>
        public void Plegar()
        {
            SoltarPuntero();
            fisica.Cancelar();
            fisica.Poner(0f);
            QuitarFoco();
            TerminarAnimacion();
        }

        // ───────────────────────── Búsqueda (historia 2.3) ─────────────────────────

        /// <summary>Pone ese texto en el campo y avisa como si se hubiera tecleado (TextoCambiado).</summary>
        public void Escribir(string texto)
        {
            texto ??= string.Empty;
            if (Campo.value == texto) return;
            Campo.SetValueWithoutNotify(texto);
            AlCambiarTexto();
        }

        /// <summary>Lo que hace tocar "Buscar como dirección": avisa a PantallaMapa (si el botón se ve).</summary>
        public void PulsarBuscarDireccion()
        {
            if (BuscarDireccionVisible) BuscarComoDireccionPedido?.Invoke();
        }

        /// <summary>Lo que hace tocar la X de la cabecera de la lista "cerca": avisa a PantallaMapa (si se ve la lista).</summary>
        public void PulsarQuitarCategoria()
        {
            if (MostrandoCerca) CategoriaQuitada?.Invoke();
        }

        /// <summary>Lo que hace tocar un chip (su categoría) o "Encuentra cerca" (null): avisa a PantallaMapa.</summary>
        public void ElegirCategoria(CategoriaPoi? categoria)
        {
            if (MostrandoCategorias) CategoriaElegida?.Invoke(categoria);
        }

        /// <summary>La X: vacía el campo; vuelven las categorías.</summary>
        public void BorrarTexto() => Escribir(string.Empty);

        void AlCambiarTexto()
        {
            Favoritos.Mostrar(MostrandoCategorias && !HayTexto);
            Borrar.style.display = HayTexto ? DisplayStyle.Flex : DisplayStyle.None;
            TextoCambiado?.Invoke(Campo.value);
        }

        IReadOnlyList<ResultadoBusqueda> localesPintados; // la lista de locales que tienen fila ahora
        int filasLocales;                                 // cuántas de las filas son locales (van primero)

        /// <summary>
        /// Pinta los resultados. Sin texto que buscar (EnBusqueda falso) vuelven los chips y "Encuentra cerca"; con
        /// texto, los locales (lugares y puntos), las calles guardadas (spec buscar-calles-guardadas) y detrás las
        /// direcciones (historia 2.3, parte 2) o, si no hay ninguna fila, "No hay resultados". La lista vuelve arriba solo
        /// si cambian los locales: las calles y direcciones que llegan después se añaden debajo sin mover lo que el
        /// usuario está mirando.
        /// </summary>
        /// <param name="direcciones">Direcciones del geocodificador para el texto actual; null si aún no hay.</param>
        /// <param name="sinConexion">Las direcciones han fallado: se ve "Las direcciones necesitan conexión".</param>
        /// <param name="ofrecerDireccion">Se puede "Buscar como dirección": el botón sale si no hay ninguna fila.</param>
        /// <param name="arriba">Devolver la lista arriba (falso al añadir solo direcciones).</param>
        /// <param name="mensaje">Texto sin filas en lugar de "No hay resultados" (historia 2.5, parte 2: "Comprobando el
        /// enlace…" o el de enlace no reconocido); con él no se ofrece "Buscar como dirección".</param>
        /// <param name="calles">Calles guardadas para el texto actual, debajo de los locales; null si no hay.</param>
        /// <param name="buscando">Las calles guardadas aún se están buscando: sin filas no se dice que no hay resultados.</param>
        public void MostrarResultados(IReadOnlyList<ResultadoBusqueda> resultados, IReadOnlyList<ResultadoBusqueda> direcciones = null,
            bool sinConexion = false, bool ofrecerDireccion = false, bool arriba = true, string mensaje = null,
            IReadOnlyList<ResultadoBusqueda> calles = null, bool buscando = false)
        {
            // Mismos locales (llegan solo calles o direcciones): sus filas se quedan, para no perder el foco de TalkBack
            // ni la pulsación; las de calles y direcciones, que van detrás, también si siguen en la lista
            bool mismosLocales = EnBusqueda && MostrandoResultados && resultados != null && ReferenceEquals(resultados, localesPintados);
            if (!mismosLocales)
            {
                EscalaFuente.Olvidar(Resultados); // las filas viejas se van: sus tamaños guardados también
                Resultados.Clear();
                filas.Clear();
                localesPintados = null;
                filasLocales = 0;
            }
            DireccionesVisibles = 0;
            MostrandoCerca = false;
            SinResultados.text = mensaje ?? textos(ClavesTexto.BuscadorSinResultados);
            MostrandoResultados = EnBusqueda;
            if (MostrandoResultados)
            {
                if (!mismosLocales && resultados != null)
                {
                    foreach (var r in resultados) AnadirFila(r);
                    localesPintados = resultados;
                    filasLocales = filas.Count;
                }
                PintarDetras(calles, direcciones);
            }
            SinResultadosVisible = MostrandoResultados && filas.Count == 0 && !buscando;
            BuscarDireccionVisible = SinResultadosVisible && ofrecerDireccion && mensaje == null;
            AvisoDireccionesVisible = MostrandoResultados && sinConexion;
            PonerVisibilidad(MostrandoResultados);
            if (arriba) Panel.scrollOffset = Vector2.zero;
        }

        /// <summary>
        /// Pinta la lista "cerca" de una categoría (historia 2.4) en lugar de los chips y "Encuentra cerca": la cabecera
        /// con el título (y "desde el centro del mapa" si no hay posición del usuario) y las filas, como las de la
        /// búsqueda. Sin filas, <paramref name="vacio"/> ("No hay gasolineras cerca") sin "Buscar como dirección".
        /// La lista vuelve arriba. La quita MostrarResultados (al escribir o al quitar la categoría).
        /// </summary>
        public void MostrarCerca(string titulo, bool desdeCentro, IReadOnlyList<ResultadoBusqueda> resultados, string vacio)
        {
            EscalaFuente.Olvidar(Resultados); // las filas viejas se van: sus tamaños guardados también
            Resultados.Clear();
            filas.Clear();
            localesPintados = null;
            filasLocales = 0;
            DireccionesVisibles = 0;
            MostrandoResultados = false;
            MostrandoCerca = true;
            if (resultados != null) foreach (var r in resultados) AnadirFila(r);
            TituloCerca.text = titulo ?? "";
            DesdeCentro.style.display = desdeCentro ? DisplayStyle.Flex : DisplayStyle.None;
            SinResultados.text = vacio ?? textos(ClavesTexto.BuscadorSinResultados);
            SinResultadosVisible = filas.Count == 0;
            BuscarDireccionVisible = false;
            AvisoDireccionesVisible = false;
            PonerVisibilidad(lista: true);
            Panel.scrollOffset = Vector2.zero;
        }

        /// <summary>Enseña la lista (resultados o "cerca") o las categorías, con el estado ya calculado.</summary>
        void PonerVisibilidad(bool lista)
        {
            var categorias = lista ? DisplayStyle.None : DisplayStyle.Flex;
            FilaChips.style.display = categorias;
            Favoritos.Mostrar(!lista && !HayTexto);
            Cerca.style.display = categorias;
            CabeceraCerca.style.display = MostrandoCerca ? DisplayStyle.Flex : DisplayStyle.None;
            Resultados.style.display = lista ? DisplayStyle.Flex : DisplayStyle.None;
            FilaSinResultados.style.display = SinResultadosVisible ? DisplayStyle.Flex : DisplayStyle.None;
            SinResultados.style.display = SinResultadosVisible ? DisplayStyle.Flex : DisplayStyle.None;
            BuscarDireccion.style.display = BuscarDireccionVisible ? DisplayStyle.Flex : DisplayStyle.None;
            AvisoDirecciones.style.display = AvisoDireccionesVisible ? DisplayStyle.Flex : DisplayStyle.None;
            PintarSitio();
            Borrar.style.display = HayTexto ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Detrás de los locales, las calles y las direcciones: las filas que siguen en la lista se conservan (con su foco
        /// y su pulsación) aunque cambien de orden, las que sobran se quitan y las nuevas se ponen en su sitio.
        /// </summary>
        void PintarDetras(IReadOnlyList<ResultadoBusqueda> calles, IReadOnlyList<ResultadoBusqueda> direcciones)
        {
            var detras = new List<ResultadoBusqueda>();
            if (calles != null) foreach (var r in calles) if (r != null) detras.Add(r);
            int antes = detras.Count;
            if (direcciones != null) foreach (var r in direcciones) if (r != null) detras.Add(r);
            DireccionesVisibles = detras.Count - antes;

            var siguen = new HashSet<ResultadoBusqueda>(detras);
            for (int i = filas.Count - 1; i >= filasLocales; i--)
                if (!siguen.Contains(filas[i].Resultado)) QuitarFila(i);
            for (int i = 0; i < detras.Count; i++)
            {
                int pos = filasLocales + i;
                int esta = filas.FindIndex(Math.Min(pos, filas.Count), f => ReferenceEquals(f.Resultado, detras[i]));
                if (esta < 0) AnadirFila(detras[i], pos);
                else if (esta > pos)
                {
                    var fila = filas[esta];
                    fila.PlaceBehind(filas[pos]); // se mueve sin salir de la lista: no pierde el foco ni la pulsación
                    filas.RemoveAt(esta);
                    filas.Insert(pos, fila);
                }
            }
            while (filas.Count > filasLocales + detras.Count) QuitarFila(filas.Count - 1);
        }

        void QuitarFila(int i)
        {
            EscalaFuente.Olvidar(filas[i]);
            Resultados.Remove(filas[i]);
            filas.RemoveAt(i);
        }

        bool AnadirFila(ResultadoBusqueda r, int pos = -1)
        {
            if (r == null) return false;
            var fila = new FilaResultado(r, x => ResultadoElegido?.Invoke(x), textos);
            // Si la lista mide lo mismo que antes, Resultados no recibe GeometryChanged: cada fila se escala sola
            fila.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(fila, EscalaFuente.Sistema));
            if (pos < 0) pos = filas.Count;
            filas.Insert(pos, fila);
            Resultados.Insert(pos, fila);
            return true;
        }

        /// <summary>Muestra u oculta la cápsula (oculta mientras la ficha está abierta).</summary>
        public void Mostrar(bool visible)
        {
            Visible = visible;
            if (!visible)
            {
                SoltarPuntero();
                fisica.Cancelar(); // un gesto a medias no deja la hoja sin responder
                TerminarAnimacion();
            }
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void PulsarAvatar() => AvatarPulsado?.Invoke();

        /// <summary>El avatar con la letra del usuario (sesión, historia 3.3) o, con null o vacía, el glifo genérico.</summary>
        /// <param name="conSesion">Con sesión va en el color de acento, también sin letra.</param>
        public void PonerSesion(bool conSesion, string inicial)
        {
            conSesionAvatar = conSesion;
            inicialAvatar = inicial;
            PintarAvatar();
        }

        /// <summary>La foto de la cuenta (historia 3.5) en lugar de la letra; null: la letra (o el glifo).</summary>
        public void PonerFoto(Texture2D foto)
        {
            fotoAvatar = foto;
            PintarAvatar();
        }

        /// <summary>Con sesión se ve la foto.</summary>
        public bool ConFoto => conSesionAvatar && fotoAvatar != null;

        void PintarAvatar()
        {
            bool conFoto = ConFoto;
            bool letra = conSesionAvatar && !conFoto && !string.IsNullOrEmpty(inicialAvatar);
            Avatar.EnableInClassList(ClaseAvatarSesion, conSesionAvatar);
            Inicial.text = letra ? inicialAvatar : "";
            Inicial.style.display = letra ? DisplayStyle.Flex : DisplayStyle.None;
            glifoAvatar.style.display = letra || conFoto ? DisplayStyle.None : DisplayStyle.Flex;
            FotoAvatar.style.backgroundImage = conFoto ? new StyleBackground(fotoAvatar) : new StyleBackground(StyleKeyword.None);
            FotoAvatar.style.display = conFoto ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public const string ClaseAvatarSesion = "buscador__avatar--sesion";
        public const string ClaseAvatarNivel = "buscador__avatar--nivel";

        /// <summary>
        /// El anillo de XP y el número de nivel (historia 4.11, parte 3); null: el avatar de siempre. Con
        /// <paramref name="sinAnimar"/> («reducir animaciones») salta al valor final.
        /// </summary>
        public void PonerNivel(Nivel? nivel, bool sinAnimar)
        {
            Avatar.EnableInClassList(ClaseAvatarNivel, nivel != null);
            Anillo.Poner(nivel, sinAnimar);
        }

        /// <summary>El nivel que enseña el avatar; null sin anillo.</summary>
        public Nivel? NivelAvatar => Anillo.Destino;

        void EnfocarCampo()
        {
            TecladoPedido = true;
            if (Campo.panel != null) Campo.Focus();
        }

        void QuitarFoco()
        {
            TecladoPedido = false;
            if (Campo.panel != null) Campo.Blur();
        }

        // ───────────────────────── Gestos ─────────────────────────

        /// <summary>Baja el dedo en ese punto (dp del panel); <paramref name="enLista"/> si fue en la lista de la hoja.</summary>
        public void Bajar(Vector2 punto, double ms, bool enLista = false)
        {
            InterrumpirAnimacion();
            fisica.Bajar(punto, ms, enLista, Panel.scrollOffset.y);
        }

        /// <summary>Mueve el dedo; al pasar a arrastre quita el foco del campo y avisa de que se despliega.</summary>
        public void Mover(Vector2 punto, double ms)
        {
            bool antes = fisica.Arrastrando;
            if (!fisica.Mover(punto, ms)) return;
            if (!antes)
            {
                QuitarFoco(); // un arrastre nunca saca el teclado
                Desplegando?.Invoke();
            }
            Aplicar();
        }

        /// <summary>
        /// Suelta el dedo: toque (abre del todo y enfoca el campo) o arrastre (a la parada de FisicaHoja; el arrastre
        /// ya quitó el foco al empezar, y en las tres paradas se conservan lo escrito y los resultados).
        /// </summary>
        public FisicaHoja.Suelta Soltar(double ms)
        {
            fraccionVisual = FraccionVisual;
            var r = fisica.Soltar(ms);
            if (r.EsToque || r.FueArrastre) AnimarHastaParada();
            if (r.EsToque)
            {
                Desplegando?.Invoke();
                EnfocarCampo();
            }
            else if (r.FueArrastre && r.Destino == DestinoHoja.Plegada)
                QuitarFoco(); // el texto y los resultados se quedan
            Aplicar();
            return r;
        }

        void AlBajar(PointerDownEvent e)
        {
            if (!Visible) return;
            bool raton = e.pointerType == UnityEngine.UIElements.PointerType.mouse;
            if (raton && e.button != 0) return;
            var objetivo = e.target as VisualElement;
            // El avatar y la X (que se ve también en la cápsula plegada) no despliegan ni arrastran
            // (y no frenan la animación: sin gesto que la termine, la hoja se quedaría a medias)
            if (Dentro(objetivo, Avatar) || Dentro(objetivo, Borrar)) return;
            InterrumpirAnimacion();
            // Un gesto anterior que no llegó a soltarse (otro dedo o el mismo) no bloquea la hoja: empieza uno nuevo
            if (fisica.Pulsado) { SoltarPuntero(); fisica.Cancelar(); Aplicar(); }
            puntero = e.pointerId;
            gesto.Empezar(this, objetivo);
            // Con el dedo el campo se enfocaría (y saldría el teclado) ya al bajarlo, también al empezar un arrastre: lo
            // enfoca Soltar si es un toque. Enfocado ya, el toque es del campo (mover el cursor)
            if (!raton && Dentro(objetivo, Campo) && !CampoEnfocado)
            {
                panel?.focusController.IgnoreEvent(e);
                e.StopPropagation();
            }
            Bajar(e.position, e.timestamp, Dentro(objetivo, Panel));
        }

        bool CampoEnfocado => Dentro(panel?.focusController.focusedElement as VisualElement, Campo);

        readonly EscuchaGesto gesto;

        void AlMover(PointerMoveEvent e)
        {
            if (e.pointerId != puntero || !fisica.Pulsado) return;
            bool antes = fisica.Arrastrando;
            Mover(e.position, e.timestamp);
            if (!fisica.Arrastrando) return;
            // Desde aquí el gesto es de la hoja: ni el campo (no saca el teclado) ni la lista reciben más
            if (!antes) this.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void AlSoltar(PointerUpEvent e)
        {
            if (e.pointerId != puntero) return;
            bool arrastre = fisica.Arrastrando;
            SoltarPuntero();
            Soltar(e.timestamp);
            if (arrastre) e.StopPropagation();
        }

        void AlCancelar(PointerCancelEvent e)
        {
            if (e.pointerId != puntero) return;
            bool arrastre = fisica.Arrastrando;
            SoltarPuntero();
            if (arrastre) Soltar(e.timestamp); // la hoja va a su destino, como al soltar
            else fisica.Cancelar();
        }

        void SoltarPuntero()
        {
            if (puntero >= 0 && this.HasPointerCapture(puntero)) this.ReleasePointer(puntero);
            puntero = -1;
            gesto.Terminar();
        }

        static bool Dentro(VisualElement e, VisualElement contenedor)
        {
            for (; e != null; e = e.parent) if (e == contenedor) return true;
            return false;
        }

        // ───────────────────────── Dibujo ─────────────────────────

        /// <summary>Vuelve a dibujar los glifos (el color cambia con el tema).</summary>
        public void Repintar()
        {
            foreach (var g in glifos) g.MarkDirtyRepaint();
            foreach (var f in filas) f.Repintar();
        }

        VisualElement Glifo(string glifo, string nombre, string clase)
        {
            var e = Nuevo(nombre, clase);
            e.generateVisualContent += mgc => IconosLugar.Dibujar(mgc.painter2D, glifo, e.contentRect, e.resolvedStyle.color);
            e.RegisterCallback<GeometryChangedEvent>(_ => e.MarkDirtyRepaint());
            glifos.Add(e);
            return e;
        }

        /// <summary>Clave del nombre del chip de cada categoría ("Restaurantes").</summary>
        /// <summary>Clave de lo que no hay en "No hay {0} cerca" para esa categoría; null si no es un chip.</summary>
        public static string ClaveNombreCerca(CategoriaPoi categoria)
        {
            switch (categoria)
            {
                case CategoriaPoi.Comer: return ClavesTexto.CercaNombreComer;
                case CategoriaPoi.Bares: return ClavesTexto.CercaNombreBares;
                case CategoriaPoi.Super: return ClavesTexto.CercaNombreSuper;
                case CategoriaPoi.Farmacia: return ClavesTexto.CercaNombreFarmacia;
                case CategoriaPoi.Gasolina: return ClavesTexto.CercaNombreGasolina;
                case CategoriaPoi.Deporte: return ClavesTexto.CercaNombreDeporte;
                case CategoriaPoi.Salud: return ClavesTexto.CercaNombreSalud;
                case CategoriaPoi.Cultura: return ClavesTexto.CercaNombreCultura;
                default: return null;
            }
        }

        public static string ClaveCategoria(CategoriaPoi categoria)
        {
            switch (categoria)
            {
                case CategoriaPoi.Comer: return ClavesTexto.BuscadorComer;
                case CategoriaPoi.Bares: return ClavesTexto.BuscadorBares;
                case CategoriaPoi.Super: return ClavesTexto.BuscadorSuper;
                case CategoriaPoi.Farmacia: return ClavesTexto.BuscadorFarmacia;
                case CategoriaPoi.Gasolina: return ClavesTexto.BuscadorGasolina;
                case CategoriaPoi.Deporte: return ClavesTexto.BuscadorDeporte;
                case CategoriaPoi.Salud: return ClavesTexto.BuscadorSalud;
                case CategoriaPoi.Cultura: return ClavesTexto.BuscadorCultura;
                default: return null;
            }
        }

        /// <summary>Sufijo de la clase del color del icono (--color-poi-&lt;categoría&gt;).</summary>
        public static string Nombre(CategoriaPoi categoria) => categoria.ToString().ToLowerInvariant();

        static VisualElement Nuevo(string nombre, string clase)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            e.AddToClassList(clase);
            return e;
        }
    }
}
