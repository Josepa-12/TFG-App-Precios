namespace PriceMap.Dominio
{
    /// <summary>
    /// Único sitio de los parámetros de negocio (AD-14). Nadie más declara estos umbrales.
    /// Las siguientes historias añaden aquí los suyos (aportes, reputación, recompensas...).
    /// </summary>
    public static class ParametrosNegocio
    {
        public const int SitiosPorDia = 5, SitiosTotal = 50, SitiosSiConfirmar = 2, SitiosNoOcultar = 3;
        public const int SitiosAportesConfirmado = 5;
        public const double SitiosDistanciaDuplicado = 50;
        public const int SitiosDistanciaNombre = 2;
        public const int PrecioInicialCent = 1000;
        public const int AporteMaximoCent = 10000000;
        public const int AporteEsperaSegundos = 8;

        // Visitas (historia 4.2)
        /// <summary>FR22: visita a 5 min o menos del destino; el día del id es UTC.</summary>
        public const int VisitaSegundosRestantes = 300;
        // Pregunta de llegada (historia 4.3)
        /// <summary>FR23: la pregunta llega esta espera (en minutos) después de crear la visita.</summary>
        public const int PreguntaMinutosEspera = 60;
        /// <summary>FR29: una visita sin contestar caduca a estas horas de crearse (igual que la regla del aporte, 7 días).</summary>
        public const int VisitaHorasCaducidad = 168;
        // Mandan los clientes (historia 4.10; FR31, FR32)
        /// <summary>Días hacia atrás (unos 6 meses) en los que un aporte cuenta para el precio de los clientes.</summary>
        public const int VentanaAportesDias = 183;
        /// <summary>Aportes en la ventana a partir de los cuales el precio de los clientes sustituye a la web o al declarado.</summary>
        public const int MinAportesClientes = 3;
        // Leer los aportes en tiempo real (historia 4.10, parte 2)
        /// <summary>Lugares cuyos aportes se escuchan a la vez: la ficha abierta y los visibles más cercanos al centro.</summary>
        public const int AportesEscuchasMaximo = 30;
        /// <summary>Cada cuánto (s) se recalcula como mucho la lista de lugares escuchados.</summary>
        public const double AportesSegundosLista = 1;
        /// <summary>Tras fallar una escucha, segundos hasta volver a intentarla si el lugar sigue en la lista.</summary>
        public const double AportesSegundosReintento = 10;
        // Pastillas con precios ya aportados en «otro precio» (historia 4.10, parte 3; FR25)
        /// <summary>Importes ya aportados que se ofrecen como mucho encima de la regla.</summary>
        public const int PastillasMaximo = 3;
        // Monedas, XP y nivel (historia 4.11; FR48, FR49)
        /// <summary>Confirmar el precio mostrado: monedas y XP.</summary>
        public const int RecompensaConfirmarMonedas = 10;
        public const int RecompensaConfirmarXp = 15;
        /// <summary>Monedas extra por confirmar un precio «podría haber cambiado».</summary>
        public const int RecompensaExtraPodriaMonedas = 5;
        /// <summary>Monedas extra por confirmar un precio «antiguo».</summary>
        public const int RecompensaExtraAntiguoMonedas = 10;
        /// <summary>Decir un precio distinto del mostrado.</summary>
        public const int RecompensaDistintoMonedas = 15;
        public const int RecompensaDistintoXp = 20;
        /// <summary>Primer precio de un concepto en ese lugar.</summary>
        public const int RecompensaPioneroMonedas = 25;
        public const int RecompensaPioneroXp = 30;
        /// <summary>Valorar el lugar (en su propio lote).</summary>
        public const int RecompensaValorarMonedas = 5;
        public const int RecompensaValorarXp = 10;
        /// <summary>Lo más que dejan subir las reglas de Firestore en un lote (igual que en firestore.rules).</summary>
        public const int RecompensaTopeMonedas = 35;
        public const int RecompensaTopeXp = 40;
        /// <summary>XP de cada nivel: nivel = 1 + xp / 150.</summary>
        public const int XpPorNivel = 150;

        // Tienda de cosméticos (historia 5.1; precios de partida, iguales que en firestore.rules)
        /// <summary>Posición dorada, en monedas.</summary>
        public const int PrecioPosicionDorada = 150;
        /// <summary>Posición neón, en monedas.</summary>
        public const int PrecioPosicionNeon = 200;
        public const int PrecioPosicionCoche = 200;
        /// <summary>Línea de la ruta discontinua, en monedas.</summary>
        public const int PrecioRutaDiscontinua = 100;
        /// <summary>Línea de la ruta dorada, en monedas.</summary>
        public const int PrecioRutaDorada = 250;

        // Reputación del cliente (historia 5.4; FR52): sale del contador «aportes» de «usuarios/<uid>»
        /// <summary>Aportes de precio a partir de los cuales un cliente es Fiable (iguales que en firestore.rules de la 7.x).</summary>
        public const int ReputacionFiableAportes = 5;
        /// <summary>Aportes de precio a partir de los cuales un cliente es Experta.</summary>
        public const int ReputacionExpertaAportes = 20;
        /// <summary>Peso de los avisos de un cliente Nueva, Fiable y Experta (los usa la épica 7).</summary>
        public const double ReputacionPesoNueva = 1.0;
        public const double ReputacionPesoFiable = 1.5;
        public const double ReputacionPesoExperta = 2.0;

        // Precios en revisión (historia 7.2; FR35)
        /// <summary>Suma de pesos de avisos (posteriores al último aporte) a partir de la cual un precio queda en revisión.</summary>
        public const double RevisionPuntos = 3.0;
        /// <summary>Meses hacia atrás en los que un aviso cuenta para la revisión (sin aportes, es la única ventana).</summary>
        public const int RevisionMeses = 6;

        /// <summary>Percentil del precio «desde» con aportes fijos.</summary>
        public const int PercentilDesde = 15;
        /// <summary>Percentiles de un rango (bajo y alto).</summary>
        public const int PercentilRangoBajo = 25;
        public const int PercentilRangoAlto = 75;
        // Frescura (FR-33). Los límites exactos cuentan como "podría haber cambiado".
        /// <summary>Hostelería: al día por debajo de estos días.</summary>
        public const int FrescuraHosteleriaDiasAlDia = 30;
        /// <summary>Hostelería: antiguo por encima de estos días.</summary>
        public const int FrescuraHosteleriaDiasAntiguo = 60;
        /// <summary>Servicio local y ocio: al día por debajo de estos meses.</summary>
        public const int FrescuraOtrosMesesAlDia = 3;
        /// <summary>Servicio local y ocio: antiguo por encima de estos meses.</summary>
        public const int FrescuraOtrosMesesAntiguo = 6;

        // Rutas y tiempos de la ficha (historia 2.6)
        /// <summary>Segundos que se espera a un servicio de rutas antes de pasar al de reserva (o dejar el modo sin tiempo).</summary>
        public const int RutaTiempoMaximoSegundos = 8;
        /// <summary>Metros que puede moverse el usuario sin que la caché de rutas deje de valer.</summary>
        public const double RutaCacheMetros = 20.0;
        /// <summary>Minutos que vale una ruta guardada en la caché (solo en memoria).</summary>
        public const int RutaCacheMinutos = 2;

        // Varias rutas para elegir (parte 5a de «Cómo llegar»; decisiones del 23/11/2026)
        /// <summary>Rutas distintas que se ofrecen como mucho.</summary>
        public const int RutaAlternativasMaximo = 3;
        /// <summary>Dos rutas son la misma si sus metros y sus segundos se diferencian en esta parte o menos.</summary>
        public const double RutaAlternativasMargen = 0.02;
        /// <summary>
        /// Segundos, desde que se piden las alternativas a Valhalla, que se espera a su segunda petición (la más corta).
        /// Menos que RutaTiempoMaximoSegundos, para dar las de la primera antes de que el servicio corte.
        /// </summary>
        public const int RutaAlternativasPlazoSegundos = 7;

        // Elegir entre las rutas en el mapa («Cómo llegar», parte 5b; decisiones del 22 y 23/11/2026)
        /// <summary>Distancia (dp) a la línea de una ruta hasta la que un toque en el mapa la elige.</summary>
        public const float RutaToqueDp = 24f;
        /// <summary>Si la elegida está a estos dp o menos de la más cercana (un tramo común), el toque no la cambia.</summary>
        public const float RutaToqueEmpateDp = 2f;
        /// <summary>Ancho de la línea de una ruta no elegida, como parte del de la elegida.</summary>
        public const float RutaAlternativaAncho = 0.6f;
        /// <summary>Metros hasta los que dos rutas van por el mismo sitio (para la parte propia de cada una).</summary>
        public const double RutaParteComunMetros = 20.0;

        // Línea y encuadre de la ruta (historia 2.6, parte 2a; decisiones del 20/11/2026)
        /// <summary>Ancho de la línea de la ruta en el suelo, con su borde (una calle de Sanlúcar), en metros.</summary>
        public const float RutaAnchoMetros = 9f;
        /// <summary>Ancho mínimo de la línea en pantalla (dp): al alejar, no se queda más fina.</summary>
        public const float RutaAnchoMinimoDp = 6f;
        /// <summary>Cambio relativo del ancho a partir del cual se rehace la línea al hacer zoom (10 %).</summary>
        public const float RutaAnchoCambioRehacer = 0.10f;
        /// <summary>Margen (dp) entre la ruta encuadrada y las tarjetas de arriba y de abajo.</summary>
        public const float RutaEncuadreMargenDp = 16f;
        /// <summary>Margen (dp) entre la ruta encuadrada y los lados de la pantalla.</summary>
        public const float RutaEncuadreLadoDp = 32f;

        // Ruta aproximada sin conexión (historia 2.6, parte 2b; decisiones del 20 y 21/11/2026)
        /// <summary>Velocidad (km/h) con la que se calcula el tiempo de la ruta aproximada en coche.</summary>
        public const double RutaAproximadaCocheKmh = 30.0;
        /// <summary>Velocidad (km/h) con la que se calcula el tiempo de la ruta aproximada a pie.</summary>
        public const double RutaAproximadaPieKmh = 5.0;
        /// <summary>Metros a los que un extremo suelto de una calle se une a otra (cruces sin vértice común).</summary>
        public const double RutaAproximadaUnionMetros = 5.0;
        /// <summary>Metros máximos del origen o del destino a la calle guardada más cercana.</summary>
        public const double RutaAproximadaCalleMetros = 300.0;
        /// <summary>Teselas por lado, como mucho, que se leen para la ruta aproximada (5 × 5).</summary>
        public const int RutaAproximadaTeselasLado = 5;

        // Seguir la ruta (historia 2.7, parte 1)
        /// <summary>Metros a la ruta por encima de los cuales el usuario se ha desviado.</summary>
        public const double NavegacionDesvioMetros = 40.0;
        /// <summary>Segundos seguidos desviado a partir de los cuales se recalcula la ruta.</summary>
        public const double NavegacionDesvioSegundos = 5.0;
        /// <summary>
        /// Metros a la ruta hasta los que, en coche, la flecha se pega a la línea; más allá se dibuja en la posición real
        /// (aunque aún no cuente como desvío): así no se queda clavada en la ruta al coger una calle paralela.
        /// </summary>
        public const double NavegacionPegarMetros = 15.0;
        /// <summary>Metros recorridos en línea recta entre dos comprobaciones de si se avanza por la ruta.</summary>
        public const double NavegacionVentanaAvanceMetros = 30.0;
        /// <summary>
        /// Fracción mínima de esos metros que tiene que avanzar el punto proyectado por la línea; por debajo, se va por
        /// otra calle (paralela, o en sentido contrario) aunque se esté a menos de NavegacionDesvioMetros.
        /// </summary>
        public const double NavegacionAvanceMinimo = 0.4;
        /// <summary>Segundos que se espera para volver a intentar un recálculo que ha fallado.</summary>
        public const double NavegacionReintentoSegundos = 10.0;
        /// <summary>
        /// Metros hacia atrás del último avance en los que aún se busca el tramo más cercano (el avance nunca baja: el
        /// ruido del GPS por detrás se queda en el último punto).
        /// </summary>
        public const double NavegacionMargenAtrasMetros = 30.0;
        /// <summary>
        /// Metros por delante del último avance a partir de los cuales un tramo cuenta como salto (p. ej. la vuelta por la
        /// misma calle): solo gana si está claramente más cerca (NavegacionEmpateMetros).
        /// </summary>
        public const double NavegacionSaltoMetros = 100.0;
        /// <summary>Metros que un tramo lejano por delante tiene que estar más cerca que el cercano para saltar a él.</summary>
        public const double NavegacionEmpateMetros = 15.0;

        // Llegar (historia 2.9; decisiones del 23/11/2026)
        /// <summary>Metros en línea recta al destino, o al final de la línea de la ruta, hasta los que se ha llegado.</summary>
        public const double LlegadaMetros = 30.0;
        /// <summary>Segundos desde la llegada en que la ruta se cierra sola.</summary>
        public const double LlegadaCierreSegundos = 60.0;

        // La cámara sigue al usuario (historia 2.7, parte 2b; decisiones del 21 y 22/11/2026)
        /// <summary>Metros mínimos entre dos posiciones para sacar de ellas el rumbo de la marcha.</summary>
        public const double RumboDistanciaMinimaMetros = 3.0;
        /// <summary>Velocidad (m/s) hasta la que se considera parado: se queda el último rumbo de la marcha.</summary>
        public const double RumboVelocidadMinima = 1.0;
        /// <summary>
        /// Segundos que tarda la cámara en llegar al usuario tras «Iniciar» (a los 0,9 s, al 98,9 % de la transición):
        /// entonces empieza la navegación (parte 5b de «Cómo llegar»; menos de 1 s).
        /// </summary>
        public const double CamaraAcercarSegundos = 0.9;
        /// <summary>Inclinación de la cámara al seguir (grados desde la horizontal; 85 es la vista cenital).</summary>
        public const float CamaraSeguirInclinacion = 45f;
        /// <summary>Distancia (m) de la cámara a la posición al seguir en coche.</summary>
        public const float CamaraSeguirDistanciaCoche = 350f;
        /// <summary>Distancia (m) de la cámara a la posición al seguir a pie.</summary>
        public const float CamaraSeguirDistanciaPie = 180f;
        /// <summary>
        /// Altura de la posición en la zona libre entre las tarjetas al seguir (0 = borde de arriba, 1 = el de abajo):
        /// en el tercio de abajo, con la ruta delante.
        /// </summary>
        public const float CamaraSeguirAlturaZona = 0.75f;
        /// <summary>Segundos aproximados de la transición suave de la cámara (al 95 %).</summary>
        public const float CamaraTransicionSegundos = 0.6f;
        /// <summary>Grados que tiene que moverse la brújula, a pie y sin posición nueva, para volver a girar la cámara.</summary>
        public const float CamaraBrujulaMinimaGrados = 2f;

        // Brújula más calmada (FiltroBrujula; decisión del 24/11/2026)
        /// <summary>Grados que tiene que girar el móvil para que el rumbo mostrado (el cono) se mueva.</summary>
        public const double BrujulaGiroMinimoGrados = 10.0;
        /// <summary>Grados que faltan para dar por terminado un giro: el rumbo mostrado vuelve a quedarse quieto.</summary>
        public const double BrujulaLlegadaGrados = 0.5;
        /// <summary>Constante de tiempo (s) del suavizado que quita el temblor del sensor.</summary>
        public const double BrujulaTemblorSegundos = 0.15;
        /// <summary>Constante de tiempo (s) del giro del rumbo mostrado.</summary>
        public const double BrujulaGiroSegundos = 0.17;

        // Flecha y sin señal (historia 2.7, parte 2c; decisiones del 22/11/2026)
        /// <summary>
        /// Segundos sin ninguna lectura nueva del GPS (también cuenta una con la misma coordenada) a partir de los cuales,
        /// navegando, se ha perdido la señal: posición atenuada, "Buscando señal GPS" y sin recálculo.
        /// </summary>
        public const double NavegacionSinSenalSegundos = 10.0;

        /// <summary>Al abrir la app, segundos desde la primera posición en que el mapa se sigue centrando en las siguientes
        /// (la primera del móvil puede ser antigua o poco precisa).</summary>
        public const double CentradoAlAbrirSegundos = 10.0;

        // Indicaciones por voz (historia 2.8; decisiones del 22/11/2026)
        /// <summary>Metros a los que se dice la maniobra en el momento («Gire a la derecha.») en coche.</summary>
        public const double VozMomentoCocheMetros = 40.0;
        /// <summary>Lo mismo a pie.</summary>
        public const double VozMomentoPieMetros = 15.0;
        /// <summary>Metros del aviso intermedio (solo con «todas las indicaciones») en coche.</summary>
        public const double VozIntermedioCocheMetros = 300.0;
        /// <summary>Lo mismo a pie.</summary>
        public const double VozIntermedioPieMetros = 50.0;
        /// <summary>
        /// El aviso intermedio solo se dice si el de la maniobra siguiente se dijo a más de estas veces su distancia (si no,
        /// se acaba de oír y sería repetirlo).
        /// </summary>
        public const double VozIntermedioFactor = 1.5;
        /// <summary>Las distancias dichas se redondean a estos metros en coche.</summary>
        public const double VozRedondeoCocheMetros = 50.0;
        /// <summary>Lo mismo a pie.</summary>
        public const double VozRedondeoPieMetros = 10.0;
        /// <summary>
        /// Segundos sin hablar al volver de una pausa real de Unity (historia 2.8, parte 2): las posiciones guardadas se
        /// procesan de golpe y solo se da por dicho lo que ya no toca.
        /// </summary>
        public const double VozSilencioAlVolverSegundos = 1.0;

        // Pantalla de inicio (spec pantalla-de-inicio; decisiones del 23/11/2026)
        /// <summary>Segundos que tarda en caer el pin: la pantalla de inicio no se va antes.</summary>
        public const double InicioPinSegundos = 1.0;
        /// <summary>Segundos, desde que Unity está listo, que se espera como mucho a la posición y al mapa.</summary>
        public const double InicioMaximoSegundos = 4.0;
        /// <summary>Al irse, el mapa se acerca desde esta distancia de cámara (veces la suya).</summary>
        public const float InicioAcercarDesde = 1.22f;
        /// <summary>Segundos que tarda el mapa en acercarse, lo mismo que la pantalla en irse.</summary>
        public const float InicioAcercarSegundos = 0.8f;

        /// <summary>«Avísame si cambia» (historia 7.3): lugares que puede vigilar un usuario a la vez.</summary>
        public const int VigilanciaMaximo = 20;
        /// <summary>«Avísame si cambia»: minutos mínimos entre dos comprobaciones de los lugares vigilados.</summary>
        public const int VigilanciaMinutosEntreComprobaciones = 15;

        // Declarar mis precios (historia 8.3)
        /// <summary>Letras mínimas y máximas del nombre de un concepto declarado.</summary>
        public const int DeclaracionNombreMinimo = 3, DeclaracionNombreMaximo = 60;
        public const int DeclaracionAreaMaxima = 60;
        /// <summary>Máximo de letras de la unidad («sesión») y del tipo de cliente («Jubilados») de una variante.</summary>
        public const int DeclaracionUnidadMaxima = 30, DeclaracionClienteMaximo = 30;
        /// <summary>Variantes que puede tener un concepto declarado.</summary>
        public const int DeclaracionVariantesMaximo = 3;
        /// <summary>Minutos de cada paso de las horas de una variante (botones − y ＋).</summary>
        public const int DeclaracionHoraPasoMinutos = 30;
        /// <summary>Segundos que se espera la confirmación del servidor al guardar antes de dar el precio por enviado.</summary>
        public const int DeclaracionEsperaSegundos = 8;

        // Plan de tarde (historia 9.1)
        /// <summary>Paradas que admite el plan.</summary>
        public const int PlanParadasMaximo = 8;
        /// <summary>Personas del plan, mínimo y máximo.</summary>
        public const int PlanPersonasMinimo = 1, PlanPersonasMaximo = 20;
        /// <summary>Letras máximas del nombre de un punto del plan.</summary>
        public const int PlanNombreMaximo = 40;
        /// <summary>Un punto a menos de estos metros de otro del plan se trata como el mismo.</summary>
        public const double PlanPuntoRepetidoMetros = 5.0;

        // Gasto estimado del plan (historia 9.2)
        /// <summary>Unidades que se cobran una vez para todo el grupo (no se multiplican por las personas); se comparan sin mayúsculas ni tildes.</summary>
        public static readonly string[] PlanUnidadesPorGrupo = { "pista", "hora de pista", "aparcamiento", "reserva" };
    }
}
