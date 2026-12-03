using System;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public enum PasoReclamar { Reclamar, Cliente, Verificada, Distinto, SinContacto, Confirmar, Correo, Reclamado, SinConexion }

    /// <summary>Presentación de la reclamación; las operaciones pertenecen a la pantalla y sus servicios.</summary>
    public sealed class HojaReclamar : VisualElement
    {
        public Lugar Lugar { get; }
        public Label Titulo { get; }
        public Label Detalle { get; }
        public Label ErrorCorreo { get; }
        public TextField Correo { get; }
        public ScrollView Lista { get; }
        public BotonRedondo Cerrar { get; }
        public Button Principal { get; }
        public Button Secundario { get; }
        public PasoReclamar Paso { get; private set; }
        public bool Ocupada { get; private set; }
        public event Action Cambiado;
        readonly Action principal, secundario;

        public HojaReclamar(Lugar lugar, Action cerrar, Action principal, Action secundario)
        {
            Lugar = lugar; this.principal = principal; this.secundario = secundario;
            name = "hoja-reclamar"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar(); });
            var hoja = new VisualElement(); hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("negocio-hoja"); Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            Titulo = HojaPregunta.Texto("", "t-title"); cabecera.Add(Titulo);
            Cerrar = new BotonRedondo(Icono.Cerrar, cerrar) { name = "negocio-cerrar" }; cabecera.Add(Cerrar);
            Lista = new ScrollView { name = "negocio-lista" }; Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
            Detalle = HojaPregunta.Texto("", "t-body"); Lista.Add(Detalle);
            Correo = new TextField(Textos.T(ClavesTexto.NegocioCorreo)) { name = "negocio-correo", keyboardType = TouchScreenKeyboardType.EmailAddress };
            Correo.AddToClassList("negocio-correo"); Correo.AddToClassList("t-body"); Lista.Add(Correo);
            Correo.RegisterValueChangedCallback(_ => { if (ErrorCorreo != null && ErrorCorreo.text != "") { ErrorCorreo.text = ""; ErrorCorreo.style.display = DisplayStyle.None; Cambiado?.Invoke(); } });
            Correo.RegisterCallback<FocusInEvent>(_ => TecladoAndroid.PasarToques(true));
            Correo.RegisterCallback<FocusOutEvent>(_ => TecladoAndroid.PasarToques(false));
            RegisterCallback<DetachFromPanelEvent>(_ => TecladoAndroid.PasarToques(false));
            ErrorCorreo = HojaPregunta.Texto("", "t-meta"); ErrorCorreo.AddToClassList("negocio-error"); Lista.Add(ErrorCorreo);
            Principal = Boton("negocio-principal", PulsarPrincipal, true); Lista.Add(Principal);
            Secundario = Boton("negocio-secundario", PulsarSecundario, false); Lista.Add(Secundario);
        }

        static Button Boton(string nombre, Action accion, bool principal)
        {
            var b = new Button(accion) { name = nombre };
            b.AddToClassList("pregunta-boton"); b.AddToClassList(principal ? "pregunta-principal" : "pregunta-secundario"); b.AddToClassList("t-label");
            return b;
        }
        public void PulsarPrincipal() { if (!Ocupada) principal?.Invoke(); }
        public void PulsarSecundario() { if (!Ocupada) secundario?.Invoke(); }
        public void PonerOcupada(bool valor)
        {
            Ocupada = valor; Principal.SetEnabled(!valor); Secundario.SetEnabled(!valor); Correo.SetEnabled(!valor);
        }
        public void InvalidarCorreo()
        {
            ErrorCorreo.text = Textos.T(ClavesTexto.NegocioCorreoInvalido); ErrorCorreo.style.display = DisplayStyle.Flex;
            Cambiado?.Invoke();
        }
        /// <summary>
        /// Un correo es una sola «palabra» y no se parte: con la letra grande desbordaba la hoja. Se le pone un espacio de ancho cero
        /// (U+200B, que TalkBack no lee) tras «@», «.» y «-» para que pueda pasar a otra línea.
        /// </summary>
        public static string PermitirSaltos(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return texto;
            var sb = new System.Text.StringBuilder(texto.Length + 8);
            foreach (char c in texto) { sb.Append(c); if (c == '@' || c == '.' || c == '-') sb.Append('​'); }
            return sb.ToString();
        }

        public void Mostrar(PasoReclamar paso, string correo = null, string contacto = null)
        {
            Paso = paso;
            string titulo, detalle, primero = ClavesTexto.NegocioEntendido, segundo = null;
            object dato = PermitirSaltos(correo);
            switch (paso)
            {
                case PasoReclamar.Cliente:
                    titulo = ClavesTexto.NegocioCliente; detalle = ClavesTexto.NegocioClienteDetalle;
                    primero = ClavesTexto.NegocioSalir; segundo = ClavesTexto.NegocioAhoraNo; break;
                case PasoReclamar.Verificada:
                    titulo = ClavesTexto.NegocioListo; detalle = ClavesTexto.NegocioListoDetalle; dato = Lugar.Nombre; break;
                case PasoReclamar.Distinto:
                    titulo = ClavesTexto.NegocioDistinto; detalle = ClavesTexto.NegocioDistintoDetalle; dato = PermitirSaltos(contacto);
                    primero = ClavesTexto.NegocioOtro; segundo = ClavesTexto.NegocioEsperar; break;
                case PasoReclamar.SinContacto:
                    titulo = ClavesTexto.NegocioEnviada; detalle = ClavesTexto.NegocioEnviadaDetalle; break;
                case PasoReclamar.Confirmar:
                    titulo = ClavesTexto.NegocioConfirmar; detalle = ClavesTexto.NegocioConfirmarDetalle;
                    primero = ClavesTexto.NegocioVerificado; segundo = ClavesTexto.NegocioReenviar; break;
                case PasoReclamar.Correo:
                    titulo = ClavesTexto.NegocioCorreoTitulo; detalle = ClavesTexto.NegocioCorreoDetalle;
                    primero = ClavesTexto.NegocioEnviar; segundo = ClavesTexto.NegocioCancelar; break;
                case PasoReclamar.Reclamado:
                    titulo = ClavesTexto.NegocioReclamado; detalle = ClavesTexto.NegocioReclamadoDetalle; break;
                case PasoReclamar.SinConexion:
                    titulo = ClavesTexto.NegocioSinConexion; detalle = ClavesTexto.NegocioSinConexionDetalle;
                    primero = ClavesTexto.NegocioReintentar; segundo = ClavesTexto.NegocioCerrar; break;
                default:
                    titulo = ClavesTexto.NegocioTitulo; detalle = ClavesTexto.NegocioDetalle;
                    primero = ClavesTexto.NegocioReclamar; segundo = ClavesTexto.NegocioAhoraNo; break;
            }
            Titulo.text = Textos.Formatear(Textos.T(titulo), Lugar.Nombre);
            Detalle.text = Textos.Formatear(Textos.T(detalle), dato);
            Principal.text = Textos.T(primero);
            Secundario.text = segundo == null ? "" : Textos.T(segundo);
            Secundario.style.display = segundo == null ? DisplayStyle.None : DisplayStyle.Flex;
            Correo.style.display = paso == PasoReclamar.Correo ? DisplayStyle.Flex : DisplayStyle.None;
            if (paso == PasoReclamar.Correo) Correo.SetValueWithoutNotify("");
            ErrorCorreo.text = ""; ErrorCorreo.style.display = DisplayStyle.None;
            Lista.scrollOffset = Vector2.zero;
            Cambiado?.Invoke();
        }
    }
}
