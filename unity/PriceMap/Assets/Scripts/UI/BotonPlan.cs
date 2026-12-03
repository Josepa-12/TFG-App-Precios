using System;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Botón «Plan» del mapa (historia 9.1, maqueta opción A): chip de cristal de 38 dp bajo la píldora del filtro, con el
    /// icono de lista y «Plan · N paradas». Solo con paradas; PantallaMapa lo oculta mientras se elige o se navega una ruta.
    /// </summary>
    public sealed class BotonPlan : VisualElement
    {
        readonly Func<string, string> textos;
        readonly Action alPulsar;
        public IconoPlan Icono { get; }
        public Label Texto { get; }
        public int Paradas { get; private set; }
        /// <summary>Número de la parada que toca durante el recorrido (9.3); 0 sin recorrido.</summary>
        public int Actual { get; private set; }

        public BotonPlan(Action alPulsar, Func<string, string> textos = null)
        {
            this.alPulsar = alPulsar;
            this.textos = textos ?? (c => Textos.T(c));
            name = "boton-plan";
            AddToClassList("boton-plan");
            focusable = true;
            pickingMode = PickingMode.Position;
            this.AddManipulator(new Clickable(() => this.alPulsar?.Invoke()));
            RegisterCallback<NavigationSubmitEvent>(_ => this.alPulsar?.Invoke());
            SombraSuave.Poner(this);
            Semicirculo.Mantener(this);
            Icono = new IconoPlan(GlifoPlan.Lista);
            Icono.AddToClassList("boton-plan__icono");
            Add(Icono);
            Texto = new Label { name = "boton-plan-texto", pickingMode = PickingMode.Ignore };
            Texto.AddToClassList("boton-plan__texto");
            Texto.AddToClassList("t-label");
            Add(Texto);
            style.display = DisplayStyle.None;
        }

        /// <summary>Lo que hace el botón al tocarlo (también TalkBack y las pruebas).</summary>
        public void Pulsar() => alPulsar?.Invoke();

        /// <summary>Número de paradas: «Plan · 1 parada», «Plan · 3 paradas».</summary>
        public void Poner(int paradas, int actual = 0)
        {
            if (Paradas == paradas && Actual == actual && Texto.text.Length > 0) return;
            Paradas = paradas;
            Actual = actual;
            Texto.text = Anuncio;
        }

        /// <summary>«Plan · parada 2 de 3» durante el recorrido; si no, «Plan · 3 paradas».</summary>
        public string Anuncio => Actual > 0 ? Textos.Formatear(textos(ClavesTexto.PlanBotonRecorrido), Actual, Paradas)
            : Paradas == 1 ? textos(ClavesTexto.PlanBotonUna) : Textos.Formatear(textos(ClavesTexto.PlanBoton), Paradas);

        public bool Visible => style.display.value != DisplayStyle.None;
        public void Mostrar(bool ver) => style.display = ver ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
