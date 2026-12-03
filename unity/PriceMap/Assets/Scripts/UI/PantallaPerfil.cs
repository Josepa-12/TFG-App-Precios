using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Lo que se ve del perfil (historia 3.5): el perfil, la hoja «¿Cerrar sesión?» o un paso de borrar la cuenta.</summary>
    public enum VistaPerfil
    {
        Perfil,
        /// <summary>Hoja «¿Cerrar sesión?» encima del perfil.</summary>
        CerrarSesion,
        /// <summary>Paso 1 de borrar: qué se borra y qué no.</summary>
        Borrar,
        /// <summary>Paso 2 de borrar: «¿Seguro que quieres borrarla?» y confirmar con la cuenta.</summary>
        Confirmar,
        /// <summary>Hoja de la reputación (historia 5.4) encima del perfil: qué pesa y cuánto falta.</summary>
        Reputacion,
    }

    /// <summary>
    /// Una fila del perfil (historia 3.5): las épicas que lleguen después registran las suyas (PantallaMapa.RegistrarEntradaPerfil)
    /// sin tocar el perfil. Se agrupan por sección (título en mayúsculas); las secciones van por el orden más bajo de sus
    /// filas y las filas, por su orden. Las de la cuenta usan 1000 en adelante, para quedar al final.
    /// </summary>
    public sealed class EntradaPerfil
    {
        /// <param name="claveSeccion">Clave del texto del título de su sección.</param>
        /// <param name="claveTexto">Clave del texto de la fila.</param>
        /// <param name="accion">Lo que hace al tocarla, con el perfil a mano (p. ej. para abrir uno de sus pasos).</param>
        /// <param name="peligro">En rojo (borrar).</param>
        /// <param name="sinCuenta">Se ve también sin sesión; si no, solo con ella.</param>
        /// <param name="soloCliente">Solo con una cuenta de cliente (la tienda, historia 5.1b): ni sin sesión, ni sin tipo, ni con negocio.</param>
        /// <param name="punto">Si se da y devuelve true, la fila lleva un punto de aviso (historia 7.3) y TalkBack añade <paramref name="clavePunto"/>.</param>
        public EntradaPerfil(string claveSeccion, int orden, GlifoBienvenida icono, string claveTexto, Action<PantallaPerfil> accion,
            bool peligro = false, bool sinCuenta = false, bool soloCliente = false, Func<bool> punto = null, string clavePunto = null, bool soloNegocio = false, Func<bool> disponible = null)
        {
            Punto = punto;
            ClavePunto = clavePunto;
            SoloCliente = soloCliente; SoloNegocio = soloNegocio; Disponible = disponible;
            ClaveSeccion = claveSeccion ?? throw new ArgumentNullException(nameof(claveSeccion));
            ClaveTexto = claveTexto ?? throw new ArgumentNullException(nameof(claveTexto));
            Accion = accion ?? throw new ArgumentNullException(nameof(accion));
            Orden = orden;
            Icono = icono;
            Peligro = peligro;
            SinCuenta = sinCuenta;
        }

        public string ClaveSeccion { get; }
        public int Orden { get; }
        public GlifoBienvenida Icono { get; }
        public string ClaveTexto { get; }
        public Action<PantallaPerfil> Accion { get; }
        public bool Peligro { get; }
        public bool SinCuenta { get; }
        public bool SoloCliente { get; }
        public bool SoloNegocio { get; }
        public Func<bool> Disponible { get; }
        /// <summary>Si da true, la fila lleva un punto de aviso; null: nunca.</summary>
        public Func<bool> Punto { get; }
        /// <summary>Texto que TalkBack añade cuando hay punto.</summary>
        public string ClavePunto { get; }

        /// <summary>La sección «Cuenta»: «Cerrar sesión» y «Borrar cuenta» (en rojo).</summary>
        public static IReadOnlyList<EntradaPerfil> DeLaCuenta { get; } = new[]
        {
            new EntradaPerfil(ClavesTexto.PerfilSeccionCuenta, 1000, GlifoBienvenida.Salir, ClavesTexto.PerfilCerrarSesion,
                p => p.Ir(VistaPerfil.CerrarSesion)),
            new EntradaPerfil(ClavesTexto.PerfilSeccionCuenta, 1010, GlifoBienvenida.Papelera, ClavesTexto.PerfilBorrarCuenta,
                p => p.Ir(VistaPerfil.Borrar), peligro: true),
        };
    }

    /// <summary>
    /// El perfil (historia 3.5, parte 1; maqueta del 25/11/2026), a pantalla completa desde el avatar. Sin cuenta, la
    /// invitación a entrar; con ella, la cabecera (foto o inicial, nombre, correo y tipo de cuenta), un hueco reservado para
    /// el nivel y la reputación y las secciones de EntradaPerfil. Encima, la hoja «¿Cerrar sesión?»; en su lugar, los dos
    /// pasos de borrar la cuenta. Enseña el estado de ServicioCuentas y le manda lo que se pulsa; la pone, la sigue y la quita
    /// PantallaMapa. Nada se anima.
    /// </summary>
    public class PantallaPerfil : VisualElement
    {
        public const string ClasePeligro = "perfil__fila--peligro";
        public const string ClaseTeclado = "perfil--teclado";

        /// <summary>Lo que se espera (ms) tras soltar el campo antes de devolver el botón abajo (que no se mueva bajo el dedo).</summary>
        const long EsperaSinTeclado = 400;

        readonly ServicioCuentas servicio;
        readonly Func<string, string> textos;
        readonly List<(EntradaPerfil entrada, FilaPerfil fila)> filas = new List<(EntradaPerfil, FilaPerfil)>();
        readonly List<(VisualElement titulo, VisualElement lista, List<FilaPerfil> filas)> secciones =
            new List<(VisualElement, VisualElement, List<FilaPerfil>)>();
        Texture2D foto;
        bool campoEnfocado;

        public VistaPerfil Vista { get; private set; }

        // ── Perfil ──
        public VisualElement PaginaPerfil { get; }
        public VisualElement BotonAtras { get; }
        public Label Titulo { get; }
        public ScrollView Contenido { get; }
        /// <summary>Sin cuenta: avatar genérico, título, frase y «Entrar o crear cuenta».</summary>
        public VisualElement Invitacion { get; }
        public Label TituloInvitacion { get; }
        public Label ParaInvitacion { get; }
        public Button Entrar { get; }
        /// <summary>Con cuenta: avatar, nombre, correo y tipo.</summary>
        public VisualElement Cabecera { get; }
        public VisualElement Avatar { get; }
        public Label Inicial { get; }
        public VisualElement FotoAvatar { get; }
        public Label Nombre { get; }
        public Label Correo { get; }
        public Label Tipo { get; }
        /// <summary>Anillo de XP y número de nivel en el avatar, y la línea «Nivel N · p/150 XP» (historia 4.11, parte 3).</summary>
        public AnilloNivel Anillo { get; }
        public Label InsigniaNivel { get; }
        public Label NivelTexto { get; }
        /// <summary>Sitio reservado bajo la cabecera para lo que falta del progreso (reputación, épica 5): no se dibuja nada.
        /// El nivel (historia 4.11, parte 3) va en el avatar y en <see cref="NivelTexto"/>.</summary>
        public VisualElement HuecoProgreso { get; }
        /// <summary>Etiqueta de la reputación (historia 5.4), en <see cref="HuecoProgreso"/>, solo con cuenta de cliente.</summary>
        public EtiquetaReputacion Reputacion { get; }

        // ── Hoja de la reputación (historia 5.4) ──
        public VisualElement HojaReputacion { get; }
        public VisualElement TarjetaReputacion { get; }
        public Label TituloReputacion { get; }
        public Label PesoReputacion { get; }
        public Label NotaReputacion { get; }
        public VisualElement BarraReputacion { get; }
        public Label BarraTextoReputacion { get; }
        public Button CerrarReputacion { get; }
        /// <summary>Los tres escalones: Nueva, Fiable y Experta.</summary>
        public VisualElement[] EscalonesReputacion { get; } = new VisualElement[3];
        public Label[] EscalonTextos { get; } = new Label[3];
        public IconoReputacion[] EscalonIconos { get; } = new IconoReputacion[3];
        /// <summary>Aportes de la cuenta de cliente que se enseñan; null: sin reputación.</summary>
        public long? AportesVistos { get; private set; }

        // ── ¿Cerrar sesión? ──
        public VisualElement HojaCerrar { get; }
        public VisualElement TarjetaCerrar { get; }
        public Label TituloCerrar { get; }
        public Label ParaCerrar { get; }
        public Button ConfirmarCerrar { get; }
        public Button CancelarCerrar { get; }

        // ── Borrar, paso 1 ──
        public VisualElement PaginaBorrar { get; }
        public VisualElement AtrasBorrar { get; }
        public ScrollView ContenidoBorrar { get; }
        public Label TituloBorrar { get; }
        public Label SeBorra { get; }
        public Label SeBorraPara { get; }
        public Label NoSeBorra { get; }
        public Label NoSeBorraPara { get; }
        public Button Continuar { get; }
        public Button CancelarBorrar { get; }

        // ── Borrar, paso 2 ──
        public VisualElement PaginaConfirmar { get; }
        public VisualElement AtrasConfirmar { get; }
        public ScrollView ContenidoConfirmar { get; }
        public VisualElement IconoAviso { get; }
        public Label TituloConfirmar { get; }
        public Label ParaConfirmar { get; }
        /// <summary>Solo con correo: la contraseña para confirmar.</summary>
        public VisualElement GrupoContrasena { get; }
        public VisualElement CajaContrasena { get; }
        public TextField Contrasena { get; }
        public Button Ver { get; }
        /// <summary>El error del último intento.</summary>
        public Label Aviso { get; }
        public Button BorrarCuenta { get; }
        public Button CancelarConfirmar { get; }

        /// <summary>«Entrar o crear cuenta».</summary>
        public event Action EntrarPulsado;
        /// <summary>«Cerrar sesión» en la hoja.</summary>
        public event Action CerrarSesionPulsado;
        /// <summary>Atrás (o «‹») en el perfil: se vuelve al mapa.</summary>
        public event Action Volver;
        /// <summary>Ha cambiado Vista.</summary>
        public event Action VistaCambiada;
        /// <summary>Ha cambiado lo que TalkBack dice de ese control («Ver»).</summary>
        public event Action<VisualElement> EtiquetaCambiada;

        /// <param name="entradas">Las filas registradas (las de la cuenta, EntradaPerfil.DeLaCuenta, y las de otras épicas).</param>
        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public PantallaPerfil(ServicioCuentas servicio, IEnumerable<EntradaPerfil> entradas, Func<string, string> textos = null)
        {
            this.servicio = servicio ?? throw new ArgumentNullException(nameof(servicio));
            this.textos = textos ?? (c => Textos.T(c));
            name = "perfil";
            AddToClassList("perfil");
            pickingMode = PickingMode.Position; // opaca: tapa todo lo de debajo
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            // ── Perfil ──
            PaginaPerfil = Pagina("perfil-pagina", out var cabecera, out var atras, out var contenido);
            BotonAtras = atras;
            Contenido = contenido;
            Titulo = Texto(cabecera, "perfil-titulo", "perfil__titulo", "t-title", ClavesTexto.PerfilTitulo);

            Invitacion = Nuevo(Contenido, "perfil-invitacion", "perfil__tarjeta", "perfil__invitacion");
            var generico = Nuevo(Invitacion, "perfil-avatar-generico", "perfil__avatar-generico");
            var persona = new IconoBienvenida(GlifoBienvenida.Persona);
            persona.AddToClassList("perfil__avatar-glifo");
            generico.Add(persona);
            TituloInvitacion = Texto(Invitacion, "perfil-invitacion-titulo", "perfil__invitacion-titulo", "t-title", ClavesTexto.PerfilInvitacion);
            ParaInvitacion = Texto(Invitacion, "perfil-invitacion-para", "perfil__invitacion-para", "t-body", ClavesTexto.PerfilInvitacionPara);
            Entrar = PantallaBienvenida.NuevoBoton("perfil-entrar", this.textos(ClavesTexto.PerfilEntrar), PulsarEntrar, principal: true);
            HojaCuenta.Boton(Entrar);
            Entrar.AddToClassList("perfil__entrar");
            Invitacion.Add(Entrar);

            Cabecera = Nuevo(Contenido, "perfil-cabecera", "perfil__tarjeta", "perfil__cabecera");
            Avatar = Nuevo(Cabecera, "perfil-avatar", "perfil__avatar");
            InsigniaNivel = new Label { name = "perfil-insignia", pickingMode = PickingMode.Ignore };
            InsigniaNivel.AddToClassList("perfil__insignia");
            InsigniaNivel.AddToClassList("insignia-nivel");
            InsigniaNivel.AddToClassList(EscalaFuente.ClaseFija);
            Anillo = new AnilloNivel(InsigniaNivel) { name = "perfil-anillo" };
            Anillo.AddToClassList("perfil__anillo");
            Avatar.Add(Anillo);
            Nuevo(Avatar, "perfil-disco", "perfil__disco");
            Inicial = Texto(Avatar, "perfil-inicial", "perfil__inicial", "t-display", null);
            FotoAvatar = Nuevo(Avatar, "perfil-foto", "perfil__foto");
            Avatar.Add(InsigniaNivel);
            var datos = Nuevo(Cabecera, "perfil-datos", "perfil__datos");
            Nombre = Texto(datos, "perfil-nombre", "perfil__nombre", "t-title", null);
            Correo = Texto(datos, "perfil-correo", "perfil__correo", "t-body", null);
            Tipo = Texto(datos, "perfil-tipo", "perfil__tipo", "t-label", null);
            NivelTexto = Texto(datos, "perfil-nivel", "perfil__nivel", "t-label", null);
            NivelTexto.style.display = DisplayStyle.None;
            HuecoProgreso = Nuevo(Contenido, "perfil-progreso", "perfil__progreso");
            Reputacion = new EtiquetaReputacion(this.textos, () => Ir(VistaPerfil.Reputacion));
            Reputacion.style.display = DisplayStyle.None;
            HuecoProgreso.Add(Reputacion);

            // Secciones de las filas: por el orden más bajo de cada una
            var lista = (entradas ?? Enumerable.Empty<EntradaPerfil>()).Where(e => e != null).ToList();
            foreach (var grupo in lista.GroupBy(e => e.ClaveSeccion).OrderBy(g => g.Min(e => e.Orden)))
            {
                var titulo = Texto(Contenido, "perfil-seccion-" + grupo.Key, "perfil__seccion", "t-titulo-menu", null);
                titulo.text = this.textos(grupo.Key).ToUpperInvariant();
                var caja = Nuevo(Contenido, "perfil-lista-" + grupo.Key, "perfil__lista");
                var deLaSeccion = new List<FilaPerfil>();
                foreach (var entrada in grupo.OrderBy(e => e.Orden))
                {
                    var e = entrada;
                    var fila = new FilaPerfil("perfil-fila-" + e.ClaveTexto, e.Icono, this.textos(e.ClaveTexto), () => e.Accion(this));
                    fila.EnableInClassList(ClasePeligro, e.Peligro);
                    caja.Add(fila);
                    filas.Add((e, fila));
                    deLaSeccion.Add(fila);
                }
                secciones.Add((titulo, caja, deLaSeccion));
            }

            // ── ¿Cerrar sesión? ──
            HojaCerrar = Nuevo(this, "perfil-hoja-cerrar", "perfil-hoja");
            HojaCerrar.pickingMode = PickingMode.Position;
            TarjetaCerrar = Nuevo(HojaCerrar, "perfil-hoja-cerrar-tarjeta", "perfil-hoja__tarjeta");
            TarjetaCerrar.pickingMode = PickingMode.Position;
            Nuevo(TarjetaCerrar, "perfil-hoja-cerrar-asa", "cuenta__asa");
            var textoCerrar = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "perfil-hoja-cerrar-texto",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            textoCerrar.AddToClassList("perfil-hoja__texto");
            TarjetaCerrar.Add(textoCerrar);
            TituloCerrar = Texto(textoCerrar, "perfil-cerrar-titulo", "perfil-hoja__titulo", "t-title", ClavesTexto.PerfilCerrarTitulo);
            ParaCerrar = Texto(textoCerrar, "perfil-cerrar-para", "perfil-hoja__para", "t-body", ClavesTexto.PerfilCerrarPara);
            var pieCerrar = Nuevo(TarjetaCerrar, "perfil-hoja-cerrar-pie", "perfil__pie");
            ConfirmarCerrar = PantallaBienvenida.NuevoBoton("perfil-cerrar-confirmar", this.textos(ClavesTexto.PerfilCerrarSesion),
                PulsarCerrarSesion, principal: true);
            HojaCuenta.Boton(ConfirmarCerrar);
            pieCerrar.Add(ConfirmarCerrar);
            CancelarCerrar = Enlace(pieCerrar, "perfil-cerrar-cancelar", () => Ir(VistaPerfil.Perfil));

            // ── Reputación: hoja con qué pesa y cuánto falta ──
            HojaReputacion = Nuevo(this, "perfil-hoja-reputacion", "perfil-hoja");
            HojaReputacion.pickingMode = PickingMode.Position;
            TarjetaReputacion = Nuevo(HojaReputacion, "perfil-hoja-reputacion-tarjeta", "perfil-hoja__tarjeta");
            TarjetaReputacion.pickingMode = PickingMode.Position;
            Nuevo(TarjetaReputacion, "perfil-hoja-reputacion-asa", "cuenta__asa");
            var textoReputacion = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "perfil-hoja-reputacion-texto",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            textoReputacion.AddToClassList("perfil-hoja__texto");
            TarjetaReputacion.Add(textoReputacion);
            TituloReputacion = Texto(textoReputacion, "perfil-reputacion-titulo", "perfil-hoja__titulo", "t-title", null);
            PesoReputacion = Texto(textoReputacion, "perfil-reputacion-peso", "perfil-hoja__para", "t-body", null);
            NotaReputacion = Texto(textoReputacion, "perfil-reputacion-nota", "perfil-hoja__para", "t-body", ClavesTexto.ReputacionNota);
            var pistaReputacion = Nuevo(textoReputacion, "perfil-reputacion-pista", "reputacion-hoja__pista");
            BarraReputacion = Nuevo(pistaReputacion, "perfil-reputacion-barra", "reputacion-hoja__barra");
            BarraTextoReputacion = Texto(textoReputacion, "perfil-reputacion-barra-texto", "reputacion-hoja__barra-texto", "t-label", null);
            var escalones = Nuevo(textoReputacion, "perfil-reputacion-escalones", "reputacion-hoja__escalones");
            for (int i = 0; i < 3; i++)
            {
                var escalon = Nuevo(escalones, "perfil-reputacion-escalon-" + i, "reputacion-hoja__escalon");
                var icono = new IconoReputacion((Dominio.Reputacion)i);
                icono.AddToClassList("reputacion-hoja__icono");
                escalon.Add(icono);
                var textoEscalon = Texto(escalon, "perfil-reputacion-escalon-texto-" + i, "reputacion-hoja__escalon-texto", "t-body", null);
                EscalonesReputacion[i] = escalon; EscalonTextos[i] = textoEscalon; EscalonIconos[i] = icono;
            }
            var pieReputacion = Nuevo(TarjetaReputacion, "perfil-hoja-reputacion-pie", "perfil__pie");
            CerrarReputacion = PantallaBienvenida.NuevoBoton("perfil-reputacion-cerrar", this.textos(ClavesTexto.ReputacionCerrar),
                () => Ir(VistaPerfil.Perfil), principal: true);
            HojaCuenta.Boton(CerrarReputacion);
            pieReputacion.Add(CerrarReputacion);
            PintarReputacion();

            // ── Borrar, paso 1 ──
            PaginaBorrar = Pagina("perfil-borrar", out _, out var atrasBorrar, out var contenidoBorrar);
            AtrasBorrar = atrasBorrar;
            ContenidoBorrar = contenidoBorrar;
            TituloBorrar = Texto(ContenidoBorrar, "perfil-borrar-titulo", "perfil-borrar__titulo", "t-display", ClavesTexto.PerfilBorrarTitulo);
            var seBorra = Nuevo(ContenidoBorrar, "perfil-se-borra", "perfil__tarjeta", "perfil-borrar__caja");
            SeBorra = Texto(seBorra, "perfil-se-borra-titulo", "perfil-borrar__que", "t-label", ClavesTexto.PerfilSeBorra);
            SeBorraPara = Texto(seBorra, "perfil-se-borra-para", "perfil-borrar__lista", "t-body", ClavesTexto.PerfilSeBorraPara);
            var noSeBorra = Nuevo(ContenidoBorrar, "perfil-no-se-borra", "perfil__tarjeta", "perfil-borrar__caja");
            NoSeBorra = Texto(noSeBorra, "perfil-no-se-borra-titulo", "perfil-borrar__que", "t-label", ClavesTexto.PerfilNoSeBorra);
            NoSeBorraPara = Texto(noSeBorra, "perfil-no-se-borra-para", "perfil-borrar__lista", "t-body", ClavesTexto.PerfilNoSeBorraPara);
            Nuevo(ContenidoBorrar, "perfil-borrar-hueco", "perfil__hueco");
            Continuar = PantallaBienvenida.NuevoBoton("perfil-borrar-continuar", this.textos(ClavesTexto.PerfilBorrarContinuar),
                () => Ir(VistaPerfil.Confirmar), principal: false);
            HojaCuenta.Boton(Continuar);
            Continuar.AddToClassList("perfil__boton-peligro-borde");
            ContenidoBorrar.Add(Continuar);
            CancelarBorrar = Enlace(ContenidoBorrar, "perfil-borrar-cancelar", () => Ir(VistaPerfil.Perfil));

            // ── Borrar, paso 2 ──
            PaginaConfirmar = Pagina("perfil-confirmar", out _, out var atrasConfirmar, out var contenidoConfirmar);
            AtrasConfirmar = atrasConfirmar;
            ContenidoConfirmar = contenidoConfirmar;
            IconoAviso = Nuevo(ContenidoConfirmar, "perfil-confirmar-icono", "perfil-confirmar__icono");
            var aviso = new IconoBienvenida(GlifoBienvenida.Aviso);
            aviso.AddToClassList("perfil-confirmar__glifo");
            IconoAviso.Add(aviso);
            TituloConfirmar = Texto(ContenidoConfirmar, "perfil-confirmar-titulo", "perfil-borrar__titulo", "t-display", ClavesTexto.PerfilConfirmarTitulo);
            ParaConfirmar = Texto(ContenidoConfirmar, "perfil-confirmar-para", "perfil-borrar__para", "t-body", null);
            GrupoContrasena = Nuevo(ContenidoConfirmar, "perfil-contrasena", "cuenta-form__grupo");
            Texto(GrupoContrasena, "perfil-contrasena-etiqueta", "cuenta-form__etiqueta", "t-label", ClavesTexto.CuentaContrasena);
            CajaContrasena = Nuevo(GrupoContrasena, "perfil-contrasena-caja", "cuenta-form__caja");
            Contrasena = new TextField { name = "perfil-contrasena-campo", isPasswordField = true, maskChar = '•' };
            Contrasena.AddToClassList("cuenta-form__texto");
            Contrasena.AddToClassList("t-body");
            Contrasena.autoCorrection = false;
            CajaContrasena.Add(Contrasena);
            Ver = new Button(AlternarVer) { name = "perfil-contrasena-ver", text = this.textos(ClavesTexto.CuentaVer), focusable = true };
            Ver.AddToClassList("bienvenida__enlace");
            Ver.AddToClassList("cuenta-form__enlace");
            Ver.AddToClassList("cuenta-form__ver");
            Ver.AddToClassList("t-label");
            CajaContrasena.Add(Ver);
            Contrasena.RegisterCallback<FocusInEvent>(_ => AlEnfocarCampo(), TrickleDown.TrickleDown);
            Contrasena.RegisterCallback<FocusOutEvent>(_ => AlSoltarCampo(), TrickleDown.TrickleDown);
            Contrasena.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                e.StopPropagation();
                PulsarBorrar();
            }, TrickleDown.TrickleDown);
            Aviso = Texto(ContenidoConfirmar, "perfil-confirmar-aviso", "cuenta__aviso", "t-body", null);
            Aviso.AddToClassList("perfil-confirmar__aviso");
            Nuevo(ContenidoConfirmar, "perfil-confirmar-hueco", "perfil__hueco");
            BorrarCuenta = PantallaBienvenida.NuevoBoton("perfil-borrar-cuenta", "", PulsarBorrar, principal: true);
            HojaCuenta.Boton(BorrarCuenta);
            BorrarCuenta.AddToClassList("perfil__boton-peligro");
            ContenidoConfirmar.Add(BorrarCuenta);
            CancelarConfirmar = Enlace(ContenidoConfirmar, "perfil-confirmar-cancelar", () => Ir(VistaPerfil.Perfil));

            // Con la fuente grande: lo que sale después se dispone entonces
            this.Query<TextElement>().ForEach(t => t.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema)));
            Actualizar();
        }

        // ───────────────────────── Piezas ─────────────────────────

        static VisualElement Nuevo(VisualElement padre, string nombre, params string[] clases)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            foreach (var c in clases) e.AddToClassList(c);
            padre.Add(e);
            return e;
        }

        Label Texto(VisualElement padre, string nombre, string clase, string tipografia, string clave)
        {
            var l = new Label(clave != null ? textos(clave) : "") { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            padre.Add(l);
            return l;
        }

        Button Enlace(VisualElement padre, string nombre, Action alPulsar)
        {
            var b = new Button(alPulsar) { name = nombre, text = textos(ClavesTexto.PerfilCancelar), focusable = true };
            b.AddToClassList("bienvenida__enlace");
            b.AddToClassList("perfil__cancelar");
            b.AddToClassList("t-heading");
            padre.Add(b);
            return b;
        }

        // Una página a pantalla completa: cabecera con «‹» y lo demás, que se desplaza
        VisualElement Pagina(string nombre, out VisualElement cabecera, out VisualElement atras, out ScrollView contenido)
        {
            var pagina = Nuevo(this, nombre, "perfil__pagina");
            cabecera = Nuevo(pagina, nombre + "-cabecera", "perfil__barra");
            atras = new VisualElement { name = nombre + "-atras", focusable = true, pickingMode = PickingMode.Position };
            atras.AddToClassList("bienvenida__atras");
            atras.AddToClassList("perfil__atras");
            atras.Add(new IconoBienvenida(GlifoBienvenida.Atras));
            atras.AddManipulator(new Clickable(() => Atras()));
            atras.RegisterCallback<NavigationSubmitEvent>(_ => Atras());
            cabecera.Add(atras);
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

        // ───────────────────────── Uso ─────────────────────────

        /// <summary>Pasa a esa vista (las filas de la cuenta, «Continuar», «Cancelar»). Al salir de borrar se olvidan la contraseña y el error.</summary>
        public void Ir(VistaPerfil vista)
        {
            if (Vista == vista) return;
            if (servicio.BorradoSinVuelta) return; // ya está borrando: se espera al final
            if (vista == VistaPerfil.CerrarSesion || vista == VistaPerfil.Borrar || vista == VistaPerfil.Confirmar)
                if (servicio.Usuario == null) return; // sin sesión no hay nada que cerrar ni borrar
            if (vista == VistaPerfil.Reputacion && AportesVistos == null) return; // sin reputación (negocio o sin cuenta), sin hoja
            if (Vista == VistaPerfil.Confirmar)
            {
                servicio.CancelarBorrado();
                VaciarContrasena();
            }
            Vista = vista;
            Actualizar();
            VistaCambiada?.Invoke();
        }

        /// <summary>
        /// Atrás de Android o «‹»: de un paso al anterior (la hoja y el paso 1, al perfil; el paso 2, al 1) y en el perfil, al
        /// mapa. Borrando ya, nada. Devuelve true (siempre lo gestiona).
        /// </summary>
        public bool Atras()
        {
            if (servicio.BorradoSinVuelta) return true;
            switch (Vista)
            {
                case VistaPerfil.Perfil: Volver?.Invoke(); break;
                case VistaPerfil.Confirmar: Ir(VistaPerfil.Borrar); break;
                default: Ir(VistaPerfil.Perfil); break;
            }
            return true;
        }

        public void PulsarEntrar() => EntrarPulsado?.Invoke();

        /// <summary>
        /// «Cerrar sesión» de la hoja: lo hace quien escucha CerrarSesionPulsado (PantallaMapa, que quita el perfil con su aviso)
        /// o, sin nadie, el servicio.
        /// </summary>
        public void PulsarCerrarSesion()
        {
            if (Vista != VistaPerfil.CerrarSesion) return;
            if (CerrarSesionPulsado != null) CerrarSesionPulsado();
            else servicio.CerrarSesion();
        }

        /// <summary>«Borrar mi cuenta»: con Google, abre su selector; con correo, la contraseña escrita.</summary>
        public async void PulsarBorrar()
        {
            if (Vista != VistaPerfil.Confirmar || servicio.Borrando) return;
            await servicio.BorrarCuenta(Contrasena.value);
        }

        /// <summary>«Ver» u «Ocultar» la contraseña.</summary>
        public void AlternarVer() => PonerVer(Contrasena.isPasswordField);

        void PonerVer(bool ver)
        {
            Contrasena.isPasswordField = !ver;
            Ver.text = textos(ver ? ClavesTexto.CuentaOcultar : ClavesTexto.CuentaVer);
            EtiquetaCambiada?.Invoke(Ver);
        }

        /// <summary>Vacía la contraseña, otra vez oculta, y suelta el teclado.</summary>
        public void VaciarContrasena()
        {
            if (Contrasena.panel != null) Contrasena.Blur();
            Contrasena.SetValueWithoutNotify("");
            PonerVer(false);
            campoEnfocado = false;
            TecladoAndroid.PasarToques(false);
            PonerTeclado(false);
        }

        /// <summary>La foto de la cuenta (null: la inicial).</summary>
        public void PonerFoto(Texture2D nueva)
        {
            foto = nueva;
            Actualizar();
        }

        /// <summary>Se ve la foto en el avatar.</summary>
        public bool ConFoto => servicio.Usuario != null && foto != null;

        public const string ClaseAvatarNivel = "perfil__avatar--nivel";

        /// <summary>
        /// El anillo de XP, el número y la línea de nivel (historia 4.11, parte 3); null: sin ellos (sin sesión, sin tipo o
        /// negocio). Con <paramref name="sinAnimar"/> el anillo salta al valor final.
        /// </summary>
        public void PonerNivel(Nivel? nivel, bool sinAnimar)
        {
            Avatar.EnableInClassList(ClaseAvatarNivel, nivel != null);
            Anillo.Poner(nivel, sinAnimar);
            NivelTexto.text = nivel is Nivel n ? Textos.Formatear(textos(ClavesTexto.NivelPerfil), n.Numero, n.Progreso, n.Total) : "";
            NivelTexto.style.display = PantallaBienvenida.Ver(nivel != null);
        }

        /// <summary>
        /// La reputación del cliente (historia 5.4) por sus aportes; null: sin ella (sin sesión, sin tipo o negocio). Si la hoja
        /// estaba abierta y la reputación se va, vuelve al perfil.
        /// </summary>
        public void PonerReputacion(long? aportes)
        {
            AportesVistos = aportes;
            PintarReputacion();
            if (aportes == null && Vista == VistaPerfil.Reputacion)
            {
                Vista = VistaPerfil.Perfil;
                Actualizar();
                VistaCambiada?.Invoke();
            }
        }

        void PintarReputacion()
        {
            Reputacion.style.display = PantallaBienvenida.Ver(AportesVistos != null);
            if (AportesVistos == null) return;
            long n = AportesVistos.Value;
            Reputacion.Poner(n);
            var r = Reputacion.Reputacion;
            TituloReputacion.text = Textos.Formatear(textos(ClavesTexto.ReputacionEres), TextosReputacion.Nombre(textos, r));
            PesoReputacion.text = TextosReputacion.Avisos(textos, r);
            long tope = ParametrosNegocio.ReputacionExpertaAportes;
            BarraReputacion.style.width = Length.Percent(Mathf.Clamp01(n / (float)tope) * 100f);
            BarraTextoReputacion.text = r == Dominio.Reputacion.Experta
                ? Textos.Formatear(textos(ClavesTexto.ReputacionBarraExperta), n)
                : Textos.Formatear(textos(ClavesTexto.ReputacionBarra), n, tope);
            for (int i = 0; i < 3; i++)
            {
                var e = (Dominio.Reputacion)i;
                int umbral = ReglaReputacion.Umbral(e);
                EscalonTextos[i].text = TextosReputacion.Nombre(textos, e) + " · ×" + TextosReputacion.Peso(e) + " · "
                    + (umbral == 0 ? textos(ClavesTexto.ReputacionDesdeInicio) : Textos.Formatear(textos(ClavesTexto.ReputacionDesde), umbral));
                EscalonesReputacion[i].EnableInClassList("reputacion-hoja__escalon--actual", e == r);
            }
        }

        /// <summary>Lo que dice TalkBack del nivel; null sin él.</summary>
        public string NivelLector => Anillo.Destino is Nivel n
            ? Textos.Formatear(textos(ClavesTexto.NivelPerfilLector), n.Numero, n.Progreso, n.Total) : null;

        /// <summary>Enseña el estado del servicio (sesión, tipo, borrado) y la vista.</summary>
        public void Actualizar()
        {
            var usuario = servicio.Usuario;
            bool conCuenta = usuario != null;
            if (!conCuenta && Vista != VistaPerfil.Perfil)
            {
                // La sesión se ha ido (cerrada, borrada o desde fuera): queda el perfil sin cuenta
                VaciarContrasena();
                Vista = VistaPerfil.Perfil;
            }

            Invitacion.style.display = PantallaBienvenida.Ver(!conCuenta);
            Cabecera.style.display = PantallaBienvenida.Ver(conCuenta);
            if (conCuenta)
            {
                Nombre.text = usuario.Nombre ?? ConCortes(usuario.Correo) ?? "";
                Correo.text = usuario.Nombre != null ? ConCortes(usuario.Correo) ?? "" : "";
                Correo.style.display = PantallaBienvenida.Ver(Correo.text.Length > 0);
                Tipo.text = servicio.Tipo == TipoCuenta.Cliente ? textos(ClavesTexto.PerfilCliente)
                    : servicio.Tipo == TipoCuenta.Negocio ? textos(ClavesTexto.PerfilNegocio) : "";
                Tipo.style.display = PantallaBienvenida.Ver(Tipo.text.Length > 0);
                Inicial.text = usuario.Inicial ?? "";
            }
            bool conFoto = ConFoto;
            FotoAvatar.style.backgroundImage = conFoto ? new StyleBackground(foto) : new StyleBackground(StyleKeyword.None);
            FotoAvatar.style.display = PantallaBienvenida.Ver(conFoto);
            Inicial.style.display = PantallaBienvenida.Ver(!conFoto);

            bool cliente = conCuenta && servicio.EsCliente;
            foreach (var (entrada, fila) in filas)
            {
                fila.style.display = PantallaBienvenida.Ver((entrada.Disponible?.Invoke() ?? true) && (entrada.SoloNegocio ? conCuenta && servicio.Tipo == TipoCuenta.Negocio : entrada.SoloCliente ? cliente : entrada.SinCuenta || conCuenta));
                fila.PonerPunto(entrada.Punto?.Invoke() == true, entrada.ClavePunto == null ? null : textos(entrada.ClavePunto));
            }
            foreach (var (titulo, lista, deLaSeccion) in secciones)
            {
                var ultima = deLaSeccion.LastOrDefault(SeVe);
                titulo.style.display = lista.style.display = PantallaBienvenida.Ver(ultima != null);
                foreach (var f in deLaSeccion) f.EnableInClassList(FilaPerfil.ClaseUltima, f == ultima); // sin raya debajo
            }

            PaginaPerfil.style.display = PantallaBienvenida.Ver(Vista == VistaPerfil.Perfil || Vista == VistaPerfil.CerrarSesion
                || Vista == VistaPerfil.Reputacion);
            HojaReputacion.style.display = PantallaBienvenida.Ver(Vista == VistaPerfil.Reputacion);
            HojaCerrar.style.display = PantallaBienvenida.Ver(Vista == VistaPerfil.CerrarSesion);
            PaginaBorrar.style.display = PantallaBienvenida.Ver(Vista == VistaPerfil.Borrar);
            PaginaConfirmar.style.display = PantallaBienvenida.Ver(Vista == VistaPerfil.Confirmar);

            bool conGoogle = usuario?.ConGoogle ?? false;
            ParaConfirmar.text = textos(conGoogle ? ClavesTexto.PerfilConfirmarParaGoogle : ClavesTexto.PerfilConfirmarParaCorreo);
            GrupoContrasena.style.display = PantallaBienvenida.Ver(conCuenta && !conGoogle);
            string error = servicio.ErrorBorrado;
            Aviso.text = error != null ? textos(ClaveError(error)) : "";
            Aviso.style.display = PantallaBienvenida.Ver(error != null);
            CajaContrasena.EnableInClassList(FormularioCuenta.ClaseMal,
                error == ErroresCuenta.NoCoinciden || error == ErroresCuenta.ContrasenaVacia);
            BorrarCuenta.text = textos(servicio.Borrando ? ClavesTexto.PerfilBorrando : ClavesTexto.PerfilBorrarBoton);
        }

        /// <summary>Clave del texto de un código de ErroresCuenta al borrar.</summary>
        public static string ClaveError(string codigo)
        {
            switch (codigo)
            {
                case ErroresCuenta.SinConexion: return ClavesTexto.PerfilErrorConexion;
                case ErroresCuenta.NoCoinciden: return ClavesTexto.PerfilErrorContrasena;
                case ErroresCuenta.ContrasenaVacia: return ClavesTexto.CuentaErrorContrasenaVacia;
                case ErroresCuenta.OtraCuenta: return ClavesTexto.PerfilErrorOtraCuenta;
                case ErroresCuenta.DemasiadosIntentos: return ClavesTexto.CuentaErrorIntentos;
                default: return ClavesTexto.PerfilError;
            }
        }

        /// <summary>El título de lo que se ve (el foco va a él al cambiar de vista).</summary>
        public Label TituloVisto => Vista == VistaPerfil.CerrarSesion ? TituloCerrar
            : Vista == VistaPerfil.Reputacion ? TituloReputacion
            : Vista == VistaPerfil.Borrar ? TituloBorrar
            : Vista == VistaPerfil.Confirmar ? TituloConfirmar
            : Titulo;

        /// <summary>La fila de esa entrada; null si no está.</summary>
        public FilaPerfil FilaDe(string claveTexto) => filas.FirstOrDefault(f => f.entrada.ClaveTexto == claveTexto).fila;

        /// <summary>Lo que dice TalkBack de la cabecera: nombre, correo, tipo y nivel.</summary>
        public string TextoCabecera =>
            string.Join(". ", new[] { Nombre.text, Correo.text, Tipo.text, NivelLector }.Where(t => !string.IsNullOrEmpty(t))).Replace(Corte, "");

        /// <summary>Espacio de ancho cero: por donde puede partirse un correo largo (tras la @ y los puntos) con el texto grande.</summary>
        public static readonly string Corte = ((char)0x200B).ToString();

        static string ConCortes(string correo) => correo?.Replace("@", "@" + Corte).Replace(".", "." + Corte);

        /// <summary>Lo que recorre TalkBack, en orden: texto (sin acción) o botón, según la vista.</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            bool EnPerfil() => Vista == VistaPerfil.Perfil;
            yield return Control(Titulo, () => Titulo.text, visible: EnPerfil);
            bool SinCuenta() => EnPerfil() && servicio.Usuario == null;
            bool ConCuenta() => EnPerfil() && servicio.Usuario != null;
            yield return Control(TituloInvitacion, () => TituloInvitacion.text, visible: SinCuenta);
            yield return Control(ParaInvitacion, () => ParaInvitacion.text, visible: SinCuenta);
            yield return Control(Entrar, () => Entrar.text, PulsarEntrar, SinCuenta);
            yield return Control(Cabecera, () => TextoCabecera, visible: ConCuenta);
            yield return Control(Reputacion, () => Reputacion.Lector, () => Ir(VistaPerfil.Reputacion), () => ConCuenta() && SeVe(Reputacion));
            foreach (var (titulo, lista, deLaSeccion) in secciones)
            {
                var t = (Label)titulo;
                var l = lista;
                yield return Control(t, () => textos(SeccionDe(deLaSeccion)), visible: () => EnPerfil() && SeVe(l));
                foreach (var f in deLaSeccion)
                {
                    var fila = f;
                    yield return Control(fila, () => fila.Anuncio, fila.Pulsar, () => EnPerfil() && SeVe(fila));
                }
            }
            yield return Control(BotonAtras, () => textos(ClavesTexto.BienvenidaAtras), () => Atras(), EnPerfil);

            bool EnCerrar() => Vista == VistaPerfil.CerrarSesion;
            yield return Control(TituloCerrar, () => TituloCerrar.text, visible: EnCerrar);
            yield return Control(ParaCerrar, () => ParaCerrar.text, visible: EnCerrar);
            yield return Control(ConfirmarCerrar, () => ConfirmarCerrar.text, PulsarCerrarSesion, EnCerrar);
            yield return Control(CancelarCerrar, () => CancelarCerrar.text, () => Ir(VistaPerfil.Perfil), EnCerrar);

            bool EnReputacion() => Vista == VistaPerfil.Reputacion;
            yield return Control(TituloReputacion, () => TituloReputacion.text, visible: EnReputacion);
            yield return Control(PesoReputacion, () => PesoReputacion.text + ". " + NotaReputacion.text, visible: EnReputacion);
            yield return Control(BarraTextoReputacion, () => BarraTextoReputacion.text, visible: EnReputacion);
            for (int i = 0; i < 3; i++)
            {
                var texto = EscalonTextos[i];
                yield return Control(EscalonesReputacion[i], () => texto.text, visible: EnReputacion);
            }
            yield return Control(CerrarReputacion, () => CerrarReputacion.text, () => Ir(VistaPerfil.Perfil), EnReputacion);

            bool EnBorrar() => Vista == VistaPerfil.Borrar;
            yield return Control(TituloBorrar, () => TituloBorrar.text, visible: EnBorrar);
            yield return Control(SeBorra.parent, () => SeBorra.text + ". " + SeBorraPara.text, visible: EnBorrar);
            yield return Control(NoSeBorra.parent, () => NoSeBorra.text + ". " + NoSeBorraPara.text, visible: EnBorrar);
            yield return Control(Continuar, () => Continuar.text, () => Ir(VistaPerfil.Confirmar), EnBorrar);
            yield return Control(CancelarBorrar, () => CancelarBorrar.text, () => Ir(VistaPerfil.Perfil), EnBorrar);
            yield return Control(AtrasBorrar, () => textos(ClavesTexto.BienvenidaAtras), () => Atras(), EnBorrar);

            bool EnConfirmar() => Vista == VistaPerfil.Confirmar;
            yield return Control(TituloConfirmar, () => TituloConfirmar.text, visible: EnConfirmar);
            yield return Control(ParaConfirmar, () => ParaConfirmar.text, visible: EnConfirmar);
            bool ConCampo() => EnConfirmar() && SeVe(GrupoContrasena);
            yield return Control(Contrasena, () => textos(ClavesTexto.CuentaContrasena), EnfocarCampo, ConCampo);
            yield return Control(Ver, () => textos(Contrasena.isPasswordField ? ClavesTexto.CuentaVerLector : ClavesTexto.CuentaOcultarLector),
                AlternarVer, ConCampo);
            yield return Control(Aviso, () => Aviso.text, visible: () => EnConfirmar() && SeVe(Aviso));
            yield return Control(BorrarCuenta, () => BorrarCuenta.text, PulsarBorrar, EnConfirmar);
            yield return Control(CancelarConfirmar, () => CancelarConfirmar.text, () => Ir(VistaPerfil.Perfil), EnConfirmar);
            yield return Control(AtrasConfirmar, () => textos(ClavesTexto.BienvenidaAtras), () => Atras(), EnConfirmar);
        }

        string SeccionDe(List<FilaPerfil> deLaSeccion) => filas.First(f => f.fila == deLaSeccion[0]).entrada.ClaveSeccion;

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta, Action accion = null, Func<bool> visible = null) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Accion = accion, Visible = visible ?? (() => true) };

        static bool SeVe(VisualElement e) => e.style.display.value != DisplayStyle.None;

        void EnfocarCampo()
        {
            if (Contrasena.panel != null) Contrasena.Focus();
        }

        /// <summary>Deja a la vista ese elemento de la página que se ve (foco de TalkBack, un error).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            foreach (var pagina in new[] { Contenido, ContenidoBorrar, ContenidoConfirmar })
                if (elemento != null && pagina.panel != null && pagina.contentContainer.Contains(elemento)) pagina.ScrollTo(elemento);
        }

        // ───────────────────────── Teclado ─────────────────────────

        // Con el campo enfocado, el botón justo debajo y sitio para desplazar lo que tapa el teclado
        void AlEnfocarCampo()
        {
            campoEnfocado = true;
            TecladoAndroid.PasarToques(true);
            PonerTeclado(true);
        }

        void AlSoltarCampo()
        {
            campoEnfocado = false;
            TecladoAndroid.PasarToques(false);
            if (panel == null) { PonerTeclado(false); return; }
            schedule.Execute(() => { if (!campoEnfocado) PonerTeclado(false); }).ExecuteLater(EsperaSinTeclado);
        }

        /// <summary>Con el teclado: «Borrar mi cuenta» justo debajo del campo y sitio abajo para desplazar.</summary>
        public bool ConTeclado { get; private set; }

        void PonerTeclado(bool conTeclado)
        {
            if (ConTeclado == conTeclado) return;
            ConTeclado = conTeclado;
            EnableInClassList(ClaseTeclado, conTeclado);
            float alto = layout.height;
            ContenidoConfirmar.contentContainer.style.paddingBottom = conTeclado && alto > 0f
                ? new StyleLength(alto * FormularioCuenta.FraccionTeclado) : new StyleLength(StyleKeyword.Null);
            if (!conTeclado) ContenidoConfirmar.scrollOffset = Vector2.zero;
        }

        /// <summary>Vuelve a dibujar los iconos (su color llega con el estilo del tema).</summary>
        public void Repintar() => this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa). La hoja llega al borde de abajo.</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            foreach (var pagina in new[] { PaginaPerfil, PaginaBorrar, PaginaConfirmar })
            {
                pagina.style.paddingTop = Mathf.Max(0f, arriba);
                pagina.style.paddingLeft = Mathf.Max(0f, izquierda);
                pagina.style.paddingRight = Mathf.Max(0f, derecha);
                pagina.style.paddingBottom = Mathf.Max(0f, abajo);
            }
            HojaReputacion.style.paddingTop = Mathf.Max(0f, arriba);
            TarjetaReputacion.style.paddingLeft = Mathf.Max(0f, izquierda);
            TarjetaReputacion.style.paddingRight = Mathf.Max(0f, derecha);
            TarjetaReputacion.style.paddingBottom = Mathf.Max(0f, abajo);
            HojaCerrar.style.paddingTop = Mathf.Max(0f, arriba);
            TarjetaCerrar.style.paddingLeft = Mathf.Max(0f, izquierda);
            TarjetaCerrar.style.paddingRight = Mathf.Max(0f, derecha);
            TarjetaCerrar.style.paddingBottom = Mathf.Max(0f, abajo);
        }
    }

    /// <summary>Una fila del perfil: icono y texto. Toda ella es el botón (56 dp).</summary>
    public class FilaPerfil : Button
    {
        public const string ClaseUltima = "perfil__fila--ultima";

        public IconoBienvenida Icono { get; }
        public Label Texto { get; }
        readonly Action alPulsar;

        /// <summary>Punto de aviso al final de la fila (historia 7.3); oculto salvo con <see cref="PonerPunto"/>.</summary>
        public VisualElement Punto { get; }
        string textoPunto;

        /// <summary>Lo que lee TalkBack: el texto de la fila y, con punto, su aviso.</summary>
        public string Anuncio => string.IsNullOrEmpty(textoPunto) || Punto.style.display == DisplayStyle.None ? Texto.text : Texto.text + ". " + textoPunto;

        /// <summary>Enseña u oculta el punto de aviso; <paramref name="texto"/> es lo que TalkBack añade.</summary>
        public void PonerPunto(bool visible, string texto)
        {
            textoPunto = texto;
            Punto.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public FilaPerfil(string nombre, GlifoBienvenida glifo, string texto, Action alPulsar) : base(alPulsar)
        {
            this.alPulsar = alPulsar;
            name = nombre;
            text = "";
            focusable = true;
            AddToClassList("perfil__fila");
            Icono = new IconoBienvenida(glifo);
            Icono.AddToClassList("perfil__fila-icono");
            Add(Icono);
            Texto = new Label(texto) { name = nombre + "-texto", pickingMode = PickingMode.Ignore };
            Texto.AddToClassList("perfil__fila-texto");
            Texto.AddToClassList("t-body");
            Add(Texto);
            Punto = new VisualElement { name = nombre + "-punto", pickingMode = PickingMode.Ignore };
            Punto.AddToClassList("perfil__fila-punto");
            Punto.style.display = DisplayStyle.None;
            Add(Punto);
        }

        /// <summary>Lo que hace al tocarla.</summary>
        public void Pulsar() => alPulsar?.Invoke();
    }
}
