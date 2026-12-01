using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public class EstrellaValoracion : Button
    {
        bool llena;
        public bool Llena
        {
            get => llena;
            set { llena = value; EnableInClassList("pregunta-estrella-llena", value); MarkDirtyRepaint(); }
        }
        public EstrellaValoracion(Action tocar) : base(tocar)
        {
            AddToClassList("pregunta-estrella"); focusable = false;
            generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                p.strokeColor = p.fillColor = resolvedStyle.color; p.lineWidth = 2;
                var centro = contentRect.center;
                float radio = Mathf.Min(16, Mathf.Min(contentRect.width, contentRect.height) / 2 - 2);
                p.BeginPath();
                for (int i = 0; i < 10; i++)
                {
                    float angulo = (-90 + i * 36) * Mathf.Deg2Rad;
                    var punto = centro + new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo)) * radio * (i % 2 == 0 ? 1 : .45f);
                    if (i == 0) p.MoveTo(punto); else p.LineTo(punto);
                }
                p.ClosePath(); if (llena) p.Fill(); p.Stroke();
            };
        }
    }
}
