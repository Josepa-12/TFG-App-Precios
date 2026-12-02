using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Lo que se ve de Ajustes: la pantalla con las secciones o el aviso de privacidad completo.</summary>
    public enum VistaAjustes { Ajustes, Aviso }

    /// <summary>
    /// Una sección de Ajustes (historia 3.5, parte 2): título y una tarjeta que llena quien la registra con las piezas de
    /// PantallaAjustes (Segmentado, Estado, Fila, Texto…), así otras épicas añaden la suya (PantallaMapa.RegistrarSeccionAjustes)
    /// sin tocar la pantalla. Van por su orden; las siete propias usan 100, 200… 700.
    /// </summary>
    public sealed class SeccionAjustes
    {
        /// <param name="claveTitulo">Clave del texto del título (se enseña en mayúsculas).</param>
        /// <param name="llenar">Pone lo de la tarjeta (el segundo argumento) con las piezas de la pantalla.</param>
        public SeccionAjustes(string claveTitulo, int orden, Action<PantallaAjustes, VisualElement> llenar)
        {
            ClaveTitulo = claveTitulo ?? throw new ArgumentNullException(nameof(claveTitulo));
            Llenar = llenar ?? throw new ArgumentNullException(nameof(llenar));
            Orden = orden;
        }

        public string ClaveTitulo { get; }
        public int Orden { get; }
        public Action<PantallaAjustes, VisualElement> Llenar { get; }
    }

    /// <summary>
    /// Ajustes de la app (historia 3.5, parte 2; FR58, UX-DR19; maqueta A del 25/11/2026): una sola pantalla «‹ Ajustes»
    /// con siete secciones en tarjetas (Apariencia, Navegación y voz, Notificaciones, Privacidad y ubicación,
    /// Accesibilidad, Idioma y Ayuda) y las opciones en segmentados de dos o tres; el aviso de privacidad es la única
    /// subpantalla. Se abre desde el perfil, encima de él; la pone, la sigue y la quita PantallaMapa. Nada se anima.
    /// </summary>
    public class PantallaAjustes : VisualElement
    {
        public const string ClaseGrande = "ajustes--grande";
        public const string ClaseElegida = "ajustes__opcion--elegida";

        readonly ServicioEvaluacion evaluacion;
        public FilaEvaluacion Evaluacion { get; private set; }
        readonly ServicioTema tema;
        readonly ServicioAjustes ajustes;
        readonly ServicioVoz voz;
        readonly INotificaciones notificaciones;
        readonly ServicioUbicacion ubicacion;
        readonly Func<string, string> textos;
        readonly List<PantallaBienvenida.ControlLector> controles = new List<PantallaBienvenida.ControlLector>();
        readonly List<Action> refrescos = new List<Action>();
        readonly List<(string clave, VisualElement tarjeta)> secciones = new List<(string, VisualElement)>();

        public VistaAjustes Vista { get; private set; }

        // ── Ajustes ──
        public VisualElement PaginaAjustes { get; }
        public VisualElement BotonAtras { get; }
        public Label Titulo { get; }
        public ScrollView Contenido { get; }
        public Segmentado Tema { get; private set; }
        public Segmentado ModoViaje { get; private set; }
        /// <summary>Indicaciones por voz; null sin voz.</summary>
        public Segmentado Voz { get; private set; }
        public Label EstadoNotificaciones { get; private set; }
        public Button ActivarNotificaciones { get; private set; }
        public Label EstadoUbicacion { get; private set; }
        public Button ActivarUbicacion { get; private set; }
        public Button FilaAviso { get; private set; }
        /// <summary>Sitio reservado para el consentimiento de la evaluación (historia 6.2): con interruptor de participación.</summary>
        public VisualElement HuecoEvaluacion { get; private set; }
        public Segmentado Reducir { get; private set; }
        public Label Version { get; private set; }
        public Label Correo { get; private set; }

        // ── Aviso ──
        public VisualElement PaginaAviso { get; }
        public VisualElement AtrasAviso { get; }
        public Label TituloAviso { get; }
        public ScrollView ContenidoAviso { get; }

        /// <summary>Atrás (o «‹») en Ajustes: se vuelve al perfil.</summary>
        public event Action Volver;
        /// <summary>Ha cambiado Vista.</summary>
        public event Action VistaCambiada;
        /// <summary>Ha cambiado lo que TalkBack dice de ese control (una opción elegida, un estado).</summary>
        public event Action<VisualElement> EtiquetaCambiada;
        public event Action EstructuraCambiada;

        /// <param name="voz">Sin él, no hay «Indicaciones por voz».</param>
        /// <param name="notificaciones">Sin él, no hay sección de notificaciones.</param>
        /// <param name="ubicacion">Sin él, la privacidad solo tiene el aviso.</param>
        /// <param name="version">La versión de la app (Application.version).</param>
        /// <param name="extra">Secciones de otras épicas.</param>
        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public PantallaAjustes(ServicioTema tema, ServicioAjustes ajustes, ServicioVoz voz = null, INotificaciones notificaciones = null,
            ServicioUbicacion ubicacion = null, string version = null, IEnumerable<SeccionAjustes> extra = null,
            Func<string, string> textos = null, ServicioEvaluacion evaluacion = null)
        {
            this.evaluacion = evaluacion;
            this.tema = tema ?? throw new ArgumentNullException(nameof(tema));
            this.ajustes = ajustes ?? throw new ArgumentNullException(nameof(ajustes));
            this.voz = voz;
            this.notificaciones = notificaciones;
            this.ubicacion = ubicacion;
            this.textos = textos ?? (c => Textos.T(c));
            name = "ajustes";
            AddToClassList("perfil"); // opaca y a pantalla completa, como el perfil
            AddToClassList("ajustes");
            pickingMode = PickingMode.Position;
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            PaginaAjustes = Pagina("ajustes-pagina", ClavesTexto.AjustesTitulo, out var atras, out var titulo, out var contenido);
            BotonAtras = atras;
            Titulo = titulo;
            Contenido = contenido;

            var todas = Propias(version).Concat((extra ?? Enumerable.Empty<SeccionAjustes>()).Where(s => s != null)).OrderBy(s => s.Orden);
            foreach (var s in todas)
            {
                var seccion = s;
                var cabeza = Etiqueta(Contenido, "ajustes-seccion-" + seccion.ClaveTitulo, "perfil__seccion", "t-titulo-menu",
                    this.textos(seccion.ClaveTitulo).ToUpperInvariant());
                Declarar(cabeza, () => this.textos(seccion.ClaveTitulo));
                var tarjeta = Nuevo(Contenido, "ajustes-tarjeta-" + seccion.ClaveTitulo, "ajustes__tarjeta");
                seccion.Llenar(this, tarjeta);
                secciones.Add((seccion.ClaveTitulo, tarjeta));
            }
            Declarar(BotonAtras, () => this.textos(ClavesTexto.BienvenidaAtras), () => Atras());

            // El aviso completo, el mismo de la bienvenida
            PaginaAviso = Pagina("ajustes-aviso", ClavesTexto.AvisoTitulo, out var atrasAviso, out var tituloAviso, out var contenidoAviso);
            AtrasAviso = atrasAviso;
            TituloAviso = tituloAviso;
            ContenidoAviso = contenidoAviso;
            bool EnAviso() => Vista == VistaAjustes.Aviso;
            controles.Add(Control(TituloAviso, () => TituloAviso.text, null, EnAviso));
            foreach (var texto in AvisoPrivacidad.Poner(ContenidoAviso.contentContainer, this.textos).Textos)
            {
                var l = texto;
                controles.Add(Control(l, () => l.text, null, EnAviso));
            }
            controles.Add(Control(AtrasAviso, () => this.textos(ClavesTexto.BienvenidaAtras), () => Atras(), EnAviso));

            this.tema.Cambiado += AlCambiarTema;
            this.tema.PreferenciaCambiada += Actualizar;
            this.ajustes.Cambiado += Actualizar;
            if (this.voz != null) this.voz.ModoCambiado += AlCambiarVoz;
            if (this.notificaciones != null) this.notificaciones.Cambiado += Actualizar;
            if (this.ubicacion != null) this.ubicacion.Cambiado += Actualizar;

            this.Query<TextElement>().ForEach(t => t.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema)));
            Actualizar();
        }

        void AlCambiarTema(Tema _) => Actualizar();
        void AlCambiarVoz(ModoVoz _) => Actualizar();

        /// <summary>Deja de escuchar a los servicios (al quitarla).</summary>
        public void Olvidar()
        {
            Evaluacion?.Olvidar();
            tema.Cambiado -= AlCambiarTema;
            tema.PreferenciaCambiada -= Actualizar;
            ajustes.Cambiado -= Actualizar;
            if (voz != null) voz.ModoCambiado -= AlCambiarVoz;
            if (notificaciones != null) notificaciones.Cambiado -= Actualizar;
            if (ubicacion != null) ubicacion.Cambiado -= Actualizar;
        }

        // ───────────────────────── Las siete secciones (orden de FR58) ─────────────────────────

        IEnumerable<SeccionAjustes> Propias(string version)
        {
            yield return new SeccionAjustes(ClavesTexto.AjustesApariencia, 100, (p, t) =>
            {
                var b = p.Bloque(t);
                Tema = p.NuevoSegmentado(b, "ajustes-tema", ClavesTexto.AjustesTema,
                    new[] { ClavesTexto.AjustesSistema, ClavesTexto.AjustesClaro, ClavesTexto.AjustesOscuro },
                    () => (int)tema.Preferencia, i => tema.Elegir((PreferenciaTema)i));
            });
            yield return new SeccionAjustes(ClavesTexto.AjustesNavegacion, 200, (p, t) =>
            {
                ModoViaje = p.NuevoSegmentado(p.Bloque(t), "ajustes-modo", ClavesTexto.AjustesIrPorDefecto,
                    new[] { ClavesTexto.FichaModoCoche, ClavesTexto.FichaModoPie },
                    () => ajustes.ModoViaje == Dominio.ModoViaje.APie ? 1 : 0,
                    i => ajustes.ElegirModoViaje(i == 1 ? Dominio.ModoViaje.APie : Dominio.ModoViaje.Coche));
                if (voz != null)
                    Voz = p.NuevoSegmentado(p.Bloque(t), "ajustes-voz", ClavesTexto.AjustesVoz,
                        new[] { ClavesTexto.AjustesVozTodo, ClavesTexto.AjustesVozImportante, ClavesTexto.AjustesVozNada },
                        () => (int)voz.Modo, i => voz.Elegir((ModoVoz)i));
            });
            if (notificaciones != null)
                yield return new SeccionAjustes(ClavesTexto.AjustesNotificaciones, 300, (p, t) =>
                {
                    var b = p.Bloque(t);
                    (EstadoNotificaciones, ActivarNotificaciones) = p.Estado(b, "ajustes-notificaciones",
                        () => textos(NotificacionesPermitidas ? ClavesTexto.AjustesNotificacionesSi : ClavesTexto.AjustesNotificacionesNo),
                        () => !NotificacionesPermitidas, ActivarLasNotificaciones, ClavesTexto.AjustesActivarNotificaciones);
                    p.Texto(b, "ajustes-notificaciones-para", "ajustes__ayuda", "t-meta", () => textos(ClavesTexto.AjustesNotificacionesPara));
                });
            yield return new SeccionAjustes(ClavesTexto.AjustesPrivacidad, 400, (p, t) =>
            {
                if (ubicacion != null)
                    (EstadoUbicacion, ActivarUbicacion) = p.Estado(p.Bloque(t), "ajustes-ubicacion", () => textos(ClaveUbicacion()),
                        () => !UbicacionPermitida, ActivarLaUbicacion, ClavesTexto.AjustesActivarUbicacion);
                FilaAviso = p.Fila(t, "ajustes-fila-aviso", ClavesTexto.AvisoTitulo, () => Ir(VistaAjustes.Aviso));
                HuecoEvaluacion = Nuevo(t, "ajustes-hueco-evaluacion", "ajustes__hueco-evaluacion");
                if (evaluacion != null)
                {
                    Evaluacion = new FilaEvaluacion(evaluacion, textos, interruptor: true);
                    HuecoEvaluacion.Add(Evaluacion);
                    controles.Add(Evaluacion.Control(() => Vista == VistaAjustes.Ajustes));
                    Declarar(Evaluacion.Explicacion, () => Evaluacion.Explicacion.text);
                    Evaluacion.EtiquetaCambiada += e => EtiquetaCambiada?.Invoke(e);
                }
            });
            yield return new SeccionAjustes(ClavesTexto.AjustesAccesibilidad, 500, (p, t) =>
            {
                var b = p.Bloque(t);
                Reducir = p.NuevoSegmentado(b, "ajustes-reducir", ClavesTexto.AjustesReducir,
                    new[] { ClavesTexto.AjustesSistema, ClavesTexto.AjustesSi, ClavesTexto.AjustesNo },
                    () => (int)ajustes.Reducir, i => ajustes.ElegirReducir((ReducirAnimaciones)i));
                p.Texto(b, "ajustes-reducir-para", "ajustes__ayuda", "t-meta", () => textos(ClavesTexto.AjustesReducirPara));
            });
            yield return new SeccionAjustes(ClavesTexto.AjustesIdioma, 600, (p, t) =>
            {
                var b = p.Bloque(t);
                p.Texto(b, "ajustes-idioma", "ajustes__nombre", "t-body", () => textos(ClavesTexto.AjustesEspanol));
                p.Texto(b, "ajustes-mas-idiomas", "ajustes__ayuda", "t-meta", () => textos(ClavesTexto.AjustesMasIdiomas));
            });
            yield return new SeccionAjustes(ClavesTexto.AjustesAyuda, 700, (p, t) =>
            {
                Version = p.Texto(p.Bloque(t), "ajustes-version", "ajustes__nombre", "t-body",
                    () => Textos.Formatear(textos(ClavesTexto.AjustesVersion), version ?? ""));
                var b = p.Bloque(t);
                var contacto = Etiqueta(b, "ajustes-contacto", "ajustes__ayuda-arriba", "t-meta", textos(ClavesTexto.AjustesContacto));
                Correo = Etiqueta(b, "ajustes-correo", "ajustes__nombre", "t-body", textos(ClavesTexto.AvisoCorreo));
                AvisoPrivacidad.Seleccionable(Correo);
                p.Declarar(Correo, () => contacto.text + ". " + Correo.text);
            });
        }

        /// <summary>Las notificaciones están permitidas.</summary>
        public bool NotificacionesPermitidas => notificaciones == null || notificaciones.Estado == Aplicacion.EstadoNotificaciones.Concedido;

        /// <summary>La ubicación tiene permiso y está encendida.</summary>
        public bool UbicacionPermitida =>
            ubicacion == null || ubicacion.Estado == Aplicacion.EstadoUbicacion.Buscando || ubicacion.Estado == Aplicacion.EstadoUbicacion.Activa;

        string ClaveUbicacion()
        {
            switch (ubicacion.Estado)
            {
                case Aplicacion.EstadoUbicacion.Apagada: return ClavesTexto.AjustesUbicacionApagada;
                case Aplicacion.EstadoUbicacion.SinPermiso:
                case Aplicacion.EstadoUbicacion.Denegado: return ClavesTexto.AjustesUbicacionNo;
                default: return ClavesTexto.AjustesUbicacionSi;
            }
        }

        /// <summary>«Activar» de las notificaciones: el diálogo de Android si aún puede preguntar; si no, los Ajustes del móvil.</summary>
        public void ActivarLasNotificaciones()
        {
            if (notificaciones == null || NotificacionesPermitidas) return;
            if (notificaciones.PuedePedir) notificaciones.PedirPermiso();
            else notificaciones.AbrirAjustes();
        }

        /// <summary>«Activar» de la ubicación: el diálogo si aún puede preguntar; si no (o con la del móvil apagada), los Ajustes.</summary>
        public void ActivarLaUbicacion()
        {
            if (ubicacion == null || UbicacionPermitida) return;
            if (ubicacion.Estado != Aplicacion.EstadoUbicacion.Apagada && ubicacion.PuedePedirPermiso) ubicacion.Permitir();
            else ubicacion.AbrirAjustes();
        }

        // ───────────────────────── Piezas (también para las secciones de otras épicas) ─────────────────────────

        /// <summary>Un bloque de la tarjeta (los siguientes, con una raya encima).</summary>
        public VisualElement Bloque(VisualElement tarjeta)
        {
            bool separado = tarjeta.childCount > 0;
            var b = Nuevo(tarjeta, tarjeta.name + "-bloque-" + tarjeta.childCount, "ajustes__bloque");
            b.EnableInClassList("ajustes__bloque--separado", separado);
            return b;
        }

        /// <summary>Nombre y un segmentado de dos o tres opciones; cada opción es un botón de TalkBack con su estado.</summary>
        public Segmentado NuevoSegmentado(VisualElement bloque, string nombre, string claveNombre, IReadOnlyList<string> clavesOpciones,
            Func<int> elegida, Action<int> elegir)
        {
            var titulo = Etiqueta(bloque, nombre + "-nombre", "ajustes__nombre", "t-body", textos(claveNombre));
            Declarar(titulo, () => titulo.text);
            var s = new Segmentado(nombre, titulo, clavesOpciones.Select(textos).ToList(), i =>
            {
                if (i == elegida()) return;
                elegir(i);
            });
            bloque.Add(s);
            for (int i = 0; i < s.Opciones.Count; i++)
            {
                var opcion = s.Opciones[i];
                int indice = i;
                controles.Add(new PantallaBienvenida.ControlLector
                {
                    Elemento = opcion, Etiqueta = () => opcion.text, Accion = opcion.Pulsar,
                    Visible = () => Vista == VistaAjustes.Ajustes, Seleccionado = () => elegida() == indice,
                });
            }
            refrescos.Add(() =>
            {
                int antes = s.Elegida;
                s.Marcar(elegida());
                if (antes != s.Elegida) foreach (var o in s.Opciones) EtiquetaCambiada?.Invoke(o);
            });
            return s;
        }

        /// <summary>Un estado en palabras y, si hace falta, «Activar» (con su etiqueta de TalkBack).</summary>
        public (Label estado, Button activar) Estado(VisualElement bloque, string nombre, Func<string> texto, Func<bool> conBoton,
            Action activar, string claveLector)
        {
            var fila = Nuevo(bloque, nombre + "-fila", "ajustes__estado");
            var estado = Etiqueta(fila, nombre + "-estado", "ajustes__nombre", "t-body", texto());
            var boton = new Button(activar) { name = nombre + "-activar", text = textos(ClavesTexto.AjustesActivar), focusable = true };
            boton.AddToClassList("ajustes__activar");
            boton.AddToClassList("t-label");
            fila.Add(boton);
            Declarar(estado, () => estado.text);
            controles.Add(Control(boton, () => textos(claveLector), activar, () => Vista == VistaAjustes.Ajustes && SeVe(boton)));
            refrescos.Add(() =>
            {
                string nuevo = texto();
                if (estado.text != nuevo) { estado.text = nuevo; EtiquetaCambiada?.Invoke(estado); }
                var mostrar = PantallaBienvenida.Ver(conBoton());
                bool cambio = boton.style.display.value != mostrar;
                boton.style.display = mostrar;
                if (cambio) EstructuraCambiada?.Invoke();
            });
            return (estado, boton);
        }

        /// <summary>Una fila que abre algo («Aviso de privacidad ›»).</summary>
        public Button Fila(VisualElement tarjeta, string nombre, string claveTexto, Action alPulsar)
        {
            var fila = new Button(alPulsar) { name = nombre, text = "", focusable = true };
            fila.AddToClassList("ajustes__fila");
            fila.EnableInClassList("ajustes__bloque--separado", tarjeta.childCount > 0);
            var texto = new Label(textos(claveTexto)) { name = nombre + "-texto", pickingMode = PickingMode.Ignore };
            texto.AddToClassList("ajustes__fila-texto");
            texto.AddToClassList("t-body");
            fila.Add(texto);
            var flecha = new IconoBienvenida(GlifoBienvenida.Atras);
            flecha.AddToClassList("ajustes__flecha");
            fila.Add(flecha);
            tarjeta.Add(fila);
            controles.Add(Control(fila, () => texto.text, alPulsar, () => Vista == VistaAjustes.Ajustes));
            return fila;
        }

        /// <summary>Un texto que TalkBack lee (sin acción).</summary>
        public Label Texto(VisualElement bloque, string nombre, string clase, string tipografia, Func<string> texto)
        {
            var l = Etiqueta(bloque, nombre, clase, tipografia, texto());
            Declarar(l, () => l.text);
            return l;
        }

        /// <summary>Añade un control al recorrido de TalkBack (en la pantalla de Ajustes).</summary>
        public void Declarar(VisualElement elemento, Func<string> etiqueta, Action accion = null) =>
            controles.Add(Control(elemento, etiqueta, accion, () => Vista == VistaAjustes.Ajustes));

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

        // Una página a pantalla completa: barra con «‹» y el título, y lo demás, que se desplaza
        VisualElement Pagina(string nombre, string claveTitulo, out VisualElement atras, out Label titulo, out ScrollView contenido)
        {
            var pagina = Nuevo(this, nombre, "perfil__pagina");
            var barra = Nuevo(pagina, nombre + "-cabecera", "perfil__barra");
            atras = new VisualElement { name = nombre + "-atras", focusable = true, pickingMode = PickingMode.Position };
            atras.AddToClassList("bienvenida__atras");
            atras.AddToClassList("perfil__atras");
            atras.Add(new IconoBienvenida(GlifoBienvenida.Atras));
            atras.AddManipulator(new Clickable(() => Atras()));
            atras.RegisterCallback<NavigationSubmitEvent>(_ => Atras());
            barra.Add(atras);
            titulo = Etiqueta(barra, nombre + "-titulo", "perfil__titulo", "t-title", textos(claveTitulo));
            contenido = new ScrollView(ScrollViewMode.Vertical)
            {
                name = nombre + "-contenido",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            contenido.AddToClassList("perfil__contenido");
            pagina.Add(contenido);
            return pagina;
        }

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta, Action accion, Func<bool> visible) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Accion = accion, Visible = visible };

        static bool SeVe(VisualElement e) => e.style.display.value != DisplayStyle.None;

        // ───────────────────────── Uso ─────────────────────────

        /// <summary>Lo que recorre TalkBack, en orden: el título, cada sección y «‹»; en el aviso, sus textos.</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            yield return Control(Titulo, () => Titulo.text, null, () => Vista == VistaAjustes.Ajustes);
            foreach (var c in controles) yield return c;
        }

        /// <summary>Los títulos de las secciones, en el orden en que se ven (claves).</summary>
        public IReadOnlyList<string> Secciones => secciones.Select(s => s.clave).ToList();

        /// <summary>La tarjeta de esa sección; null si no está.</summary>
        public VisualElement TarjetaDe(string claveTitulo) => secciones.FirstOrDefault(s => s.clave == claveTitulo).tarjeta;

        /// <summary>El título de lo que se ve (el foco va a él al cambiar de vista).</summary>
        public Label TituloVisto => Vista == VistaAjustes.Aviso ? TituloAviso : Titulo;

        public void Ir(VistaAjustes vista)
        {
            if (Vista == vista) return;
            Vista = vista;
            Actualizar();
            VistaCambiada?.Invoke();
        }

        /// <summary>Atrás de Android o «‹»: del aviso a Ajustes; de Ajustes, al perfil. Devuelve true (siempre lo gestiona).</summary>
        public bool Atras()
        {
            if (Vista == VistaAjustes.Aviso) Ir(VistaAjustes.Ajustes);
            else Volver?.Invoke();
            return true;
        }

        /// <summary>Enseña lo elegido y los permisos como están ahora (también al volver de los Ajustes del móvil).</summary>
        public void Actualizar()
        {
            foreach (var r in refrescos) r();
            bool antes = SeVe(PaginaAviso);
            PaginaAjustes.style.display = PantallaBienvenida.Ver(Vista == VistaAjustes.Ajustes);
            PaginaAviso.style.display = PantallaBienvenida.Ver(Vista == VistaAjustes.Aviso);
            if (Vista == VistaAjustes.Aviso && !antes) ContenidoAviso.scrollOffset = Vector2.zero;
        }

        /// <summary>Deja a la vista ese elemento de la página que se ve (foco de TalkBack).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            foreach (var pagina in new[] { Contenido, ContenidoAviso })
                if (elemento != null && pagina.panel != null && pagina.contentContainer.Contains(elemento)) pagina.ScrollTo(elemento);
        }

        /// <summary>Con el texto del sistema grande (≥ 140 %), los segmentados van en columna: nada se corta.</summary>
        public void PonerEscala(float escala) => EnableInClassList(ClaseGrande, escala >= PantallaBienvenida.EscalaGrande);

        /// <summary>Vuelve a dibujar los iconos (su color llega con el estilo del tema).</summary>
        public void Repintar() => this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa).</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            foreach (var pagina in new[] { PaginaAjustes, PaginaAviso })
            {
                pagina.style.paddingTop = Mathf.Max(0f, arriba);
                pagina.style.paddingLeft = Mathf.Max(0f, izquierda);
                pagina.style.paddingRight = Mathf.Max(0f, derecha);
                pagina.style.paddingBottom = Mathf.Max(0f, abajo);
            }
        }
    }

    /// <summary>Un segmentado de Ajustes: dos o tres opciones en fila (en columna con el texto grande); la elegida, en acento.</summary>
    public class Segmentado : VisualElement
    {
        readonly Action<int> alElegir;
        readonly List<OpcionSegmento> opciones = new List<OpcionSegmento>();

        public Label Nombre { get; }
        public IReadOnlyList<OpcionSegmento> Opciones => opciones;
        public int Elegida { get; private set; } = -1;

        public Segmentado(string nombre, Label titulo, IReadOnlyList<string> textos, Action<int> alElegir)
        {
            this.alElegir = alElegir;
            name = nombre;
            Nombre = titulo;
            AddToClassList("ajustes__segmentado");
            pickingMode = PickingMode.Ignore;
            for (int i = 0; i < textos.Count; i++)
            {
                int indice = i;
                var o = new OpcionSegmento(nombre + "-" + i, textos[i], () => this.alElegir(indice));
                o.EnableInClassList("ajustes__opcion--ultima", i == textos.Count - 1);
                opciones.Add(o);
                Add(o);
            }
        }

        public void Marcar(int indice)
        {
            Elegida = indice;
            for (int i = 0; i < opciones.Count; i++) opciones[i].EnableInClassList(PantallaAjustes.ClaseElegida, i == indice);
        }
    }

    /// <summary>Una opción de un segmentado (48 dp de alto).</summary>
    public class OpcionSegmento : Button
    {
        readonly Action alPulsar;

        public OpcionSegmento(string nombre, string texto, Action alPulsar) : base(alPulsar)
        {
            this.alPulsar = alPulsar;
            name = nombre;
            text = texto;
            focusable = true;
            AddToClassList("ajustes__opcion");
            AddToClassList("t-label");
        }

        public bool Elegida => ClassListContains(PantallaAjustes.ClaseElegida);

        public void Pulsar() => alPulsar?.Invoke();
    }
}
