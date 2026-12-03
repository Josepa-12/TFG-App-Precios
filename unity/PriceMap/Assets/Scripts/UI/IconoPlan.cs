using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public enum GlifoPlan { Lista, Asa, Check, Mas, Menos, Arriba, Abajo, Lapiz, Quitar, Info }

    /// <summary>
    /// Iconos del plan de tarde (historia 9.1; viewBox de 24 con trazo 2, Painter2D, nunca emojis): lista de paradas, asa de
    /// arrastre, marca, «+», flechas de subir y bajar, lápiz, aspa e información (9.2). Usan el color (USS color) del elemento y su tamaño.
    /// </summary>
    public sealed class IconoPlan : VisualElement
    {
        GlifoPlan glifo;
        public GlifoPlan Glifo { get => glifo; set { glifo = value; MarkDirtyRepaint(); } }

        public IconoPlan(GlifoPlan glifo)
        {
            this.glifo = glifo;
            AddToClassList("icono-plan");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Dibujar;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        void Dibujar(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float lado = Mathf.Min(r.width, r.height);
            if (lado <= 0f) return;
            Dibujar(mgc.painter2D, r.center, lado, resolvedStyle.color, glifo);
        }

        /// <summary>Dibuja el glifo centrado en <paramref name="c"/> dentro de un cuadrado de ese lado.</summary>
        public static void Dibujar(Painter2D p, Vector2 c, float lado, Color color, GlifoPlan glifo)
        {
            float s = lado / 24f;
            Vector2 V(float x, float y) => c + new Vector2(x - 12f, y - 12f) * s;
            p.strokeColor = color;
            p.fillColor = color;
            p.lineWidth = 2f * s;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            void Linea(float x0, float y0, float x1, float y1)
            {
                p.BeginPath(); p.MoveTo(V(x0, y0)); p.LineTo(V(x1, y1)); p.Stroke();
            }
            void Punto(float x, float y, float radio)
            {
                p.BeginPath(); p.Arc(V(x, y), radio * s, 0f, 360f); p.ClosePath(); p.Fill();
            }
            switch (glifo)
            {
                case GlifoPlan.Lista:
                    Linea(8, 6, 21, 6); Linea(8, 12, 21, 12); Linea(8, 18, 21, 18);
                    Punto(3.5f, 6, 1.2f); Punto(3.5f, 12, 1.2f); Punto(3.5f, 18, 1.2f);
                    break;
                case GlifoPlan.Asa:
                    foreach (float y in new[] { 6f, 12f, 18f }) { Punto(9, y, 1.4f); Punto(15, y, 1.4f); }
                    break;
                case GlifoPlan.Check:
                    p.BeginPath(); p.MoveTo(V(20, 6)); p.LineTo(V(9, 17)); p.LineTo(V(4, 12)); p.Stroke();
                    break;
                case GlifoPlan.Mas:
                    Linea(12, 5, 12, 19); Linea(5, 12, 19, 12);
                    break;
                case GlifoPlan.Menos:
                    Linea(5, 12, 19, 12);
                    break;
                case GlifoPlan.Arriba:
                    p.BeginPath(); p.MoveTo(V(18, 15)); p.LineTo(V(12, 9)); p.LineTo(V(6, 15)); p.Stroke();
                    break;
                case GlifoPlan.Abajo:
                    p.BeginPath(); p.MoveTo(V(6, 9)); p.LineTo(V(12, 15)); p.LineTo(V(18, 9)); p.Stroke();
                    break;
                case GlifoPlan.Lapiz:
                    p.BeginPath(); p.MoveTo(V(4, 20)); p.LineTo(V(5, 15.5f)); p.LineTo(V(16, 4.5f)); p.LineTo(V(19.5f, 8)); p.LineTo(V(8.5f, 19)); p.ClosePath(); p.Stroke();
                    break;
                case GlifoPlan.Quitar:
                    Linea(18, 6, 6, 18); Linea(6, 6, 18, 18);
                    break;
                case GlifoPlan.Info:
                    p.BeginPath(); p.Arc(V(12, 12), 9f * s, 0f, 360f); p.ClosePath(); p.Stroke();
                    Linea(12, 11, 12, 16); Punto(12, 8, 1.2f);
                    break;
            }
        }
    }
}
