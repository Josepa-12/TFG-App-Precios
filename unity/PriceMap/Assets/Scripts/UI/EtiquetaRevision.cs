using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Triángulo de aviso con una exclamación (historia 7.2; maqueta A del 02/12/2026), dibujado con Painter2D. Color del
    /// estilo (--aviso-color), que cambia con el tema: el icono y el texto acompañan al color, que no va solo.
    /// </summary>
    public sealed class IconoAviso : VisualElement
    {
        static readonly CustomStyleProperty<Color> PropColor = new CustomStyleProperty<Color>("--aviso-color");
        public Color Color => customStyle.TryGetValue(PropColor, out var c) ? c : Color.clear;

        public IconoAviso()
        {
            name = "icono-aviso";
            AddToClassList("icono-aviso");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Dibujar;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        void Dibujar(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float lado = Mathf.Min(r.width, r.height);
            if (lado <= 0f) return;
            float k = lado / 24f;
            var origen = new Vector2(r.center.x - lado * .5f, r.center.y - lado * .5f);
            Vector2 P(float x, float y) => origen + new Vector2(x * k, y * k);
            var p = mgc.painter2D;
            p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.strokeColor = Color; p.lineWidth = 2f * k;
            p.BeginPath();
            p.MoveTo(P(12f, 3.5f)); p.LineTo(P(22f, 20.5f)); p.LineTo(P(2f, 20.5f)); p.ClosePath();
            p.Stroke();
            p.BeginPath(); p.MoveTo(P(12f, 9.5f)); p.LineTo(P(12f, 14.5f)); p.Stroke();
            p.fillColor = Color;
            p.BeginPath(); p.Arc(P(12f, 17.6f), 1.15f * k, 0f, 360f); p.Fill();
        }
    }

    /// <summary>
    /// Chip «En revisión» de una fila de la ficha (historia 7.2; opción A): icono + texto + color de aviso. Al tocarla se
    /// despliega o se pliega la explicación (lo decide la ficha con <see cref="AlPulsar"/>). También sirve, sin pulsación, de
    /// «Puede que haya cerrado» bajo el nombre del lugar.
    /// </summary>
    public sealed class EtiquetaRevision : Button
    {
        public IconoAviso Icono { get; }
        public Label Texto { get; }
        readonly Action alPulsar;

        public EtiquetaRevision(string texto, Action alPulsar = null) : base(alPulsar)
        {
            this.alPulsar = alPulsar;
            text = "";
            name = "etiqueta-revision";
            AddToClassList("etiqueta-revision");
            // La pastilla es lo que se ve; el botón entero (44 dp de alto) es la zona que se toca
            var pastilla = new VisualElement { name = "etiqueta-revision-pastilla", pickingMode = PickingMode.Ignore };
            pastilla.AddToClassList("etiqueta-revision__pastilla");
            Add(pastilla);
            Icono = new IconoAviso();
            Icono.AddToClassList("etiqueta-revision__icono");
            pastilla.Add(Icono);
            Texto = new Label(texto) { name = "etiqueta-revision-texto", pickingMode = PickingMode.Ignore };
            Texto.AddToClassList("etiqueta-revision__texto");
            Texto.AddToClassList("t-meta-fuerte");
            pastilla.Add(Texto);
            if (alPulsar == null) { pickingMode = PickingMode.Ignore; focusable = false; AddToClassList("etiqueta-revision--fija"); }
        }

        /// <summary>Si se puede tocar (el de «Puede que haya cerrado» es solo texto).</summary>
        public bool Pulsable => alPulsar != null;

        /// <summary>Lo que hace al tocarla (también TalkBack).</summary>
        public void Pulsar() => alPulsar?.Invoke();
    }
}
