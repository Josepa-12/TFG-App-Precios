using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «¿Cómo vas a usar PriceMap?» (historia 3.4, parte 2; maqueta A del 25/11/2026): a pantalla completa y opaca, como
    /// «Crea tu cuenta». Logo, título, dos tarjetas (Cliente y Negocio) con su círculo de selección y, abajo, el aviso «No podrás
    /// cambiarlo después» y «Continuar», que solo hace algo con una tarjeta marcada. La marca vive aquí; «Continuar» llama a
    /// ServicioCuentas.Elegir. La pone, la sigue y la quita PantallaMapa (mientras ServicioCuentas.Eligiendo). Nada se anima.
    /// </summary>
    public class PantallaTipoCuenta : VisualElement
    {
        public const string ClaseMarcada = "tipo-cuenta__tarjeta--marcada";
        public const string ClaseInactivo = "tipo-cuenta__continuar--inactivo";

        readonly ServicioCuentas servicio;
        readonly Func<string, string> textos;

        public ScrollView Pagina { get; }
        public Label Titulo { get; }
        public Label Para { get; }
        public TarjetaTipoCuenta Cliente { get; }
        public TarjetaTipoCuenta Negocio { get; }
        public VisualElement Pie { get; }
        /// <summary>«No podrás cambiarlo después.»</summary>
        public Label Aviso { get; }
        /// <summary>El icono de información delante del aviso.</summary>
        public IconoBienvenida Info { get; }
        public Button Continuar { get; }

        /// <summary>La tarjeta marcada; null si ninguna.</summary>
        public TipoCuenta? Marcado { get; private set; }

        /// <summary>Ha cambiado Marcado.</summary>
        public event Action MarcaCambiada;

        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public PantallaTipoCuenta(ServicioCuentas servicio, Func<string, string> textos = null)
        {
            this.servicio = servicio ?? throw new ArgumentNullException(nameof(servicio));
            this.textos = textos ?? (c => Textos.T(c));
            name = "tipo-cuenta";
            AddToClassList("tipo-cuenta");
            pickingMode = PickingMode.Position; // opaca: tapa todo lo de debajo
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            Pagina = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "tipo-cuenta-pagina",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Pagina.AddToClassList("tipo-cuenta__pagina");
            Add(Pagina);

            var logo = PantallaBienvenida.Nuevo("tipo-cuenta-logo", "tipo-cuenta__logo");
            logo.Add(PantallaBienvenida.Nuevo("tipo-cuenta-pin", "tipo-cuenta__pin"));
            Pagina.Add(logo);
            Titulo = Texto("tipo-cuenta-titulo", "tipo-cuenta__titulo", "t-display", this.textos(ClavesTexto.TipoCuentaTitulo));
            Pagina.Add(Titulo);
            Para = Texto("tipo-cuenta-para", "tipo-cuenta__para", "t-body", this.textos(ClavesTexto.TipoCuentaPara));
            Pagina.Add(Para);

            Cliente = new TarjetaTipoCuenta("tipo-cuenta-cliente", TipoCuenta.Cliente, GlifoBienvenida.Bolsa,
                this.textos(ClavesTexto.TipoCuentaCliente), this.textos(ClavesTexto.TipoCuentaClientePara), () => Marcar(TipoCuenta.Cliente));
            Pagina.Add(Cliente);
            Negocio = new TarjetaTipoCuenta("tipo-cuenta-negocio", TipoCuenta.Negocio, GlifoBienvenida.Tienda,
                this.textos(ClavesTexto.TipoCuentaNegocio), this.textos(ClavesTexto.TipoCuentaNegocioPara), () => Marcar(TipoCuenta.Negocio));
            Negocio.AddToClassList("tipo-cuenta__tarjeta--ultima");
            Pagina.Add(Negocio);

            Pie = PantallaBienvenida.Nuevo("tipo-cuenta-pie", "tipo-cuenta__pie");
            Add(Pie);
            var fila = PantallaBienvenida.Nuevo("tipo-cuenta-aviso-fila", "tipo-cuenta__aviso-fila");
            Info = new IconoBienvenida(GlifoBienvenida.Info);
            Info.AddToClassList("tipo-cuenta__info");
            fila.Add(Info);
            Aviso = Texto("tipo-cuenta-aviso", "tipo-cuenta__aviso", "t-body", this.textos(ClavesTexto.TipoCuentaAviso));
            fila.Add(Aviso);
            Pie.Add(fila);
            Continuar = PantallaBienvenida.NuevoBoton("tipo-cuenta-continuar", this.textos(ClavesTexto.TipoCuentaContinuar),
                PulsarContinuar, principal: true);
            HojaCuenta.Boton(Continuar);
            Continuar.AddToClassList("tipo-cuenta__continuar");
            Pie.Add(Continuar);
            Actualizar();
        }

        static Label Texto(string nombre, string clase, string tipografia, string texto)
        {
            var l = new Label(texto) { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            return l;
        }

        /// <summary>Marca esa tarjeta (y desmarca la otra). Una sola marca a la vez; elegir no se hace hasta «Continuar».</summary>
        public void Marcar(TipoCuenta tipo)
        {
            if (Marcado == tipo) return;
            Marcado = tipo;
            Actualizar();
            MarcaCambiada?.Invoke();
        }

        /// <summary>«Continuar»: sin marca, nada; con ella, ServicioCuentas.Elegir.</summary>
        public void PulsarContinuar()
        {
            if (Marcado == null) return;
            servicio.Elegir(Marcado.Value);
        }

        /// <summary>Tarjeta de ese tipo.</summary>
        public TarjetaTipoCuenta Tarjeta(TipoCuenta tipo) => tipo == TipoCuenta.Cliente ? Cliente : Negocio;

        void Actualizar()
        {
            Cliente.Poner(Marcado == TipoCuenta.Cliente);
            Negocio.Poner(Marcado == TipoCuenta.Negocio);
            Continuar.EnableInClassList(ClaseInactivo, Marcado == null);
        }

        /// <summary>Lo que dice TalkBack al marcar esa tarjeta («Negocio, seleccionado»).</summary>
        public string AnuncioMarcada(TipoCuenta tipo) => Textos.Formatear(textos(ClavesTexto.TipoCuentaMarcada), Tarjeta(tipo).Nombre.text);

        /// <summary>Lo que recorre TalkBack, en orden: texto (sin acción) u opción o botón.</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            yield return Control(Titulo, () => Titulo.text);
            yield return Control(Para, () => Para.text);
            foreach (var t in new[] { Cliente, Negocio })
            {
                var tarjeta = t;
                yield return new PantallaBienvenida.ControlLector
                {
                    Elemento = tarjeta,
                    Etiqueta = () => Textos.Formatear(textos(ClavesTexto.TipoCuentaOpcion), tarjeta.Nombre.text, tarjeta.Para.text),
                    Accion = () => Marcar(tarjeta.Tipo),
                    Seleccionado = () => tarjeta.Marcada,
                    Visible = () => true,
                };
            }
            yield return Control(Aviso, () => Aviso.text);
            yield return new PantallaBienvenida.ControlLector
            {
                Elemento = Continuar,
                Etiqueta = () => Continuar.text,
                Valor = () => Marcado == null ? textos(ClavesTexto.TipoCuentaInactivo) : "",
                Accion = PulsarContinuar,
                Visible = () => true,
            };
        }

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Visible = () => true };

        /// <summary>Deja a la vista ese elemento de la página (foco de TalkBack en uno que hay que desplazar).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            if (elemento == null || Pagina.panel == null || !Pagina.contentContainer.Contains(elemento)) return;
            Pagina.ScrollTo(elemento);
        }

        /// <summary>Vuelve a dibujar los iconos (su color llega con el estilo del tema).</summary>
        public void Repintar() => this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa).</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            style.paddingTop = Mathf.Max(0f, arriba);
            style.paddingLeft = Mathf.Max(0f, izquierda);
            style.paddingRight = Mathf.Max(0f, derecha);
            style.paddingBottom = Mathf.Max(0f, abajo);
        }
    }

    /// <summary>Tarjeta de un tipo de cuenta: icono, nombre, frase y círculo de selección. Toda ella es el botón.</summary>
    public class TarjetaTipoCuenta : Button
    {
        public TipoCuenta Tipo { get; }
        public Label Nombre { get; }
        public Label Para { get; }
        /// <summary>El cuadro del icono y el icono.</summary>
        public VisualElement Icono { get; }
        public IconoBienvenida Glifo { get; }
        public VisualElement Anillo { get; }
        public VisualElement Punto { get; }
        public bool Marcada { get; private set; }

        public TarjetaTipoCuenta(string nombre, TipoCuenta tipo, GlifoBienvenida glifo, string titulo, string para, Action alPulsar)
            : base(alPulsar)
        {
            Tipo = tipo;
            name = nombre;
            text = "";
            focusable = true;
            AddToClassList("tipo-cuenta__tarjeta");

            Icono = PantallaBienvenida.Nuevo(nombre + "-icono", "tipo-cuenta__icono");
            Glifo = new IconoBienvenida(glifo);
            Glifo.AddToClassList("tipo-cuenta__glifo");
            Icono.Add(Glifo);
            Add(Icono);
            var columna = PantallaBienvenida.Nuevo(nombre + "-textos", "tipo-cuenta__textos");
            Add(columna);
            Nombre = new Label(titulo) { name = nombre + "-nombre", pickingMode = PickingMode.Ignore };
            Nombre.AddToClassList("tipo-cuenta__nombre");
            Nombre.AddToClassList("t-heading");
            columna.Add(Nombre);
            Para = new Label(para) { name = nombre + "-para", pickingMode = PickingMode.Ignore };
            Para.AddToClassList("tipo-cuenta__frase");
            Para.AddToClassList("t-body");
            columna.Add(Para);
            Anillo = PantallaBienvenida.Nuevo(nombre + "-anillo", "tipo-cuenta__anillo");
            Punto = PantallaBienvenida.Nuevo(nombre + "-punto", "tipo-cuenta__punto");
            Anillo.Add(Punto);
            Add(Anillo);
        }

        public void Poner(bool marcada)
        {
            Marcada = marcada;
            EnableInClassList(PantallaTipoCuenta.ClaseMarcada, marcada);
        }
    }
}
