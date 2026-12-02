using System;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Anillo de XP del nivel alrededor del avatar (historia 4.11, parte 3; maqueta A del 02/12/2026): pista --anillo-pista
    /// (border) y arco --anillo-color (accent) desde arriba en sentido horario, con Painter2D. Llena su elemento (va
    /// detrás de la foto o la inicial, que se encogen dentro del mismo tamaño). Al ganar XP avanza en 0,6 s; si sube de
    /// nivel, se llena, cambia el número (la insignia) y vuelve a empezar desde 0. Sin animar, salta al valor final.
    /// </summary>
    public sealed class AnilloNivel : VisualElement
    {
        public const string Clase = "anillo-nivel";
        public const float DuracionS = .6f;

        static readonly CustomStyleProperty<Color> PropColor = new CustomStyleProperty<Color>("--anillo-color");
        static readonly CustomStyleProperty<Color> PropPista = new CustomStyleProperty<Color>("--anillo-pista");
        static readonly CustomStyleProperty<float> PropGrosor = new CustomStyleProperty<float>("--anillo-grosor");

        readonly Label insignia;
        IVisualElementScheduledItem animacion;
        double inicio;
        float desde, hasta; // XP total pintada al empezar y la de destino

        /// <summary>Reloj en segundos (las pruebas lo sustituyen).</summary>
        public Func<double> Reloj { get; set; } = () => Time.realtimeSinceStartupAsDouble;
        /// <summary>El nivel de destino; null: sin anillo (sin sesión, sin tipo o negocio).</summary>
        public Nivel? Destino { get; private set; }
        /// <summary>El número de nivel que se ve ahora (el de la insignia).</summary>
        public long Numero { get; private set; }
        /// <summary>La parte del anillo llena ahora (0..1).</summary>
        public float Fraccion { get; private set; }
        public bool Animando => animacion != null;
        /// <summary>Colores y grosor (dp) resueltos del estilo (cambian con el tema).</summary>
        public Color ColorAnillo => customStyle.TryGetValue(PropColor, out var c) ? c : Color.clear;
        public Color ColorPista => customStyle.TryGetValue(PropPista, out var c) ? c : Color.clear;
        public float Grosor => customStyle.TryGetValue(PropGrosor, out var g) && g > 0f ? g : 3f;

        /// <param name="insignia">La etiqueta con el número de nivel (va encima de la foto, fuera de este elemento).</param>
        public AnilloNivel(Label insignia = null)
        {
            this.insignia = insignia;
            name = "anillo-nivel";
            AddToClassList(Clase);
            pickingMode = PickingMode.Ignore;
            style.display = DisplayStyle.None;
            if (insignia != null) insignia.style.display = DisplayStyle.None;
            generateVisualContent += Dibujar;
            // Al cambiar de tema cambian --anillo-color y --anillo-pista: se repinta
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        static float Total => ParametrosNegocio.XpPorNivel;
        static float XpDe(Nivel n) => (n.Numero - 1) * Total + n.Progreso;

        /// <summary>Pone el nivel (null lo quita). Avanza en 0,6 s si ya se veía uno con XP y la XP sube; si no, salta.</summary>
        public void Poner(Nivel? nivel, bool sinAnimar)
        {
            var antes = Destino;
            Destino = nivel;
            bool visible = nivel != null;
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (insignia != null) insignia.style.display = style.display;
            if (!visible) { Parar(); return; }
            float objetivo = XpDe(nivel.Value);
            if (Animando && !sinAnimar && objetivo == hasta) return; // el mismo destino: sigue la animación que ya va
            float actual = antes == null ? objetivo : (Numero - 1) * Total + Fraccion * Total;
            // Desde 0 XP no se anima: es la carga (ServicioProgreso empieza a 0 hasta leer el servidor), no una ganancia
            if (sinAnimar || antes == null || actual <= 0f || objetivo <= actual)
            {
                Parar();
                Pintar(objetivo, nivel.Value);
                return;
            }
            desde = actual; hasta = objetivo; inicio = Reloj();
            if (animacion == null) animacion = schedule.Execute(Avanzar).Every(16);
        }

        /// <summary>Un paso de la animación (lo llama el planificador cada 16 ms; las pruebas, a mano).</summary>
        public void Avanzar()
        {
            if (Destino == null) { Parar(); return; }
            float t = Mathf.Clamp01((float)(Reloj() - inicio) / DuracionS);
            if (t >= 1f) { Parar(); Pintar(hasta, Destino.Value); return; }
            float suave = 1f - (1f - t) * (1f - t) * (1f - t); // ease-out cúbica
            Pintar(Mathf.Lerp(desde, hasta, suave), null);
        }

        void Parar()
        {
            animacion?.Pause();
            animacion = null;
        }

        // final != null: el valor exacto del destino (el anillo lleno de un nivel recién subido se ve como 0 del siguiente)
        void Pintar(float xp, Nivel? final)
        {
            long numero; float fraccion;
            if (final != null) { numero = final.Value.Numero; fraccion = final.Value.Progreso / Total; }
            else
            {
                numero = 1 + (long)Mathf.Floor(xp / Total);
                fraccion = (xp - (numero - 1) * Total) / Total;
            }
            Fraccion = Mathf.Clamp01(fraccion);
            if (numero != Numero || insignia != null && insignia.text != numero.ToString())
            {
                Numero = numero;
                if (insignia != null) insignia.text = numero.ToString();
            }
            MarkDirtyRepaint();
        }

        void Dibujar(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float grosor = Grosor;
            float radio = Mathf.Min(r.width, r.height) * .5f - grosor * .5f;
            if (radio <= 0f) return;
            var c = r.center;
            var p = mgc.painter2D;
            p.lineWidth = grosor;
            p.lineCap = LineCap.Butt;
            p.strokeColor = ColorPista;
            p.BeginPath();
            p.Arc(c, radio, 0f, 360f);
            p.Stroke();
            if (Fraccion <= 0f) return;
            // Painter2D mide los ángulos desde +X en sentido horario (Y hacia abajo): arriba = -90°
            p.strokeColor = ColorAnillo;
            p.BeginPath();
            p.Arc(c, radio, -90f, -90f + 360f * Fraccion);
            p.Stroke();
        }
    }
}
