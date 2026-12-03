using System;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Fila «Añadir al plan» de la ficha (historia 9.1, fila <c>plan-row</c> del prototipo): icono de lista, título con su
    /// ayuda debajo y «+» a la derecha. En el plan: borde y fondo azules, «En tu plan · parada N», «Toca para quitarlo del
    /// plan» y una marca. Se usa en la ficha de un lugar y en la de un punto libre.
    /// </summary>
    public sealed class BotonAnadirPlan : VisualElement
    {
        public const string ClaseEnPlan = "plan-fila--en-plan";
        readonly Func<string, string> textos;
        readonly Action alPulsar;
        readonly IconoPlan fin;

        public IconoPlan Icono { get; }
        public Label Titulo { get; }
        public Label Ayuda { get; }
        /// <summary>Posición (1…) de la parada en el plan; 0 si no está.</summary>
        public int Parada { get; private set; }
        public bool EnPlan => Parada > 0;

        public BotonAnadirPlan(Action alPulsar, Func<string, string> textos = null)
        {
            this.alPulsar = alPulsar;
            this.textos = textos ?? (c => Textos.T(c));
            name = "ficha-plan";
            AddToClassList("plan-fila");
            focusable = true;
            pickingMode = PickingMode.Position;
            this.AddManipulator(new Clickable(() => this.alPulsar?.Invoke()));
            RegisterCallback<NavigationSubmitEvent>(_ => this.alPulsar?.Invoke());
            Icono = new IconoPlan(GlifoPlan.Lista);
            Icono.AddToClassList("plan-fila__icono");
            Add(Icono);
            var columna = new VisualElement { pickingMode = PickingMode.Ignore };
            columna.AddToClassList("plan-fila__textos");
            Add(columna);
            Titulo = new Label { name = "ficha-plan-titulo", pickingMode = PickingMode.Ignore };
            Titulo.AddToClassList("t-label");
            columna.Add(Titulo);
            Ayuda = new Label { name = "ficha-plan-ayuda", pickingMode = PickingMode.Ignore };
            Ayuda.AddToClassList("t-caption"); Ayuda.AddToClassList("plan-fila__ayuda");
            columna.Add(Ayuda);
            fin = new IconoPlan(GlifoPlan.Mas);
            fin.AddToClassList("plan-fila__fin");
            Add(fin);
            Poner(0);
        }

        public void Pulsar() => alPulsar?.Invoke();

        /// <summary>Pone el estado: 0 = sin añadir; N = parada N del plan.</summary>
        public void Poner(int parada)
        {
            Parada = parada;
            EnableInClassList(ClaseEnPlan, parada > 0);
            Titulo.text = parada > 0 ? Textos.Formatear(textos(ClavesTexto.PlanFichaEnPlan), parada) : textos(ClavesTexto.PlanFichaAnadir);
            Ayuda.text = textos(parada > 0 ? ClavesTexto.PlanFichaEnPlanAyuda : ClavesTexto.PlanFichaAnadirAyuda);
            fin.Glifo = parada > 0 ? GlifoPlan.Check : GlifoPlan.Mas;
        }

        /// <summary>Lo que lee TalkBack: título y ayuda.</summary>
        public string Anuncio => Titulo.text + ". " + Ayuda.text;
    }
}
