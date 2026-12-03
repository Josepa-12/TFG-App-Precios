using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    /// <summary>
    /// Solo para comprobar la interfaz sin móvil: al lanzar el ejecutable con
    /// "-captura &lt;carpeta&gt;", espera a que cargue el mapa, guarda una captura en cada tema y sale.
    /// En ese modo el panel mide 412 dp de ancho, como un móvil, para comparar con el prototipo.
    /// Sin ese argumento no hace nada.
    /// </summary>
    public partial class CapturaPruebas : MonoBehaviour
    {
        string carpeta;
        ServicioTema tema;
        ServicioFiltro filtro;
        IPreferencias preferencias;
        MapaVectorial mapa;
        PantallaMapa pantalla;

        /// <summary>Carpeta de "-captura &lt;carpeta&gt;", o null si no se pide (o en la APK de verdad).</summary>
        static string CarpetaPedida()
        {
#if !(UNITY_STANDALONE || UNITY_EDITOR || DEVELOPMENT_BUILD)
            return null; // nunca en la APK de verdad
#else
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-captura");
            return i < 0 || i + 1 >= args.Length ? null : args[i + 1];
#endif
        }

        /// <summary>
        /// Grupos de "-solo Grupo1,Grupo2" (nombres de las rutinas de captura, p. ej. TipoDeCuenta): solo esos, tras las dos
        /// capturas del mapa y sin el recorrido lejano. Null sin el argumento: todas.
        /// </summary>
        static string[] GruposPedidos()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-solo");
            if (i < 0 || i + 1 >= args.Length) return null;
            return args[i + 1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
        }

        /// <summary>True si se ha lanzado con "-captura &lt;carpeta&gt;" (el Arranque usa entonces la ubicación falsa).</summary>
        public static bool SePide() => CarpetaPedida() != null;

        /// <summary>Posición en la Plaza del Cabildo con el móvil mirando al noreste (45°): la captura no pide permisos ni usa el GPS.</summary>
        public static IUbicacion UbicacionFalsa() => ubicacionCaptura = new UbicacionCaptura();

        static UbicacionCaptura ubicacionCaptura;

        static CuentasFalsas cuentasCaptura;
        static PreferenciasCaptura preferenciasCuenta;

        /// <summary>
        /// Cuentas falsas con sus preferencias en memoria (historia 3.3). La pantalla completa ya se ha ofrecido: solo sale en
        /// la captura "cuenta-bienvenida", que lo olvida. El tipo de cuenta (historia 3.4), en un almacén en memoria.
        /// </summary>
        public static ServicioCuentas CuentasFalsas()
        {
            cuentasCaptura = new CuentasFalsas();
            preferenciasCuenta = new PreferenciasCaptura();
            preferenciasCuenta.Guardar(ServicioCuentas.ClaveOfrecida, "1");
            almacenCaptura = new AlmacenEnMemoria();
            return new ServicioCuentas(cuentasCaptura, null, preferenciasCuenta, System.Threading.Tasks.Task.Delay,
                almacenCaptura, m => Debug.LogWarning(m));
        }

        static AlmacenEnMemoria almacenCaptura;

        /// <summary>
        /// El documento de la cuenta falsa con tipo (las capturas de la cuenta, como antes de la historia 3.4) o sin él (las del
        /// tipo de cuenta: al entrar sale la pantalla para elegirlo).
        /// </summary>
        /// <param name="xp">XP de la cuenta (historia 4.11, parte 3: 543 = nivel 4 con el anillo al 62 % en Cuenta y Perfil).</param>
        static void PonerTipoCaptura(bool conTipo, long xp = 0) =>
            almacenCaptura?.Poner(ServicioCuentas.RutaUsuario(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana.Uid),
                conTipo ? new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = xp } : null);

        const long XpCaptura = 543;

        /// <summary>
        /// Ubicación para la captura: Activa desde el principio, en la Plaza del Cabildo salvo cuando la captura
        /// "navegacion" la mueve (Mover); Iniciar, Detener y AbrirAjustes no hacen nada. Da una lectura por fotograma
        /// (como un GPS con señal, aunque la posición no cambie) salvo con SinSenal, que la deja quieta (captura "sin-senal").
        /// </summary>
        class UbicacionCaptura : IUbicacion
        {
            Coordenada actual = PantallaMapa.VistaInicial;
            public EstadoUbicacion Estado => EstadoUbicacion.Activa;
            public Coordenada? Posicion => actual;
            public float? Rumbo => 45f;
            public event Action Cambiado;
            public void Mover(Coordenada c) { actual = c; Cambiado?.Invoke(); }
            int congeladas;
            bool sinSenal;
            public bool SinSenal
            {
                get => sinSenal;
                set { if (value && !sinSenal) congeladas = Time.frameCount; sinSenal = value; }
            }
            public int Lecturas => sinSenal ? congeladas : Time.frameCount;
            public void PedirPermiso() { }
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() { }
            public bool RutaActiva => false;
            public bool RutaSoloPrimerPlano => false;
            public Resultado<bool> IniciarRuta(string textoNotificacion) => Resultado<bool>.Exito(false);
            public void ActualizarNotificacion(string textoNotificacion) { }
            public void TerminarRuta() { }
        }

        /// <summary>
        /// Rutas fijas para la captura (historia 2.6): 4 min en coche y 12 a pie, como la maqueta, sin red. De la Plaza
        /// del Cabildo a Clínica Areas, por las calles de Sanlúcar con las maniobras en castellano (la forma y los
        /// textos de una respuesta real de Valhalla del 20/11/2026, guardados aquí); a cualquier otro sitio, una recta.
        /// </summary>
        public static IRutas RutasFalsas() => new RutasCaptura();

        /// <summary>Clínica Areas (datos base): destino de las rutas por calles de la captura.</summary>
        static readonly Coordenada ClinicaAreas = new Coordenada(36.780143, -6.35088);

        static Coordenada C(double lat, double lon) => new Coordenada(lat, lon);

        // Coche, calles reales sacadas de Valhalla, datos fijos: Calle Zarate, Regina, Santa Ana, Ancha, Las Cruces, Diego Benítez y Mar
        static readonly Coordenada[] CalleCoche =
        {
            C(36.777913, -6.352773), C(36.778103, -6.352915), C(36.778279, -6.352559), C(36.778455, -6.352203),
            C(36.778784, -6.351581), C(36.779015, -6.351277), C(36.779645, -6.351707), C(36.779638, -6.351752),
            C(36.779445, -6.352160), C(36.779715, -6.352402), C(36.779977, -6.351978), C(36.780226, -6.351608),
            C(36.780568, -6.351110), C(36.780269, -6.350727),
        };

        static readonly (TipoManiobra tipo, string texto, int punto, double metros)[] ManiobrasCoche =
        {
            (TipoManiobra.Salida, "Conduzca hacia el noroeste por Calle Zarate.", 0, 24),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Regina.", 1, 178),
            (TipoManiobra.Izquierda, "Gire a la izquierda hacia Calle Santa Ana.", 5, 80),
            (TipoManiobra.Izquierda, "Gire a la izquierda hacia Calle Ancha.", 6, 46),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Las Cruces.", 8, 37),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Diego Benítez.", 9, 149),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Mar.", 12, 47),
            (TipoManiobra.Llegada, "Su destino está a la derecha.", 13, 0),
        };

        // Valhalla, a pie: Calle Zarate, Regina, Carril de San Diego y Santo Domingo
        static readonly Coordenada[] CallePie =
        {
            C(36.777913, -6.352773), C(36.778103, -6.352915), C(36.778279, -6.352559), C(36.778455, -6.352203),
            C(36.778784, -6.351581), C(36.779015, -6.351277), C(36.779246, -6.350842), C(36.779847, -6.351248),
            C(36.780029, -6.350940), C(36.780106, -6.350837),
        };

        static readonly (TipoManiobra tipo, string texto, int punto, double metros)[] ManiobrasPie =
        {
            (TipoManiobra.Salida, "Camine hacia el noroeste por Calle Zarate.", 0, 24),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Regina.", 1, 224),
            (TipoManiobra.Izquierda, "Gire a la izquierda hacia Calle Carril de San Diego.", 6, 76),
            (TipoManiobra.Derecha, "Gire a la derecha hacia Calle Santo Domingo.", 7, 46),
            (TipoManiobra.Llegada, "Su destino está a la izquierda.", 9, 0),
        };

        // Otras dos en coche («Cómo llegar», parte 5b; datos fijos de Valhalla del 23/11/2026): por el norte y por el sur
        static readonly Coordenada[] CalleCocheNorte =
        {
            C(36.777913, -6.352773), C(36.778103, -6.352915), C(36.778279, -6.352559), C(36.778455, -6.352203),
            C(36.778784, -6.351581), C(36.779015, -6.351277), C(36.779246, -6.350842), C(36.779727, -6.350056),
            C(36.780373, -6.349052), C(36.781217, -6.348376), C(36.781608, -6.348038), C(36.781758, -6.348080),
            C(36.781982, -6.348321), C(36.782395, -6.348691), C(36.782781, -6.349031), C(36.783259, -6.349504),
            C(36.783570, -6.349850), C(36.783090, -6.350380), C(36.782706, -6.350823), C(36.781805, -6.351850),
            C(36.781511, -6.352207), C(36.781220, -6.351887), C(36.780925, -6.351553), C(36.780568, -6.351110),
            C(36.780269, -6.350727),
        };

        static readonly Coordenada[] CalleCocheSur =
        {
            C(36.777913, -6.352773), C(36.778103, -6.352915), C(36.778279, -6.352559), C(36.778455, -6.352203),
            C(36.778784, -6.351581), C(36.779015, -6.351277), C(36.779246, -6.350842), C(36.778789, -6.350617),
            C(36.778234, -6.350358), C(36.777672, -6.350136), C(36.777619, -6.350395), C(36.777191, -6.351159),
            C(36.776506, -6.350910), C(36.776531, -6.350607), C(36.776549, -6.349805), C(36.777188, -6.349971),
            C(36.777246, -6.349671), C(36.777366, -6.349371), C(36.777495, -6.349124), C(36.778009, -6.348473),
            C(36.778700, -6.347470), C(36.778871, -6.347670), C(36.779077, -6.347763), C(36.779629, -6.347875),
            C(36.779871, -6.347758), C(36.780598, -6.347085), C(36.780801, -6.347005), C(36.781043, -6.347153),
            C(36.781342, -6.347538), C(36.781758, -6.348080), C(36.782395, -6.348691), C(36.783259, -6.349504),
            C(36.783570, -6.349850), C(36.782706, -6.350823), C(36.781511, -6.352207), C(36.780925, -6.351553),
            C(36.780269, -6.350727),
        };

        /// <summary>Solo en la captura "ruta-aproximada": las rutas falsas fallan como sin conexión.</summary>
        static bool sinConexion;

        class RutasCaptura : IRutas
        {
            public System.Threading.Tasks.Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo,
                System.Threading.CancellationToken ct)
            {
                if (sinConexion)
                    return System.Threading.Tasks.Task.FromResult(Resultado<Ruta>.Fallo("Sin conexión (captura)."));
                double segundos = modo == ModoViaje.APie ? 690 : 230;
                Ruta ruta;
                if (destino.DistanciaMetros(ClinicaAreas) < 5 && origen.DistanciaMetros(CalleCoche[0]) < 60)
                {
                    var puntos = modo == ModoViaje.APie ? CallePie : CalleCoche;
                    var lista = modo == ModoViaje.APie ? ManiobrasPie : ManiobrasCoche;
                    var maniobras = lista.Select(m => new Maniobra(m.tipo, m.texto, puntos[m.punto], m.metros)).ToArray();
                    ruta = new Ruta(puntos, lista.Sum(m => m.metros), segundos, maniobras);
                }
                else ruta = new Ruta(new[] { origen, destino }, origen.DistanciaMetros(destino), segundos, Array.Empty<Maniobra>());
                return System.Threading.Tasks.Task.FromResult(Resultado<Ruta>.Exito(ruta));
            }

            /// <summary>En coche a Clínica Areas, tres («Cómo llegar»): 4, 7 y 10 min; las demás, la de Calcular sola.</summary>
            public async System.Threading.Tasks.Task<Resultado<IReadOnlyList<Ruta>>> Alternativas(Coordenada origen, Coordenada destino,
                ModoViaje modo, System.Threading.CancellationToken ct)
            {
                var r = await Calcular(origen, destino, modo, ct);
                if (!r.Ok) return Resultado<IReadOnlyList<Ruta>>.Fallo(r.Error);
                var rutas = new List<Ruta> { r.Valor };
                if (modo == ModoViaje.Coche && r.Valor.Maniobras.Count > 0)
                    foreach (var (puntos, segundos) in new[] { (CalleCocheNorte, 400.0), (CalleCocheSur, 560.0) })
                    {
                        double metros = 0;
                        for (int i = 1; i < puntos.Length; i++) metros += puntos[i - 1].DistanciaMetros(puntos[i]);
                        rutas.Add(new Ruta(puntos, metros, segundos, r.Valor.Maniobras));
                    }
                return Resultado<IReadOnlyList<Ruta>>.Exito(rutas);
            }
        }

        /// <summary>Ancho del panel en la captura: el de referencia de EXPERIENCE.md (un móvil de 412 dp).</summary>
        public const float AnchoMovilDp = 412f;

        public static void SiSePide(GameObject anfitrion, ServicioTema tema, ServicioFiltro filtro, IPreferencias preferencias, MapaVectorial mapa, PantallaMapa pantalla)
        {
            var carpetaPedida = CarpetaPedida();
            if (carpetaPedida == null) return;
            AnchoDeMovil(pantalla);
            var c = anfitrion.AddComponent<CapturaPruebas>();
            c.carpeta = carpetaPedida;
            c.tema = tema;
            c.filtro = filtro;
            c.preferencias = preferencias;
            c.mapa = mapa;
            c.pantalla = pantalla;
        }

        /// <summary>
        /// Solo en la captura: el panel pasa a medir 412 dp de ancho, sea cual sea la ventana o el dpi del PC (escala
        /// con el ancho de la pantalla). Cambia el PanelSettings del documento y lo restaura al acabar (OnDestroy), así
        /// que el asset no queda tocado; este modo no existe en la APK. PantallaMapa.EscalaDp (ancho del panel / ancho de la pantalla) se adapta sola.
        /// </summary>
        static void AnchoDeMovil(PantallaMapa pantalla)
        {
            var documento = pantalla != null ? pantalla.GetComponent<UIDocument>() : null;
            var ajustes = documento != null ? documento.panelSettings : null;
            if (ajustes == null) { Debug.LogError("PriceMap: sin PanelSettings, la captura no puede simular el ancho de un móvil."); return; }
            // Asignar una copia al documento con la app ya compuesta cuelga el reproductor (probado): se cambia el
            // compartido y se deja como estaba al acabar (OnDestroy), para que en el editor el asset no quede tocado
            ajustesCambiados = ajustes;
            escalaAntes = (ajustes.scaleMode, ajustes.screenMatchMode, ajustes.match, ajustes.referenceResolution);
            AnchoDeMovil(ajustes, Screen.width, Screen.height);
        }

        static PanelSettings ajustesCambiados;
        static (PanelScaleMode modo, PanelScreenMatchMode ajuste, float match, Vector2Int referencia) escalaAntes;

        /// <summary>Devuelve el PanelSettings compartido a su escala de antes de la captura.</summary>
        void OnDestroy()
        {
            if (ajustesCambiados == null) return;
            ajustesCambiados.scaleMode = escalaAntes.modo;
            ajustesCambiados.screenMatchMode = escalaAntes.ajuste;
            ajustesCambiados.match = escalaAntes.match;
            ajustesCambiados.referenceResolution = escalaAntes.referencia;
            ajustesCambiados = null;
        }

        /// <summary>Escala el panel con el ancho de la pantalla para que mida 412 dp, sea cual sea su dpi.</summary>
        internal static void AnchoDeMovil(PanelSettings ajustes, int anchoPx, int altoPx)
        {
            ajustes.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ajustes.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ajustes.match = 0f; // solo cuenta el ancho
            int alto = anchoPx > 0 ? Mathf.RoundToInt(AnchoMovilDp * altoPx / anchoPx) : 915;
            ajustes.referenceResolution = new Vector2Int((int)AnchoMovilDp, alto);
        }

        IEnumerator Start()
        {
            Application.runInBackground = true; // las capturas siguen aunque la ventana no tenga el foco
            Directory.CreateDirectory(carpeta);
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            yield return new WaitForSeconds(8f); // teselas descargadas y construidas
            float anchoPanel = Screen.width * (pantalla != null ? pantalla.EscalaDp : 0f);
            Debug.Log($"PriceMap: panel de la captura de {anchoPanel:F1} dp de ancho (pantalla {Screen.width}x{Screen.height} px, escala {pantalla?.EscalaDp ?? 0f:F4} dp/px)");
            if (Mathf.Abs(anchoPanel - AnchoMovilDp) > 0.5f) Debug.LogError($"PriceMap: el panel de la captura mide {anchoPanel:F1} dp y no {AnchoMovilDp} dp.");
            Diagnostico();
            Ubicacion();
            var pildora = pantalla != null ? pantalla.Pildora : null;
            Debug.Log($"PriceMap: filtro al arrancar {filtro.Actual}; píldora \"{pildora?.Texto.text ?? "-"}\"; " +
                      $"marcadores visibles {Visibles()}");
            if (filtro.Actual == FiltroPrecios.Ninguno && Visibles() > 0)
                Debug.LogError("PriceMap: con el filtro Ninguno no debería verse ningún marcador.");
            ComprobarSombras();
            yield return Capturar(tema.Actual.ToString().ToLowerInvariant());
            tema.Alternar();
            yield return new WaitForSeconds(1.5f);
            ComprobarSombras();
            yield return Capturar(tema.Actual.ToString().ToLowerInvariant());
            tema.Alternar();
            // Deja la preferencia como estaba: si no había ninguna, la app debe seguir al sistema
            if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
            else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            yield return new WaitForSeconds(1f); // CaptureScreenshot escribe el fichero al acabar el fotograma

            var grupos = new (string nombre, Func<IEnumerator> capturar)[]
            {
                (nameof(Marcadores), Marcadores), (nameof(FiltroAbierto), FiltroAbierto), (nameof(Puntos), Puntos),
                (nameof(Posicion), Posicion), (nameof(Ficha), Ficha), (nameof(Variantes), Variantes),
                (nameof(Buscador), Buscador), (nameof(BuscadorMitad), BuscadorMitad), (nameof(Busqueda), Busqueda),
                (nameof(Cerca), Cerca), (nameof(Punto), Punto), (nameof(ComoLlegar), ComoLlegar), (nameof(Ruta), Ruta),
                (nameof(RutaAproximada), RutaAproximada), (nameof(Navegacion), Navegacion), (nameof(RutaDesplegada), RutaDesplegada),
                (nameof(NavegacionSigue), NavegacionSigue), (nameof(NavegacionFlecha), NavegacionFlecha),
                (nameof(NavegacionVoz), NavegacionVoz), (nameof(Llegada), Llegada), (nameof(Bienvenida), Bienvenida),
                (nameof(Cuenta), Cuenta), (nameof(CuentaCorreo), CuentaCorreo), (nameof(TipoDeCuenta), TipoDeCuenta),
                (nameof(Perfil), Perfil), (nameof(Ajustes), Ajustes), (nameof(Tienda), Tienda), (nameof(Reputacion), Reputacion), (nameof(Cosmeticos), Cosmeticos), (nameof(Favoritos), Favoritos), (nameof(Preguntas), Preguntas),
                (nameof(Clientes), Clientes), (nameof(Actividad), Actividad), (nameof(Avisar), Avisar),
                (nameof(Revision), Revision), (nameof(Negocio), Negocio), (nameof(AltaLocal), AltaLocal),
                (nameof(Vigilancia), Vigilancia), (nameof(EditorPrecios), EditorPrecios), (nameof(Oferta), Oferta), (nameof(PanelNegocio), PanelNegocio), (nameof(Plan), Plan), (nameof(PlanGasto), PlanGasto), (nameof(Recorrido), Recorrido),
            };
            var solo = GruposPedidos();
            if (solo != null)
                foreach (var pedido in solo)
                    if (Array.FindIndex(grupos, g => g.nombre == pedido) < 0)
                        Debug.LogError($"PriceMap: no hay ningún grupo de capturas «{pedido}» (-solo).");
            foreach (var (nombre, capturar) in grupos)
                if (solo == null || solo.Contains(nombre)) yield return capturar();
            if (solo != null)
            {
                // Solo esos grupos: sin el recorrido lejano
                yield return new WaitForSeconds(1f);
                Debug.Log("PriceMap: capturas guardadas en " + carpeta + " (solo " + string.Join(", ", solo) + ")");
                Application.Quit();
                yield break;
            }

            // Recorrido: unos 5,5 km al norte y vuelta; las teselas lejanas se liberan (nunca más de 7×7)
            Debug.Log($"PriceMap: teselas cargadas al inicio: {mapa.TeselasCargadas} (cámara a {FindFirstObjectByType<CamaraMapa>().distancia:F0} m, inclinación {FindFirstObjectByType<CamaraMapa>().inclinacion:F0}°)");
            mapa.Centrar(new Coordenada(36.8279, -6.3528));
            yield return new WaitForSeconds(6f);
            Debug.Log($"PriceMap: teselas cargadas a 5,5 km: {mapa.TeselasCargadas}");
            if (mapa.TeselasCargadas > 49) Debug.LogError($"PriceMap: demasiadas teselas cargadas ({mapa.TeselasCargadas} > 7×7)");
            yield return Capturar("lejos");
            mapa.Centrar(new Coordenada(mapa.latitud, mapa.longitud));
            yield return new WaitForSeconds(4f);
            Debug.Log($"PriceMap: teselas cargadas al volver: {mapa.TeselasCargadas}");
            yield return new WaitForSeconds(1f);
            Debug.Log("PriceMap: capturas guardadas en " + carpeta);
            Application.Quit();
        }

        // Ir ya pulsado: hasta que llegan las rutas de «Cómo llegar» (o el fallo), «Iniciar» de la primera y hasta que la
        // cámara ha llegado y se ven las tarjetas
        IEnumerator EsperarRuta()
        {
            yield return EsperarOpciones();
            if (pantalla.OpcionesRuta == null) { Debug.LogError("PriceMap: no han llegado las rutas de «Cómo llegar»."); yield break; }
            pantalla.IniciarRuta(0);
            yield return EsperarTarjetas();
        }

        // Hasta que llegan las rutas (o el fallo), como mucho 20 s; luego un fotograma para que se disponga la hoja
        IEnumerator EsperarOpciones()
        {
            float limite = Time.realtimeSinceStartup + 20f;
            while (pantalla.OpcionesRuta == null && pantalla.ComoLlegar.Estado.text == Textos.T(ClavesTexto.ComoLlegarCalculando) &&
                   Time.realtimeSinceStartup < limite)
                yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        // Hasta que la cámara llega al usuario y salen las tarjetas, como mucho 5 s; luego un fotograma para que se dispongan
        IEnumerator EsperarTarjetas()
        {
            float limite = Time.realtimeSinceStartup + 5f;
            while (!pantalla.TarjetasRutaVisibles && Time.realtimeSinceStartup < limite) yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        /// <summary>La ruta es la aproximada, va por las calles, las tarjetas llevan "≈" y el toast se ve bajo la de arriba.</summary>
        void ComprobarAproximada(string caso, List<string> anuncios)
        {
            var ruta = pantalla.RutaDibujada;
            var toast = pantalla.Toast;
            var arriba = pantalla.TarjetaManiobra;
            var abajo = pantalla.TarjetaRuta;
            Debug.Log($"PriceMap: ruta aproximada ({caso}): {ruta?.Puntos.Count ?? 0} puntos, {ruta?.Metros ?? 0:F0} m, {ruta?.Minutos ?? 0} min; " +
                      $"toast \"{toast?.Texto.text}\" visible {toast?.Visible} en {toast?.Texto.worldBound}; anuncios: {string.Join(" | ", anuncios)}");
            if (ruta == null || !ruta.Aproximada) { Debug.LogError($"PriceMap: sin conexión no ha salido la ruta aproximada ({caso})."); return; }
            if (ruta.Puntos.Count <= 2) Debug.LogError($"PriceMap: la ruta aproximada ({caso}) no va por las calles.");
            if (arriba.Principal.text != Textos.T(ClavesTexto.RutaAproximada)) Debug.LogError($"PriceMap: la tarjeta de arriba ({caso}) no dice que la ruta es aproximada.");
            if (!abajo.Llegada.text.StartsWith("≈") || !abajo.Minutos.text.StartsWith("≈") || !abajo.Distancia.text.StartsWith("≈"))
                Debug.LogError($"PriceMap: la tarjeta de abajo ({caso}) no lleva «≈».");
            if (toast == null || !toast.Visible) { Debug.LogError($"PriceMap: no se ve el toast ({caso})."); return; }
            if (toast.Texto.worldBound.yMin < arriba.worldBound.yMax) Debug.LogError($"PriceMap: el toast ({caso}) no queda bajo la tarjeta de arriba.");
            if (!anuncios.Contains(Textos.T(ClavesTexto.ToastRutaAproximada))) Debug.LogError($"PriceMap: TalkBack no anuncia el toast ({caso}).");
        }

        /// <summary>Con la ruta iniciada se ven las dos tarjetas y los controles son los de la ruta; Debug.LogError si no.</summary>
        void ComprobarRuta(string caso)
        {
            var ruta = pantalla.RutaDibujada;
            var arriba = pantalla.TarjetaManiobra;
            var abajo = pantalla.TarjetaRuta;
            float escala = pantalla.EscalaDp;
            Debug.Log($"PriceMap: ruta ({caso}): {ruta?.Puntos.Count ?? 0} puntos; arriba \"{arriba.Principal.text}\" / \"{arriba.Siguiente.text}\" {arriba.worldBound}; " +
                      $"abajo \"{abajo.Llegada.text} {abajo.RotuloLlegada.text} · {abajo.Minutos.text} {abajo.RotuloMinutos.text} · {abajo.Distancia.text} {abajo.RotuloDistancia.text}\" " +
                      $"{abajo.worldBound}; TalkBack \"{arriba.Anuncio}\" y \"{abajo.Anuncio}\"; cámara a {FindFirstObjectByType<CamaraMapa>().distancia:F0} m");
            if (ruta == null || ruta.Puntos.Count < 2) { Debug.LogError($"PriceMap: ruta ({caso}) sin dibujar."); return; }
            if (escala <= 0f || abajo.resolvedStyle.display == DisplayStyle.None || arriba.resolvedStyle.display == DisplayStyle.None)
            { Debug.LogError($"PriceMap: ruta ({caso}) sin las dos tarjetas a la vista."); return; }
            if (pantalla.Pildora != null && pantalla.Pildora.resolvedStyle.display != DisplayStyle.None && pantalla.Pildora.parent.resolvedStyle.display != DisplayStyle.None)
                Debug.LogError($"PriceMap: con ruta ({caso}) se ve la píldora de precios.");
            if (pantalla.BotonTema.parent.resolvedStyle.display != DisplayStyle.None) Debug.LogError($"PriceMap: con ruta ({caso}) se ve el botón de tema.");
            if (pantalla.Buscador.Visible) Debug.LogError($"PriceMap: con ruta ({caso}) se ve la cápsula del buscador.");
            var ubic = pantalla.BotonUbicacion?.worldBound;
            if (ubic.HasValue)
            {
                Debug.Log($"PriceMap: con ruta ({caso}), botón de ubicación en {ubic.Value}");
                if (ubic.Value.yMax > abajo.worldBound.yMin || ubic.Value.xMin > Screen.width * escala / 2f)
                    Debug.LogError($"PriceMap: con ruta ({caso}) el botón de ubicación no queda abajo a la izquierda encima de la tarjeta.");
            }
        }

        /// <summary>Da Debug.LogError si la zona pisa alguno de los controles (medio dp de tolerancia).</summary>
        static void SinSolape(string que, Rect zona, params (string nombre, VisualElement control)[] controles)
        {
            var z = Rect.MinMaxRect(zona.xMin + 0.5f, zona.yMin + 0.5f, zona.xMax - 0.5f, zona.yMax - 0.5f);
            foreach (var (nombre, control) in controles)
            {
                if (control == null || control.resolvedStyle.display == DisplayStyle.None) continue;
                var r = control.worldBound;
                if (float.IsNaN(r.x) || r.width <= 0f) continue;
                if (z.Overlaps(r)) Debug.LogError($"PriceMap: {que} pisa {nombre} ({zona} y {r}).");
            }
        }

        int Visibles()
        {
            int n = 0;
            var capa = pantalla != null ? pantalla.Capa : null;
            if (capa != null) foreach (var m in capa.Marcadores) if (m.Visible) n++;
            return n;
        }

        /// <summary>Preferencias en memoria para la bienvenida de la captura: las de verdad no se tocan.</summary>
        class PreferenciasCaptura : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        /// <summary>Notificaciones aún sin permiso, como en un Android 13 recién instalado.</summary>
        class NotificacionesCaptura : INotificaciones
        {
            public EstadoNotificaciones Estado => EstadoNotificaciones.SinPermiso;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
        }

        /// <summary>
        /// Ningún texto a la vista necesita más alto o más ancho (su palabra más larga) del que tiene ni se sale por los lados, y
        /// los botones miden 48 dp o más. Devuelve cuántos textos ha mirado.
        /// </summary>
        static int RevisarTextos(VisualElement vista, Action<string> mal)
        {
            int textos = 0;
            vista.Query<TextElement>().ForEach(t =>
            {
                var b = t.worldBound;
                if (float.IsNaN(b.width) || b.width <= 0f) return;
                for (VisualElement e = t; e != null && e != vista; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return;
                if (t is Button && t.pickingMode != PickingMode.Ignore && b.height < 47.5f) mal($"el botón \"{t.name}\" mide {b}");
                if (string.IsNullOrEmpty(t.text)) return;
                textos++;
                var caja = t.contentRect;
                var necesita = t.MeasureTextSize(t.text, caja.width + 1f, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                if (necesita.y > caja.height + 1f) mal($"\"{t.text}\" necesita {necesita.y:F1} dp de alto y tiene {caja.height:F1}");
                foreach (var palabra in t.text.Replace("<u>", "").Replace("</u>", "").Split(' ', (char)0x200B)) // también por donde se puede partir un correo
                {
                    float w = t.MeasureTextSize(palabra, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
                    if (w > caja.width + 1f) mal($"\"{palabra}\" necesita {w:F1} dp de ancho y tiene {caja.width:F1}");
                }
                if (b.xMin < vista.worldBound.xMin - 0.5f || b.xMax > vista.worldBound.xMax + 0.5f) mal($"\"{t.text}\" se sale ({b})");
            });
            return textos;
        }

        /// <summary>Escribe en el registro dónde está cada elemento de la interfaz, con su texto y su fuente.</summary>
        static void Diagnostico()
        {
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                var raiz = doc.rootVisualElement;
                if (raiz == null) continue;
                Debug.Log($"PriceMap: panel {raiz.layout} pantalla {Screen.width}x{Screen.height} dpi {Screen.dpi}");
                raiz.Query<UnityEngine.UIElements.VisualElement>().ForEach(e =>
                {
                    if (e.GetFirstAncestorOfType<MarcadorLugar>() != null) return; // 124 marcadores: solo su raíz
                    if (e is PuntoInteresVista || e.GetFirstAncestorOfType<PuntoInteresVista>() != null) return; // cientos de puntos
                    var t = e as UnityEngine.UIElements.TextElement;
                    Debug.Log($"PriceMap:   {e.name} [{string.Join(" ", e.GetClasses())}] {e.worldBound} display={e.resolvedStyle.display}" +
                              (t != null ? $" texto=\"{t.text}\" tamaño={t.resolvedStyle.fontSize} fuente={t.resolvedStyle.unityFont?.name ?? "-"} def={t.resolvedStyle.unityFontDefinition.fontAsset?.name ?? "-"} color={t.resolvedStyle.color}" : ""));
                });
            }
        }

        IEnumerator Capturar(string nombre)
        {
            // Renderizar a texturas permite capturar la ventana oculta sin depender del swapchain de Windows.
            var panel = pantalla.GetComponent<UIDocument>().panelSettings;
            var camara = Camera.main;
            if (camara == null) camara = FindFirstObjectByType<Camera>();
            var fondo = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            var interfaz = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            fondo.Create(); interfaz.Create();
            var destinoPanel = panel.targetTexture;
            var destinoCamara = camara.targetTexture;
            var limpiarPanel = panel.clearColor;
            var colorPanel = panel.colorClearValue;
            panel.clearColor = true;
            panel.colorClearValue = Color.clear;
            panel.targetTexture = interfaz;
            camara.targetTexture = fondo;
            yield return null;
            yield return new WaitForEndOfFrame();
            // La ventana oculta puede omitir el render automático de la cámara.
            camara.Render();
            var anterior = RenderTexture.active;
            var imagen = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            var ui = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            RenderTexture.active = fondo;
            imagen.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            RenderTexture.active = interfaz;
            ui.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            var basePixeles = imagen.GetPixels();
            var uiPixeles = ui.GetPixels();
            for (int i = 0; i < basePixeles.Length; i++)
            {
                // UI Toolkit entrega el color premultiplicado por alfa.
                basePixeles[i] = uiPixeles[i] + basePixeles[i] * (1f - uiPixeles[i].a);
                basePixeles[i].a = 1f;
            }
            imagen.SetPixels(basePixeles); imagen.Apply();
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
            RenderTexture.active = anterior;
            panel.targetTexture = destinoPanel;
            panel.clearColor = limpiarPanel;
            panel.colorClearValue = colorPanel;
            camara.targetTexture = destinoCamara;
            Destroy(imagen); Destroy(ui); fondo.Release(); interfaz.Release(); Destroy(fondo); Destroy(interfaz);
            yield return null;
        }
    }
}
