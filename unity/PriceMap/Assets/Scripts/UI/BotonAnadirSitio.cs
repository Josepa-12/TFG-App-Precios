using System;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Fila «Añadir un sitio aquí» de la ficha de un punto libre (historia 6b, pulsación larga en el mapa): icono «+», título y
    /// su ayuda debajo. Usa la forma de la fila «Añadir al plan» (clases <c>plan-fila*</c>).
    /// </summary>
    public sealed class BotonAnadirSitio : VisualElement
    {
        readonly Action alPulsar;
        public Label Titulo { get; }
        public Label Ayuda { get; }

        public BotonAnadirSitio(Action alPulsar, Func<string, string> textos = null)
        {
            this.alPulsar = alPulsar;
            textos = textos ?? (c => Textos.T(c));
            name = "ficha-anadir-sitio";
            AddToClassList("plan-fila");
            focusable = true;
            pickingMode = PickingMode.Position;
            this.AddManipulator(new Clickable(() => this.alPulsar?.Invoke()));
            RegisterCallback<NavigationSubmitEvent>(_ => this.alPulsar?.Invoke());
            var icono = new IconoPlan(GlifoPlan.Mas);
            icono.AddToClassList("plan-fila__icono");
            Add(icono);
            var columna = new VisualElement { pickingMode = PickingMode.Ignore };
            columna.AddToClassList("plan-fila__textos");
            Add(columna);
            Titulo = new Label(textos(ClavesTexto.SitioAqui)) { name = "ficha-anadir-sitio-titulo", pickingMode = PickingMode.Ignore };
            Titulo.AddToClassList("t-label");
            columna.Add(Titulo);
            Ayuda = new Label(textos(ClavesTexto.SitioAquiAyuda)) { name = "ficha-anadir-sitio-ayuda", pickingMode = PickingMode.Ignore };
            Ayuda.AddToClassList("t-caption"); Ayuda.AddToClassList("plan-fila__ayuda");
            columna.Add(Ayuda);
        }

        public void Pulsar() => alPulsar?.Invoke();

        /// <summary>Lo que lee TalkBack: título y ayuda.</summary>
        public string Anuncio => Titulo.text + ". " + Ayuda.text;
    }
}
