using System;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Escudo de la reputación (historia 5.4; maqueta A del 02/12/2026), dibujado con Painter2D: vacío en Nueva y relleno con
    /// una marca en Fiable y Experta. Colores del estilo (--rep-color, --rep-marca), que cambian con el tema.
    /// </summary>
    public sealed class IconoReputacion : VisualElement
    {
        static readonly CustomStyleProperty<Color> PropColor = new CustomStyleProperty<Color>("--rep-color");
        static readonly CustomStyleProperty<Color> PropMarca = new CustomStyleProperty<Color>("--rep-marca");

        public Reputacion Reputacion { get; private set; }
        /// <summary>Relleno con marca (Fiable y Experta); vacío en Nueva.</summary>
        public bool Relleno => Reputacion != Reputacion.Nueva;
        public Color ColorEscudo => customStyle.TryGetValue(PropColor, out var c) ? c : Color.clear;
        public Color ColorMarca => customStyle.TryGetValue(PropMarca, out var c) ? c : Color.clear;

        public IconoReputacion(Reputacion reputacion = Reputacion.Nueva)
        {
            name = "icono-reputacion";
            AddToClassList("icono-reputacion");
            pickingMode = PickingMode.Ignore;
            Reputacion = reputacion;
            generateVisualContent += Dibujar;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        public void Poner(Reputacion reputacion)
        {
            if (Reputacion == reputacion) return;
            Reputacion = reputacion;
            MarkDirtyRepaint();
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
            p.BeginPath();
            p.MoveTo(P(12f, 2f));
            p.LineTo(P(20f, 5.2f));
            p.LineTo(P(20f, 11f));
            p.BezierCurveTo(P(20f, 16.5f), P(16.5f, 20f), P(12f, 22f));
            p.BezierCurveTo(P(7.5f, 20f), P(4f, 16.5f), P(4f, 11f));
            p.LineTo(P(4f, 5.2f));
            p.ClosePath();
            if (Relleno)
            {
                p.fillColor = ColorEscudo;
                p.Fill();
                p.strokeColor = ColorMarca; p.lineWidth = 2f * k;
                p.BeginPath();
                p.MoveTo(P(8.2f, 12.2f)); p.LineTo(P(10.8f, 14.8f)); p.LineTo(P(15.8f, 9.2f));
                p.Stroke();
            }
            else
            {
                p.strokeColor = ColorEscudo; p.lineWidth = 1.8f * k;
                p.Stroke();
            }
        }
    }

    /// <summary>Textos de la reputación (los formatean la etiqueta, la hoja y la recompensa) y el peso de cada una.</summary>
    public static class TextosReputacion
    {
        public static string Nombre(Func<string, string> t, Reputacion r) => t(r == Reputacion.Experta ? ClavesTexto.ReputacionExperta
            : r == Reputacion.Fiable ? ClavesTexto.ReputacionFiable : ClavesTexto.ReputacionNueva);

        /// <summary>«1», «1,5» o «2».</summary>
        public static string Peso(Reputacion r) =>
            r.Peso().ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','); // coma decimal sin depender de la cultura del móvil

        public static string Aportes(Func<string, string> t, long aportes) =>
            Textos.Formatear(t(aportes == 1 ? ClavesTexto.ReputacionAporte : ClavesTexto.ReputacionAportes), aportes);

        /// <summary>«12 aportes · faltan 8 para la siguiente»; Experta, solo los aportes.</summary>
        public static string Detalle(Func<string, string> t, long aportes)
        {
            long faltan = ReglaReputacion.Faltan(aportes);
            if (faltan <= 0) return Aportes(t, aportes);
            return Aportes(t, aportes) + " · " + Textos.Formatear(t(faltan == 1 ? ClavesTexto.ReputacionFalta : ClavesTexto.ReputacionFaltan), faltan);
        }

        /// <summary>Lo que dice TalkBack de la etiqueta del perfil.</summary>
        public static string Lector(Func<string, string> t, long aportes) =>
            Textos.Formatear(t(ClavesTexto.ReputacionLector), Nombre(t, ReglaReputacion.De(aportes)), Detalle(t, aportes));

        /// <summary>«Tus avisos cuentan ×1,5».</summary>
        public static string Avisos(Func<string, string> t, Reputacion r) => Textos.Formatear(t(ClavesTexto.ReputacionAvisos), Peso(r));

        /// <summary>«¡Ahora eres Fiable!».</summary>
        public static string Ahora(Func<string, string> t, Reputacion r) => Textos.Formatear(t(ClavesTexto.ReputacionAhora), Nombre(t, r));
    }

    /// <summary>
    /// Píldora del perfil con la reputación (historia 5.4; maqueta A, 48 dp): escudo, «Fiable» y «12 aportes · faltan 8 para la
    /// siguiente». Toda ella es el botón que abre la hoja de detalle.
    /// </summary>
    public sealed class EtiquetaReputacion : Button
    {
        public IconoReputacion Icono { get; }
        public Label Nombre { get; }
        public Label Detalle { get; }
        readonly Func<string, string> textos;
        readonly Action alPulsar;
        public long Aportes { get; private set; }
        public Reputacion Reputacion => ReglaReputacion.De(Aportes);

        public EtiquetaReputacion(Func<string, string> textos, Action alPulsar) : base(alPulsar)
        {
            this.textos = textos; this.alPulsar = alPulsar;
            name = "perfil-reputacion"; text = ""; focusable = true;
            AddToClassList("reputacion-etiqueta");
            Icono = new IconoReputacion();
            Icono.AddToClassList("reputacion-etiqueta__icono");
            Add(Icono);
            var cuerpo = new VisualElement { name = "perfil-reputacion-cuerpo", pickingMode = PickingMode.Ignore };
            cuerpo.AddToClassList("reputacion-etiqueta__cuerpo");
            Nombre = new Label { name = "perfil-reputacion-nombre", pickingMode = PickingMode.Ignore };
            Nombre.AddToClassList("reputacion-etiqueta__nombre"); Nombre.AddToClassList("t-label");
            Detalle = new Label { name = "perfil-reputacion-detalle", pickingMode = PickingMode.Ignore };
            Detalle.AddToClassList("reputacion-etiqueta__detalle"); Detalle.AddToClassList("t-label");
            cuerpo.Add(Nombre); cuerpo.Add(Detalle);
            Add(cuerpo);
            Poner(0);
        }

        public void Poner(long aportes)
        {
            Aportes = Math.Max(0, aportes);
            Icono.Poner(Reputacion);
            Nombre.text = TextosReputacion.Nombre(textos, Reputacion);
            Detalle.text = TextosReputacion.Detalle(textos, Aportes);
        }

        /// <summary>Lo que hace al tocarla: abrir la hoja.</summary>
        public void Pulsar() => alPulsar?.Invoke();

        public string Lector => TextosReputacion.Lector(textos, Aportes);
    }
}
