using System;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Marcador de un lugar encima del mapa (como el prototipo, styles.css · .pin): cuadrado con el color
    /// de su plantilla, borde blanco, logo del tipo de negocio, punta abajo e insignia € si tiene precio;
    /// grande al seleccionarlo; sin precio, atenuado. El elemento mide 0×0 y está justo en la coordenada: la punta
    /// cae ahí y el resto cuelga hacia arriba (PantallaMapa.uss). No captura toques: el mapa sigue
    /// moviéndose al arrastrar encima; el toque que abre la ficha lo resuelve PantallaMapa con DistanciaDp.
    /// </summary>
    public class MarcadorLugar : VisualElement
    {
        public Lugar Lugar { get; }
        public bool TienePrecio { get; private set; }
        /// <summary>El marcador de la ficha abierta: grande y sin atenuar, tenga o no precio.</summary>
        public bool Seleccionado { get; private set; }
        public string Glifo { get; }
        /// <summary>Lo que lee TalkBack ("Clínica Areas, clínica privada, desde 20 €").</summary>
        public string Anuncio { get; private set; }
        /// <summary>Resumen del precio que enseña ahora (historia 4.10, parte 2: cambia con los aportes).</summary>
        public ResumenLugar Resumen { get; private set; }

        /// <summary>Cuerpo cuadrado (su marco es el que se da a TalkBack).</summary>
        public VisualElement Cuerpo { get; }
        public VisualElement Punta { get; }
        /// <summary>Insignia €; null si el lugar no tiene precio.</summary>
        public VisualElement Insignia { get; private set; }
        /// <summary>Etiqueta «%» roja de la esquina superior izquierda (historia 8.4); null sin oferta vigente.</summary>
        public VisualElement EtiquetaOferta { get; private set; }
        /// <summary>El lugar tiene alguna oferta vigente.</summary>
        public bool ConOferta { get; private set; }
        /// <summary>Insignia con el número de parada del plan de tarde (historia 9.1), arriba a la izquierda; null sin número.</summary>
        public Label Numero { get; private set; }
        /// <summary>Número de parada que enseña (1…); 0 sin número.</summary>
        public int NumeroParada { get; private set; }

        /// <summary>Si se ve ahora (delante de la cámara y dentro de la pantalla con margen).</summary>
        public bool Visible { get; private set; }
        /// <summary>Punto de la coordenada en dp del panel (donde cae la punta).</summary>
        public Vector2 Posicion { get; private set; }
        /// <summary>Distancia a la cámara: los más cercanos se pintan encima.</summary>
        public float Profundidad { get; private set; }
        /// <summary>Orden de llegada: desempata la ordenación por profundidad.</summary>
        internal int Indice { get; }

        readonly VisualElement logo;
        readonly Func<string, string> textos;
        bool colocado;

        public MarcadorLugar(Lugar lugar, ResumenLugar resumen, int indice = 0, Func<string, string> textos = null)
        {
            Lugar = lugar ?? throw new ArgumentNullException(nameof(lugar));
            this.textos = textos ?? Textos.T;
            Glifo = IconosLugar.GlifoDe(lugar.Tipo);
            Indice = indice;
            name = "marcador-" + lugar.Id;

            AddToClassList("marcador");
            AddToClassList(ClasePlantilla(lugar.Plantilla));
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform; // se mueve cada fotograma: solo cambia su transformación
            style.display = DisplayStyle.None;      // hasta la primera proyección

            var pin = Nuevo("marcador__pin");
            Add(pin);
            Cuerpo = Nuevo("marcador__cuerpo");
            pin.Add(Cuerpo);
            logo = Nuevo("marcador__logo");
            logo.generateVisualContent += DibujarLogo;
            Cuerpo.Add(logo);
            Punta = Nuevo("marcador__punta");
            Punta.generateVisualContent += DibujarPunta;
            pin.Add(Punta);
            CambiarResumen(resumen);
        }

        /// <summary>
        /// Pone el resumen del precio (historia 4.10, parte 2: los aportes lo cambian sin rehacer el marcador): insignia €,
        /// atenuación y anuncio de TalkBack. Un lugar público nunca tiene precio.
        /// </summary>
        public void CambiarResumen(ResumenLugar resumen)
        {
            TienePrecio = resumen != null && resumen.TienePrecio && !Lugar.Publico;
            Resumen = TienePrecio ? resumen : ResumenLugar.SinPrecio;
            Anuncio = AnuncioCompleto();
            EnableInClassList("marcador--sin-precio", !TienePrecio);
            if (TienePrecio && Insignia == null)
            {
                // El € se dibuja con vectores: con la fuente al 200 % un texto se saldría de la insignia
                Insignia = Nuevo("marcador__insignia");
                Insignia.generateVisualContent += DibujarEuro;
                Cuerpo.Add(Insignia);
            }
            else if (!TienePrecio && Insignia != null)
            {
                Insignia.RemoveFromHierarchy();
                Insignia = null;
            }
        }

        /// <summary>
        /// Pone o quita la etiqueta «%» (historia 8.4: hay una oferta vigente en el lugar) y añade «con oferta» al anuncio de TalkBack.
        /// </summary>
        public void CambiarOferta(bool hay)
        {
            hay &= !Lugar.Publico;
            if (hay == ConOferta) return;
            ConOferta = hay;
            if (hay)
            {
                EtiquetaOferta = Nuevo("marcador__oferta");
                EtiquetaOferta.name = "marcador-oferta";
                EtiquetaOferta.generateVisualContent += DibujarPorcentaje;
                Cuerpo.Add(EtiquetaOferta);
            }
            else
            {
                EtiquetaOferta?.RemoveFromHierarchy();
                EtiquetaOferta = null;
            }
            Anuncio = AnuncioCompleto();
        }

        /// <summary>
        /// Pone o quita la insignia con el número de parada del plan (historia 9.1; 0 o menos la quita) y añade «parada N del
        /// plan» al anuncio de TalkBack. No cambia con la fuente: es de tamaño fijo.
        /// </summary>
        public void PonerNumero(int numero)
        {
            if (numero < 0) numero = 0;
            if (numero == NumeroParada) return;
            NumeroParada = numero;
            EnableInClassList("marcador--con-numero", numero > 0);
            if (numero == 0)
            {
                Numero?.RemoveFromHierarchy();
                Numero = null;
            }
            else
            {
                if (Numero == null)
                {
                    Numero = new Label { name = "marcador-numero", pickingMode = PickingMode.Ignore };
                    Numero.AddToClassList("marcador__numero");
                    Numero.AddToClassList(EscalaFuente.ClaseFija);
                    Cuerpo.Add(Numero);
                }
                Numero.text = numero.ToString();
            }
            Anuncio = AnuncioCompleto();
        }

        string AnuncioCompleto() => TextoAnuncio(Lugar, Resumen, textos) + (ConOferta ? ", " + textos(ClavesTexto.MarcadorConOferta) : "")
            + (NumeroParada > 0 ? ", " + Textos.Formatear(textos(ClavesTexto.PlanMarcadorParada), NumeroParada) : "");

        static VisualElement Nuevo(string clase)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(clase);
            // Los colores llegan con el estilo: volver a dibujar cuando cambie la geometría
            e.RegisterCallback<GeometryChangedEvent>(_ => e.MarkDirtyRepaint());
            return e;
        }

        public static string ClasePlantilla(Plantilla p) => p switch
        {
            Plantilla.Hosteleria => "marcador--hosteleria",
            Plantilla.Ocio => "marcador--ocio",
            _ => "marcador--servicio",
        };

        /// <summary>
        /// "Nombre, tipo, desde 20 €" o "Nombre, tipo, aún no tiene precio". El tipo va en minúsculas y
        /// el precio con el formato es-ES de la UI (AD-10).
        /// </summary>
        public static string TextoAnuncio(Lugar lugar, ResumenLugar resumen, Func<string, string> textos)
        {
            // En castellano las minúsculas no dependen de la cultura (á, é, ñ...): invariante, igual en todo móvil
            string tipo = lugar.Tipo.ToLowerInvariant();
            var precio = resumen?.PrecioAnunciado;
            return precio == null
                ? Textos.Formatear(textos(ClavesTexto.MarcadorSinPrecio), lugar.Nombre, tipo)
                : Textos.Formatear(textos(ClavesTexto.MarcadorConPrecio), lugar.Nombre, tipo, FormatoPrecio.Euros(precio.Value.MinCent));
        }

        /// <summary>Lado del cuerpo en dp (--marcador o --marcador-sin-precio de Tokens.uss).</summary>
        public float LadoDp => Seleccionado ? 42f : 32f;
        /// <summary>Alto de la punta en dp (.marcador__punta de PantallaMapa.uss).</summary>
        public float PuntaDp => Seleccionado ? 8f : 6f;

        /// <summary>Cambia el tamaño visual y la zona de toque sin depender del resumen del precio.</summary>
        public void PonerSeleccionado(bool seleccionado)
        {
            if (Seleccionado == seleccionado) return;
            Seleccionado = seleccionado;
            EnableInClassList("marcador--seleccionado", seleccionado);
        }

        /// <summary>Rectángulo (dp del panel) que ocupan el cuerpo y la punta, que cuelgan hacia arriba de Posicion.</summary>
        public Rect ZonaDp => new Rect(Posicion.x - LadoDp / 2f, Posicion.y - PuntaDp - LadoDp, LadoDp, LadoDp + PuntaDp);

        /// <summary>
        /// Distancia (dp) de un punto del panel al marcador dibujado (cuerpo y punta): 0 si cae encima.
        /// La usa el toque en el mapa (historia 1.8): el marcador no captura toques.
        /// </summary>
        public float DistanciaDp(Vector2 punto)
        {
            var r = ZonaDp;
            float dx = Mathf.Max(0f, Mathf.Max(r.xMin - punto.x, punto.x - r.xMax));
            float dy = Mathf.Max(0f, Mathf.Max(r.yMin - punto.y, punto.y - r.yMax));
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Muestra u oculta el marcador; display solo se toca si cambia.</summary>
        internal void Mostrar(bool ver)
        {
            if (ver == Visible) return;
            Visible = ver;
            style.display = ver ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Lleva el marcador a su punto (dp del panel) moviendo solo su transformación.</summary>
        internal void Colocar(Vector2 dp, float profundidad)
        {
            Profundidad = profundidad;
            if (colocado && dp == Posicion) return;
            colocado = true;
            Posicion = dp;
            style.translate = new Translate(dp.x, dp.y);
        }

        /// <summary>Vuelve a dibujar los vectores (el color del € cambia con el tema).</summary>
        public void Repintar()
        {
            logo.MarkDirtyRepaint();
            Punta.MarkDirtyRepaint();
            Insignia?.MarkDirtyRepaint();
            EtiquetaOferta?.MarkDirtyRepaint();
        }

        void DibujarLogo(MeshGenerationContext mgc) =>
            IconosLugar.Dibujar(mgc.painter2D, Glifo, logo.contentRect, logo.resolvedStyle.color);

        // Triángulo blanco que apunta a la coordenada
        void DibujarPunta(MeshGenerationContext mgc)
        {
            var r = Punta.contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var p = mgc.painter2D;
            p.fillColor = Punta.resolvedStyle.color;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.center.x, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        // € con trazos: una C abierta a la derecha y dos barras
        void DibujarEuro(MeshGenerationContext mgc)
        {
            var r = Insignia.contentRect;
            float lado = Mathf.Min(r.width, r.height);
            if (lado <= 0f) return;
            DibujarEuro(mgc.painter2D, r.center, lado, Insignia.resolvedStyle.color);
        }

        // «%» con trazos (dos círculos y una barra), blanco: con la fuente al 200 % un texto se saldría de la etiqueta
        void DibujarPorcentaje(MeshGenerationContext mgc)
        {
            var r = EtiquetaOferta.contentRect;
            float lado = Mathf.Min(r.width, r.height);
            if (lado <= 0f) return;
            DibujarPorcentaje(mgc.painter2D, r.center, lado, EtiquetaOferta.resolvedStyle.color);
        }

        internal static void DibujarPorcentaje(Painter2D p, Vector2 c, float lado, Color color)
        {
            float radio = lado * 0.14f;
            p.strokeColor = color;
            p.lineWidth = Mathf.Max(1f, lado * 0.1f);
            p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(c + new Vector2(-lado * 0.2f, -lado * 0.2f), radio, 0f, 360f); p.Stroke();
            p.BeginPath(); p.Arc(c + new Vector2(lado * 0.2f, lado * 0.2f), radio, 0f, 360f); p.Stroke();
            p.BeginPath();
            p.MoveTo(c + new Vector2(lado * 0.27f, -lado * 0.27f)); p.LineTo(c + new Vector2(-lado * 0.27f, lado * 0.27f));
            p.Stroke();
        }

        internal static void DibujarEuro(Painter2D p, Vector2 c, float lado, Color color)
        {
            float radio = lado * 0.32f;
            p.strokeColor = color;
            p.lineWidth = Mathf.Max(1f, lado * 0.12f);
            p.lineCap = LineCap.Round;
            var centroC = c + new Vector2(lado * 0.08f, 0f);
            p.BeginPath();
            p.Arc(centroC, radio, -50f, 50f, ArcDirection.CounterClockwise);
            p.Stroke();
            float x0 = centroC.x - radio - lado * 0.16f, x1 = centroC.x + lado * 0.04f;
            float dy = radio * 0.32f;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, c.y - dy)); p.LineTo(new Vector2(x1, c.y - dy));
            p.MoveTo(new Vector2(x0, c.y + dy)); p.LineTo(new Vector2(x1, c.y + dy));
            p.Stroke();
        }
    }
}
