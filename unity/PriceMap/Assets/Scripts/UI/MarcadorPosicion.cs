using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Posición del usuario encima del mapa (prototipo: app.js · updateMe): círculo azul con borde blanco y,
    /// con brújula, un cono translúcido hacia donde mira el móvil. Va por encima de los lugares y de los
    /// puntos de interés. Como los marcadores, mide 0×0 y está justo en la coordenada (se mueve con
    /// translate); no captura toques.
    ///
    /// Historia 2.7, parte 2c: navegando en coche es una flecha (sin cono) con el rumbo de la marcha, girada respecto
    /// al norte (rumbo − giro del mapa: con la cámara siguiendo, hacia arriba); sin señal del GPS, al 40 %;
    /// con la flecha, solo su disco (al 70 %).
    ///
    /// Cursor más grande (maqueta B del 22/11/2026): punto de 24 dp con borde de 4 y cono de 100; la flecha (30 dp,
    /// sin borde) va sobre un disco blanco de 48 dp con sombra suave que no gira.
    ///
    /// Historia 5.2: el cosmético de posición equipado (<see cref="PonerAspecto"/>) cambia el color del punto, el cono y la
    /// flecha (dorada o neón; la neón con un halo bajo el punto o el disco). El disco blanco, la sombra y el atenuado sin
    /// señal siguen igual. El coche usa un atlas de rumbos sin disco ni flecha, solo al navegar en coche;
    /// sin señal se atenúa entero y a pie conserva el punto clásico.
    /// </summary>
    public class MarcadorPosicion : VisualElement
    {
        /// <summary>Margen fuera de la pantalla (dp) en el que aún se coloca: lo que mide el cono (100 dp de lado,
        /// --posicion-cono) desde su centro.</summary>
        public const float MargenDp = 50f;
        /// <summary>Apertura total del cono (grados).</summary>
        const float AperturaCono = 60f;
        /// <summary>Opacidad del círculo y el cono sin señal del GPS (se quedan en su último sitio).</summary>
        public const float OpacidadSinSenal = 0.4f;
        /// <summary>Opacidad del disco de la flecha sin señal: con menos, en oscuro la flecha se confunde con él.</summary>
        public const float OpacidadDiscoSinSenal = 0.7f;
        /// <summary>Clase con la flecha y sin señal: la flecha, en --color-flecha-sin-senal.</summary>
        public const string ClaseSinSenal = "marcador-posicion--sin-senal";

        public VisualElement Punto { get; }
        public VisualElement Cono { get; }
        /// <summary>Disco blanco con sombra suave bajo la flecha (no gira); se ve y se oculta con ella.</summary>
        public VisualElement Disco { get; }
        /// <summary>Flecha de la navegación en coche (dibujada hacia arriba; la gira style.rotate).</summary>
        public VisualElement Flecha { get; }
        /// <summary>Halo del cosmético neón (historia 5.2), bajo el punto o bajo el disco de la flecha; sin neón no se ve.</summary>
        public VisualElement Halo { get; }
        public ImagenCoche Coche { get; }
        public bool CocheVisible { get; private set; }

        /// <summary>Clases del cosmético de posición en la raíz (historia 5.2): colores del punto, el cono y la flecha.</summary>
        public const string ClaseDorada = "marcador-posicion--dorada", ClaseNeon = "marcador-posicion--neon";
        /// <summary>Clase con la flecha a la vista (el halo neón crece hasta rodear el disco).</summary>
        public const string ClaseConFlecha = "marcador-posicion--con-flecha";

        /// <summary>El cosmético de posición que lleva (la clásica si no se ha puesto otro conocido).</summary>
        public string Aspecto { get; private set; } = CatalogoCosmeticos.PosicionClasica;

        /// <summary>Si el círculo se ve ahora (hay posición, delante de la cámara y dentro de la pantalla).</summary>
        public bool Visible { get; private set; }
        /// <summary>Si el cono se ve (visible y con brújula).</summary>
        public bool ConoVisible { get; private set; }
        /// <summary>Ángulo del cono en pantalla (grados, sentido horario desde arriba): rumbo − giro del mapa.</summary>
        public float AnguloCono { get; private set; }
        /// <summary>Si se ve la flecha (navegación en coche sin el cosmético coche): sin círculo ni cono.</summary>
        public bool FlechaVisible { get; private set; }
        /// <summary>Ángulo de la flecha en pantalla (grados, sentido horario desde arriba): rumbo − giro del mapa.</summary>
        public float AnguloFlecha { get; private set; }
        /// <summary>Sin señal del GPS: el círculo y el cono (o, con la flecha, su disco) atenuados.</summary>
        public bool Atenuado { get; private set; }
        /// <summary>Punto de la coordenada en dp del panel.</summary>
        public Vector2 Posicion { get; private set; }

        bool colocado;

        public MarcadorPosicion()
        {
            name = "marcador-posicion";
            AddToClassList("marcador-posicion");
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform; // se mueve cada fotograma
            style.display = DisplayStyle.None;

            Cono = new VisualElement { name = "marcador-posicion-cono", pickingMode = PickingMode.Ignore };
            Cono.AddToClassList("marcador-posicion__cono");
            Cono.generateVisualContent += DibujarCono;
            Cono.RegisterCallback<GeometryChangedEvent>(_ => Cono.MarkDirtyRepaint());
            Cono.style.display = DisplayStyle.None;
            Add(Cono);

            // Solo con la neón (lo enseña la hoja de estilos): bajo el punto o el disco, que no se atenúa aparte
            Halo = new VisualElement { name = "marcador-posicion-halo", pickingMode = PickingMode.Ignore };
            Halo.AddToClassList("marcador-posicion__halo");
            Add(Halo);

            Punto = new VisualElement { name = "marcador-posicion-punto", pickingMode = PickingMode.Ignore };
            Punto.AddToClassList("marcador-posicion__punto");
            Add(Punto);

            Disco = new VisualElement { name = "marcador-posicion-disco", pickingMode = PickingMode.Ignore };
            Disco.AddToClassList("marcador-posicion__disco");
            SombraSuave.Poner(Disco);
            Disco.style.display = DisplayStyle.None;
            Add(Disco);

            Flecha = new VisualElement { name = "marcador-posicion-flecha", pickingMode = PickingMode.Ignore };
            Flecha.AddToClassList("marcador-posicion__flecha");
            Flecha.generateVisualContent += DibujarFlecha;
            Flecha.RegisterCallback<GeometryChangedEvent>(_ => Flecha.MarkDirtyRepaint());
            Flecha.style.display = DisplayStyle.None;
            Add(Flecha);
            Coche = new ImagenCoche { name = "marcador-posicion-coche" };
            Coche.AddToClassList("marcador-posicion__coche");
            Coche.style.display = DisplayStyle.None;
            Add(Coche);
        }

        /// <summary>Ángulo en pantalla de un rumbo real con el mapa girado: (rumbo − giro) en [0, 360).</summary>
        public static float AnguloEnPantalla(float rumbo, float giro) => Mathf.Repeat(rumbo - giro, 360f);

        /// <summary>Recoloca el marcador con el tamaño de la pantalla actual.</summary>
        public void Actualizar(IMapa mapa, Coordenada? posicion, float? rumbo, float escalaDp,
            bool flecha = false, float? rumboFlecha = null, bool atenuado = false) =>
            Actualizar(mapa, posicion, rumbo, escalaDp, Screen.width, Screen.height, flecha, rumboFlecha, atenuado);

        /// <summary>
        /// Proyecta la posición con la cámara de este fotograma y orienta el cono. Sin posición, detrás de la
        /// cámara o fuera de la pantalla (con margen), se oculta. escalaDp convierte píxeles de pantalla en dp.
        /// Con flecha (navegando en coche), la flecha hacia rumboFlecha (sin él, al norte) en lugar del círculo y el cono;
        /// atenuado (sin señal), al 40 % el círculo y el cono o, con la flecha, solo su disco (al 70 %).
        /// </summary>
        public void Actualizar(IMapa mapa, Coordenada? posicion, float? rumbo, float escalaDp, float anchoPx, float altoPx,
            bool flecha = false, float? rumboFlecha = null, bool atenuado = false)
        {
            bool ver = false;
            if (mapa != null && posicion.HasValue && escalaDp > 0f && !float.IsNaN(escalaDp) && !float.IsInfinity(escalaDp))
            {
                var p = mapa.Proyectar(posicion.Value);
                var dp = new Vector2(p.X * escalaDp, p.Y * escalaDp);
                float ancho = anchoPx * escalaDp, alto = altoPx * escalaDp;
                ver = p.Delante && !float.IsNaN(dp.x) && !float.IsNaN(dp.y)
                      && dp.x >= -MargenDp && dp.x <= ancho + MargenDp && dp.y >= -MargenDp && dp.y <= alto + MargenDp;
                if (ver && (!colocado || dp != Posicion))
                {
                    colocado = true;
                    Posicion = dp;
                    style.translate = new Translate(dp.x, dp.y);
                }
            }
            if (ver != Visible)
            {
                Visible = ver;
                style.display = ver ? DisplayStyle.Flex : DisplayStyle.None;
            }

            // Con la flecha solo se atenúa el disco (los dos a la vez se confundían en oscuro); sin ella, todo
            bool conCoche = ver && flecha && Aspecto == CatalogoCosmeticos.PosicionCoche;
            bool conFlecha = ver && flecha && !conCoche;
            CocheVisible = conCoche;
            Coche.Mostrar(conCoche);
            if (conCoche) Coche.Rumbo = AnguloEnPantalla(rumboFlecha ?? 0f, mapa.Giro);
            Atenuado = atenuado;
            Atenuar(this, atenuado && !conFlecha, OpacidadSinSenal);
            Atenuar(Disco, atenuado && conFlecha, OpacidadDiscoSinSenal);
            Atenuar(Halo, atenuado && conFlecha, OpacidadDiscoSinSenal); // el halo neón, como el disco que rodea
            if (ClassListContains(ClaseSinSenal) != (atenuado && conFlecha))
            {
                EnableInClassList(ClaseSinSenal, atenuado && conFlecha);
                Flecha.MarkDirtyRepaint(); // su color llega con el estilo
            }

            if (conFlecha)
            {
                float angulo = AnguloEnPantalla(rumboFlecha ?? 0f, mapa.Giro);
                if (!FlechaVisible || !Mathf.Approximately(angulo, AnguloFlecha))
                {
                    AnguloFlecha = angulo;
                    Flecha.style.rotate = new Rotate(new Angle(angulo, AngleUnit.Degree));
                }
            }
            if (conFlecha != FlechaVisible)
            {
                FlechaVisible = conFlecha;
                Flecha.style.display = conFlecha ? DisplayStyle.Flex : DisplayStyle.None;
                Disco.style.display = conFlecha ? DisplayStyle.Flex : DisplayStyle.None;
                EnableInClassList(ClaseConFlecha, conFlecha);
            }

            Punto.style.display = ver && !flecha ? DisplayStyle.Flex : DisplayStyle.None;
            bool cono = ver && !flecha && rumbo.HasValue;
            if (cono)
            {
                float angulo = AnguloEnPantalla(rumbo.Value, mapa.Giro);
                if (!ConoVisible || !Mathf.Approximately(angulo, AnguloCono))
                {
                    AnguloCono = angulo;
                    Cono.style.rotate = new Rotate(new Angle(angulo, AngleUnit.Degree));
                }
            }
            if (cono != ConoVisible)
            {
                ConoVisible = cono;
                Cono.style.display = cono ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // Solo escribe el estilo si cambia (se llama en cada fotograma)
        static void Atenuar(VisualElement e, bool atenuado, float opacidad)
        {
            if (atenuado == (e.style.opacity.keyword == StyleKeyword.Undefined)) return;
            e.style.opacity = atenuado ? new StyleFloat(opacidad) : new StyleFloat(StyleKeyword.Null);
        }

        /// <summary>
        /// Cosmético de posición (historia 5.2): dorada o neón cambian el punto, el cono y la flecha (la neón con halo);
        /// coche sustituye la flecha por imágenes durante la navegación en coche; otro id o null, la clásica.
        /// Al momento, sin animar.
        /// </summary>
        public void PonerAspecto(string id)
        {
            var nuevo = id == CatalogoCosmeticos.PosicionDorada || id == CatalogoCosmeticos.PosicionNeon || id == CatalogoCosmeticos.PosicionCoche ? id : CatalogoCosmeticos.PosicionClasica;
            if (nuevo == Aspecto) return;
            Aspecto = nuevo;
            EnableInClassList(ClaseDorada, nuevo == CatalogoCosmeticos.PosicionDorada);
            EnableInClassList(ClaseNeon, nuevo == CatalogoCosmeticos.PosicionNeon);
            Repintar(); // el cono y la flecha toman el color nuevo con el estilo (se dibujan ya resuelto)
        }

        /// <summary>Vuelve a dibujar el cono (su color llega con el estilo).</summary>
        public void Repintar()
        {
            Cono.MarkDirtyRepaint();
            Flecha.MarkDirtyRepaint();
        }

        // Sector circular desde el centro del elemento hacia arriba (0° = arriba); el giro lo pone style.rotate
        void DibujarCono(MeshGenerationContext mgc)
        {
            var r = Cono.contentRect;
            float radio = Mathf.Min(r.width, r.height) * 0.5f;
            if (radio <= 0f) return;
            var c = r.center;
            var p = mgc.painter2D;
            p.fillColor = Cono.resolvedStyle.color;
            // Painter2D mide los ángulos desde +X en sentido horario (Y hacia abajo): arriba = -90°
            p.BeginPath();
            p.MoveTo(c);
            p.Arc(c, radio, -90f - AperturaCono / 2f, -90f + AperturaCono / 2f);
            p.ClosePath();
            p.Fill();
        }

        // Flecha de navegación hacia arriba (punta arriba, muesca abajo) que llena el elemento: relleno con su color
        // (--color-flecha), sin borde (el disco blanco de debajo la separa del mapa)
        void DibujarFlecha(MeshGenerationContext mgc)
        {
            var r = Flecha.contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            Vector2 P(float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);
            var p = mgc.painter2D;
            p.fillColor = Flecha.resolvedStyle.color;
            p.BeginPath();
            p.MoveTo(P(0.5f, 0.08f));
            p.LineTo(P(0.88f, 0.9f));
            p.LineTo(P(0.5f, 0.72f));
            p.LineTo(P(0.12f, 0.9f));
            p.ClosePath();
            p.Fill();
        }
    }
}
