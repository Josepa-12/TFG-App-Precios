using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Botón «Avísame si cambia» de la ficha (historia 7.3, maqueta B): 44 dp, borde de control, una campana dibujada con
    /// vectores y el texto. Activado: fondo azul claro, campana llena y «Te avisaremos»; otro toque lo desactiva (lo decide
    /// quien lo usa). Sin precio, «Avísame cuando tenga precio».
    /// </summary>
    public class BotonAvisame : VisualElement
    {
        public const string ClaseActivo = "avisame--activo";
        /// <summary>Lado de la campana (dp).</summary>
        public const float TamanoIcono = 18f;

        readonly Action alPulsar;
        readonly Func<string, string> textos;

        public VisualElement Campana { get; }
        public Label Texto { get; }
        public bool Activo { get; private set; }
        public bool SinPrecio { get; private set; }

        public BotonAvisame(Action alPulsar, Func<string, string> textos = null)
        {
            this.alPulsar = alPulsar;
            this.textos = textos ?? (c => Textos.T(c));
            name = "ficha-avisame";
            AddToClassList("avisame");
            focusable = true;
            pickingMode = PickingMode.Position;
            this.AddManipulator(new Clickable(() => this.alPulsar?.Invoke()));
            RegisterCallback<NavigationSubmitEvent>(_ => this.alPulsar?.Invoke());

            Campana = new VisualElement { name = "ficha-avisame-campana", pickingMode = PickingMode.Ignore };
            Campana.AddToClassList("avisame__icono");
            Campana.generateVisualContent += Dibujar;
            // El color cambia con el tema y con el estado: se vuelve a dibujar
            Campana.RegisterCallback<GeometryChangedEvent>(_ => Campana.MarkDirtyRepaint());
            Campana.RegisterCallback<CustomStyleResolvedEvent>(_ => Campana.MarkDirtyRepaint());
            Add(Campana);
            Texto = new Label { name = "ficha-avisame-texto", pickingMode = PickingMode.Ignore };
            Texto.AddToClassList("avisame__texto");
            Texto.AddToClassList("t-meta-fuerte");
            Add(Texto);
            Poner(false, false);
        }

        /// <summary>Lo que hace el botón al tocarlo (también TalkBack y las pruebas).</summary>
        public void Pulsar() => alPulsar?.Invoke();

        /// <summary>Estado y texto: «Te avisaremos» si está activo; si no, «Avísame si cambia» o, sin precio, «…cuando tenga precio».</summary>
        public void Poner(bool activo, bool sinPrecio)
        {
            Activo = activo;
            SinPrecio = sinPrecio;
            EnableInClassList(ClaseActivo, activo);
            Texto.text = Anuncio;
            Campana.MarkDirtyRepaint();
        }

        /// <summary>Lo que se ve y lo que lee TalkBack (el estado lo dice «seleccionado»).</summary>
        public string Anuncio => textos(Activo ? ClavesTexto.VigilanciaActivo
            : SinPrecio ? ClavesTexto.VigilanciaBotonSinPrecio : ClavesTexto.VigilanciaBoton);

        // Campana (viewBox de 24): "M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" y badajo "M10.3 21a1.94 1.94 0 0 0 3.4 0"
        void Dibujar(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D;
            var c = Campana.contentRect.center;
            var color = Campana.resolvedStyle.color;
            p.strokeColor = color;
            p.fillColor = color;
            p.lineWidth = 2f * TamanoIcono / 24f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            float s = TamanoIcono / 24f;
            Vector2 V(float x, float y) => c + new Vector2(x - 12f, y - 12f) * s;
            p.BeginPath();
            p.MoveTo(V(6f, 8f));
            p.Arc(V(12f, 8f), 6f * s, 180f, 360f, ArcDirection.Clockwise);
            p.BezierCurveTo(V(18f, 15f), V(21f, 17f), V(21f, 17f));
            p.LineTo(V(3f, 17f));
            p.BezierCurveTo(V(3f, 17f), V(6f, 15f), V(6f, 8f));
            p.ClosePath();
            if (Activo) p.Fill(); else p.Stroke();
            p.BeginPath();
            p.MoveTo(V(10.3f, 21f));
            p.BezierCurveTo(V(10.6f, 21.7f), V(11.3f, 22f), V(12f, 22f));
            p.BezierCurveTo(V(12.7f, 22f), V(13.4f, 21.7f), V(13.7f, 21f));
            p.Stroke();
        }
    }
}
