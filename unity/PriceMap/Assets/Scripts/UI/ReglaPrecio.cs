using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Regla sin inercia: solo marcas visibles, 24 dp por euro y arrastre capturado.</summary>
    public sealed class ReglaPrecio : VisualElement
    {
        public const float Paso = 24f;
        public event Action<int> Cambiado;
        int valor = 1000, puntero = -1, inicio;
        float xInicial;
        bool arrastrando;
        // Se reutilizan para no acumular textos en EscalaFuente durante el arrastre.
        readonly List<Label> etiquetas = new List<Label>();
        readonly VisualElement bordes = new VisualElement();
        readonly VisualElement marcas = new VisualElement();
        readonly VisualElement indicador = new VisualElement();
        public int Valor
        {
            get => valor;
            set { valor = Mathf.Clamp(value, 1, ParametrosNegocio.AporteMaximoCent); Actualizar(); }
        }
        public ReglaPrecio()
        {
            AddToClassList("regla-precio");
            marcas.pickingMode = PickingMode.Ignore; marcas.style.position = Position.Absolute;
            marcas.style.left = marcas.style.right = marcas.style.top = marcas.style.bottom = 0;
            Add(marcas);
            bordes.AddToClassList("regla-precio-bordes"); bordes.pickingMode = PickingMode.Ignore; Add(bordes);
            bordes.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float w = bordes.contentRect.width, h = bordes.contentRect.height;
                for (int i = 0; i < 28; i++)
                {
                    var c = bordes.resolvedStyle.color; c.a *= 1 - i / 28f; p.fillColor = c;
                    foreach (float x in new[] { (float)i, w - i - 1 })
                    { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x + 1, 0)); p.LineTo(new Vector2(x + 1, h)); p.LineTo(new Vector2(x, h)); p.ClosePath(); p.Fill(); }
                }
            };
            indicador.AddToClassList("regla-precio-indicador"); indicador.pickingMode = PickingMode.Ignore; Add(indicador);
            generateVisualContent += Dibujar;
            indicador.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; p.fillColor = indicador.resolvedStyle.color; p.strokeColor = p.fillColor; p.lineWidth = 2;
                float x = indicador.contentRect.width / 2;
                p.BeginPath(); p.MoveTo(new Vector2(x - 6, 0)); p.LineTo(new Vector2(x + 6, 0)); p.LineTo(new Vector2(x, 8)); p.ClosePath(); p.Fill();
                p.BeginPath(); p.MoveTo(new Vector2(x, 46)); p.LineTo(new Vector2(x, 72)); p.Stroke();
            };
            RegisterCallback<GeometryChangedEvent>(_ => Actualizar());
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (!enabledInHierarchy || puntero >= 0 || e.button != 0) return;
                puntero = e.pointerId; xInicial = e.position.x; inicio = valor; arrastrando = false;
                this.CapturePointer(puntero); e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (puntero != e.pointerId) return;
                float desplazamiento = e.position.x - xInicial;
                if (!arrastrando && desplazamiento == 0) { e.StopPropagation(); return; }
                if (!arrastrando) { inicio = ReglaImporte.RedondearEuro(inicio); arrastrando = true; }
                Cambiar(inicio - Mathf.RoundToInt(desplazamiento / Paso) * 100); e.StopPropagation();
            });
            RegisterCallback<PointerUpEvent>(e => { if (puntero == e.pointerId) { Soltar(); e.StopPropagation(); } });
            RegisterCallback<PointerCancelEvent>(e => { if (puntero == e.pointerId) Soltar(); });
            RegisterCallback<PointerCaptureOutEvent>(_ => puntero = -1);
            RegisterCallback<DetachFromPanelEvent>(_ => Soltar());
        }
        void Soltar() { int id = puntero; puntero = -1; if (id >= 0 && this.HasPointerCapture(id)) this.ReleasePointer(id); }
        void Cambiar(int nuevo) { Valor = Mathf.Clamp(nuevo, 100, ParametrosNegocio.AporteMaximoCent); Cambiado?.Invoke(valor); }
        public void Subir() { if (enabledInHierarchy) Cambiar((valor / 100 + 1) * 100); }
        public void Bajar() { if (enabledInHierarchy) Cambiar(((valor - 1) / 100) * 100); }
        void Actualizar()
        {
            float ancho = contentRect.width;
            if (float.IsNaN(ancho) || ancho <= 0) return;
            float centro = valor / 100f;
            int radio = Mathf.CeilToInt(ancho / Paso / 2) + 1;
            int indice = 0;
            for (int euro = Mathf.Max(1, Mathf.FloorToInt(centro) - radio); euro <= Mathf.Min(ParametrosNegocio.AporteMaximoCent / 100, centro + radio); euro++)
            {
                if (euro % 5 != 0) continue;
                if (indice == etiquetas.Count)
                {
                    var nueva = new Label { pickingMode = PickingMode.Ignore }; nueva.AddToClassList("t-meta");
                    nueva.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(marcas, EscalaFuente.Sistema));
                    etiquetas.Add(nueva); marcas.Add(nueva);
                }
                var l = etiquetas[indice++]; l.text = euro.ToString(); l.style.display = DisplayStyle.Flex;
                l.style.position = Position.Absolute; l.style.left = ancho / 2 + (euro - centro) * Paso - 35;
                l.style.top = 10; l.style.width = 70; l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            for (; indice < etiquetas.Count; indice++) etiquetas[indice].style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }
        void Dibujar(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float ancho = contentRect.width, centro = valor / 100f;
            int radio = Mathf.CeilToInt(ancho / Paso / 2) + 1;
            for (int euro = Mathf.Max(1, Mathf.FloorToInt(centro) - radio); euro <= Mathf.Min(ParametrosNegocio.AporteMaximoCent / 100, centro + radio); euro++)
            {
                float x = ancho / 2 + (euro - centro) * Paso;
                var color = resolvedStyle.color; color.a *= Mathf.Clamp01(Mathf.Min(x, ancho - x) / 28f);
                p.strokeColor = color; p.lineWidth = 1;
                p.BeginPath(); p.MoveTo(new Vector2(x, euro % 5 == 0 ? 46 : 56)); p.LineTo(new Vector2(x, 72)); p.Stroke();
            }
        }
    }
}
