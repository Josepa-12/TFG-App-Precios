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
    public class CapturaPruebas : MonoBehaviour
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
                (nameof(Clientes), Clientes), (nameof(Actividad), Actividad),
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

        /// <summary>
        /// Captura "marcadores" centrada en Clínica Areas y registra el mayor desvío entre la punta de cada
        /// marcador visible (su worldBound tras la disposición) y la proyección de su coordenada.
        /// </summary>
        IEnumerator Marcadores()
        {
            var capa = pantalla != null ? pantalla.Capa : null;
            if (capa == null) { Debug.LogError("PriceMap: no hay capa de marcadores que capturar."); yield break; }
            // Con Ninguno (por defecto) no hay marcadores: elige Todos para la captura y luego deja la preferencia como estaba
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                var e = MarcadoresConTodos(capa);
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                // Vuelve al filtro de antes en la app y deja la preferencia tal cual estaba (también "sin clave")
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
                Debug.Log($"PriceMap: preferencia del filtro restaurada ({filtroGuardado ?? "sin guardar"}; antes {filtroAntes}).");
            }
        }

        /// <summary>
        /// Captura "filtro": Hostelería elegida y el menú abierto. Registra el recorrido de TalkBack con el menú
        /// abierto (píldora y las 5 opciones, Hostelería seleccionada) y deja el filtro y la preferencia como estaban.
        /// </summary>
        IEnumerator FiltroAbierto()
        {
            if (pantalla == null || pantalla.Pildora == null) { Debug.LogError("PriceMap: no hay píldora \"Precios\" que capturar."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Hosteleria);
            try
            {
                yield return new WaitForSeconds(1f);
                pantalla.AlternarMenu();
                yield return new WaitForSeconds(0.5f);
                var recorrido = pantalla.Accesibilidad.RecorridoConEstado();
                var texto = new System.Text.StringBuilder();
                foreach (var (etiqueta, seleccionada) in recorrido) texto.Append(" | ").Append(etiqueta).Append(seleccionada ? " (seleccionada)" : "");
                Debug.Log($"PriceMap: recorrido de TalkBack con el menú abierto ({recorrido.Count}):{texto}");

                var esperado = new List<(string, bool)> { (Textos.T(ClavesTexto.PreciosControl), false) };
                foreach (var f in ReglaFiltro.Opciones) esperado.Add((Textos.T(TextosFiltro.ClaveOpcion(f)), f == FiltroPrecios.Hosteleria));
                bool igual = recorrido.Count == esperado.Count;
                for (int i = 0; igual && i < esperado.Count; i++) igual = recorrido[i] == esperado[i];
                if (!igual) Debug.LogError("PriceMap: el recorrido con el menú abierto no es la píldora y las 5 opciones con Hostelería seleccionada.");
                if (!pantalla.MenuAbierto) Debug.LogError("PriceMap: el menú \"Precios\" no está abierto en la captura.");
                var anuncio = PantallaMapa.AnuncioFiltro(FiltroPrecios.Hosteleria);
                Debug.Log($"PriceMap: anuncio al elegir Hostelería: \"{anuncio}\"");
                if (anuncio.Contains(ClavesTexto.PreciosAnuncio)) Debug.LogError("PriceMap: falta el texto del anuncio del filtro en la tabla.");
                yield return Capturar("filtro");
                yield return new WaitForSeconds(1f);

                pantalla.CerrarMenu();
                Debug.Log($"PriceMap: menú cerrado; recorrido de TalkBack con {pantalla.Accesibilidad.Recorrido().Count} entradas (vuelven botones y marcadores).");
            }
            finally
            {
                if (pantalla.MenuAbierto) pantalla.CerrarMenu();
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
                Debug.Log($"PriceMap: preferencia del filtro restaurada tras la captura del menú ({filtroGuardado ?? "sin guardar"}; antes {filtroAntes}).");
            }
        }

        /// <summary>
        /// Captura "puntos": el centro de Sanlúcar con los puntos de interés y los marcadores (filtro Todos).
        /// Registra los puntos visibles por categoría y comprueba que no hay paradas de autobús ni oficinas,
        /// cuántos se ocultan por repetir un lugar visible y por solape, y que ningún par visible se pisa.
        /// </summary>
        IEnumerator Puntos()
        {
            var capaPuntos = pantalla != null ? pantalla.CapaPuntos : null;
            if (capaPuntos == null) { Debug.LogError("PriceMap: no hay capa de puntos de interés que capturar."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(3f);
                yield return new WaitForEndOfFrame();
                var porCategoria = new SortedDictionary<string, int>();
                int visibles = 0, prohibidos = 0, sanidad = 0;
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    visibles++;
                    var c = v.Categoria.ToString();
                    porCategoria[c] = porCategoria.TryGetValue(c, out var n) ? n + 1 : 1;
                    if (v.Punto.Subclase == "bus_stop" || v.Punto.Subclase == "office") prohibidos++;
                    if (v.SanidadPublica) sanidad++;
                }
                var texto = new System.Text.StringBuilder();
                foreach (var par in porCategoria) texto.Append(' ').Append(par.Key).Append('=').Append(par.Value);
                Debug.Log($"PriceMap: puntos de interés en las teselas {mapa.PuntosInteres.Count}, con categoría {capaPuntos.Vistas.Count}, " +
                          $"visibles {visibles} (cámara a {mapa.DistanciaCamara:F0} m); sanidad pública visibles {sanidad}; por categoría:{texto}");
                if (visibles == 0) Debug.LogError("PriceMap: ningún punto de interés visible en la captura de puntos.");
                if (prohibidos > 0) Debug.LogError($"PriceMap: {prohibidos} paradas de autobús u oficinas visibles.");

                // Repetidos y solapes (parte 2): con las cajas reales tras la disposición (círculo y nombre)
                var cajas = new List<(Rect caja, string nombre)>();
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    var caja = v.Icono.worldBound;
                    if (v.Nombre != null && v.Nombre.worldBound.width > 0f)
                        caja = Rect.MinMaxRect(Mathf.Min(caja.xMin, v.Nombre.worldBound.xMin), Mathf.Min(caja.yMin, v.Nombre.worldBound.yMin),
                                               Mathf.Max(caja.xMax, v.Nombre.worldBound.xMax), Mathf.Max(caja.yMax, v.Nombre.worldBound.yMax));
                    if (float.IsNaN(caja.x)) continue;
                    // Medio dp de tolerancia: bordes que solo se tocan por redondeo no cuentan como solape
                    cajas.Add((Rect.MinMaxRect(caja.xMin + 0.25f, caja.yMin + 0.25f, caja.xMax - 0.25f, caja.yMax - 0.25f), v.Punto.Nombre));
                }
                int pares = 0; string ejemplo = "-";
                for (int i = 0; i < cajas.Count; i++)
                    for (int j = i + 1; j < cajas.Count; j++)
                        if (cajas[i].caja.Overlaps(cajas[j].caja)) { pares++; if (pares == 1) ejemplo = $"\"{cajas[i].nombre}\" y \"{cajas[j].nombre}\""; }
                int repetidosVisibles = 0;
                var lugares = new List<Lugar>();
                foreach (var m in pantalla.Capa.Marcadores) if (m.Visible) lugares.Add(m.Lugar);
                foreach (var v in capaPuntos.Vistas)
                    if (v.Visible && ReglaPuntosInteres.EsRepetido(v.Punto.Nombre, v.Punto.Posicion, lugares)) repetidosVisibles++;
                Debug.Log($"PriceMap: puntos ocultos por repetir un lugar visible {capaPuntos.OcultosPorRepetido}, por solape {capaPuntos.OcultosPorSolape}; " +
                          $"pares de puntos visibles que se solapan {pares} (medidos {cajas.Count}; primero: {ejemplo}); " +
                          $"puntos visibles que repiten un lugar visible {repetidosVisibles}");
                if (pares > 0) Debug.LogError($"PriceMap: {pares} pares de puntos de interés visibles se solapan.");
                if (repetidosVisibles > 0) Debug.LogError($"PriceMap: {repetidosVisibles} puntos salen a la vez como lugar y como punto.");
                if (capaPuntos.OcultosPorSolape == 0) Debug.LogError("PriceMap: ningún punto oculto por solape en el centro de Sanlúcar.");
                RecorridoDePuntos(capaPuntos);
                yield return Capturar("puntos");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
            }
        }

        /// <summary>
        /// Historia 1.6 (parte 3): registra el recorrido de TalkBack de la captura "puntos" (cuántos lugares y
        /// cuántos puntos, y los tres primeros puntos) y comprueba que ningún punto va antes que un lugar, que hay
        /// uno por cada vista visible y que los que tienen nombre se leen "nombre, categoría".
        /// </summary>
        void RecorridoDePuntos(CapaPuntosInteres capaPuntos)
        {
            var marcas = pantalla.Accesibilidad.RecorridoDeMarcas();
            int lugares = 0, puntos = 0, desordenados = 0;
            bool hayPunto = false;
            var primeros = new List<string>();
            var etiquetas = new HashSet<string>();
            foreach (var (etiqueta, grupo) in marcas)
            {
                if (grupo == AccesibilidadPantalla.GrupoPuntos)
                {
                    puntos++;
                    hayPunto = true;
                    etiquetas.Add(etiqueta);
                    if (primeros.Count < 3) primeros.Add("\"" + etiqueta + "\"");
                }
                else
                {
                    lugares++;
                    if (hayPunto) desordenados++;
                }
            }
            Debug.Log($"PriceMap: recorrido de TalkBack en la captura de puntos: {pantalla.Accesibilidad.Recorrido().Count} entradas, " +
                      $"{lugares} lugares y {puntos} puntos; primeros puntos: {(primeros.Count > 0 ? string.Join(", ", primeros) : "-")}");
            if (desordenados > 0) Debug.LogError($"PriceMap: {desordenados} lugares van después de algún punto en el recorrido de TalkBack.");
            if (lugares != Visibles()) Debug.LogError($"PriceMap: {lugares} lugares en el recorrido y {Visibles()} marcadores visibles.");
            if (puntos != capaPuntos.Visibles) Debug.LogError($"PriceMap: {puntos} puntos en el recorrido y {capaPuntos.Visibles} visibles.");
            if (puntos == 0) Debug.LogError("PriceMap: ningún punto de interés en el recorrido de TalkBack.");

            // Cada punto visible está en el recorrido con su texto, y la categoría no es una clave sin traducir
            int malLeidos = 0; string ejemplo = "-";
            foreach (var v in capaPuntos.Vistas)
            {
                if (!v.Visible) continue;
                var categoria = Textos.T(v.SanidadPublica ? ClavesTexto.PoiSanidadPublica : TextosPuntos.ClaveCategoria(v.Categoria));
                var esperado = TextosPuntos.Anuncio(v);
                if (etiquetas.Contains(esperado) && !categoria.StartsWith("poi.")) continue;
                malLeidos++;
                if (malLeidos == 1) ejemplo = $"\"{v.Punto.Nombre}\" ({v.Categoria}) se esperaba \"{esperado}\" con la categoría \"{categoria}\"";
            }
            if (malLeidos > 0) Debug.LogError($"PriceMap: {malLeidos} puntos no se leen como \"nombre, categoría\" o solo la categoría; primero: {ejemplo}");
        }

        /// <summary>
        /// Ajuste visual de los controles: en EditMode no se resuelven estilos, así que aquí, ya dispuesta la interfaz y
        /// en el tema actual, se comprueba que la sombra de la píldora, del menú y de la columna, y el borde de cristal
        /// de la columna, tienen color (--sombra y --borde-cristal resueltos, alfa mayor que 0).
        /// </summary>
        void ComprobarSombras()
        {
            var columna = pantalla?.BotonTema?.parent?.parent;
            var controles = new (string nombre, VisualElement elemento, bool borde)[]
            {
                ("la píldora", pantalla?.Pildora, false), ("el menú", pantalla?.Menu, false), ("la columna", columna, true),
            };
            foreach (var (nombre, elemento, borde) in controles)
            {
                var sombra = SombraSuave.De(elemento);
                if (sombra == null) { Debug.LogError($"PriceMap: {nombre} no lleva sombra suave."); continue; }
                Debug.Log($"PriceMap: sombra de {nombre} en tema {tema.Actual}: {sombra.Color}" + (borde ? $"; borde de cristal {sombra.Borde}" : ""));
                if (sombra.Color.a <= 0f) Debug.LogError($"PriceMap: la sombra de {nombre} no tiene color en tema {tema.Actual} (--sombra sin resolver).");
                if (borde && (!sombra.ConBorde || sombra.Borde.a <= 0f)) Debug.LogError($"PriceMap: el borde de cristal de {nombre} no tiene color en tema {tema.Actual} (--borde-cristal sin resolver).");
            }
        }

        /// <summary>
        /// Historia 1.7: el botón de ubicación está en la columna de controles, debajo del de tema; con la ubicación
        /// falsa (Plaza del Cabildo, rumbo 45°) se ve el círculo con el cono y no sale la explicación del permiso.
        /// La columna mide 48 × 96 dp.
        /// </summary>
        void Ubicacion()
        {
            var boton = pantalla != null ? pantalla.BotonUbicacion : null;
            var columna = boton?.parent?.parent;
            var tema = pantalla != null ? pantalla.BotonTema : null;
            bool enPila = columna != null && columna.name == "columna-controles" && tema != null && tema.parent?.parent == columna;
            bool debajo = enPila && boton.worldBound.yMin >= tema.worldBound.yMax - 0.5f;
            var marcador = pantalla != null ? pantalla.MarcadorPosicion : null;
            if (columna != null)
            {
                var medida = columna.layout.size;
                Debug.Log($"PriceMap: columna de controles de {medida.x:F1} × {medida.y:F1} dp en {columna.worldBound} (panel)");
                if (Mathf.Abs(medida.x - 48f) > 0.5f || Mathf.Abs(medida.y - 96f) > 0.5f) Debug.LogError("PriceMap: la columna de controles no mide 48 × 96 dp.");
            }
            Debug.Log($"PriceMap: botón de ubicación {(boton != null ? boton.worldBound.ToString() : "-")} en la columna de controles {enPila}, debajo del de tema {debajo}; " +
                      $"círculo visible {marcador?.Visible ?? false}, cono {marcador?.ConoVisible ?? false} a {marcador?.AnguloCono ?? 0f:F1}° (giro del mapa {mapa.Giro:F1}°); " +
                      $"explicación abierta {pantalla?.ExplicacionAbierta ?? false}");
            if (!enPila) Debug.LogError("PriceMap: el botón de ubicación no está en la columna de controles con el de tema.");
            else if (!debajo) Debug.LogError("PriceMap: el botón de ubicación no está debajo del de tema.");
            if (marcador == null || !marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: no se ve el círculo de la posición con su cono.");
            if (pantalla != null && pantalla.ExplicacionAbierta) Debug.LogError("PriceMap: con la ubicación falsa no debería salir la explicación del permiso.");
        }

        /// <summary>
        /// Historia 1.7 (parte 2), captura "posicion": con el mapa lejos, el botón centra en el usuario (Plaza del
        /// Cabildo, rumbo 45°) y se ven el círculo y el cono en el centro. Después, el segundo toque orienta al norte.
        /// Registra la etiqueta de TalkBack del botón en cada paso.
        /// </summary>
        IEnumerator Posicion()
        {
            if (pantalla == null || pantalla.BotonUbicacion == null) { Debug.LogError("PriceMap: no hay botón de ubicación que capturar."); yield break; }
            mapa.Centrar(new Coordenada(36.7830, -6.3528)); // unos 570 m al norte: el usuario no está centrado
            yield return new WaitForSeconds(1f);
            var antes = pantalla.AccionUbicacionActual();
            Debug.Log($"PriceMap: botón de ubicación lejos del usuario: {antes} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (antes != AccionUbicacion.Centrar) Debug.LogError("PriceMap: lejos del usuario, el botón de ubicación debería centrar.");
            pantalla.TocarUbicacion();
            yield return new WaitForSeconds(3f);
            yield return new WaitForEndOfFrame();

            var marcador = pantalla.MarcadorPosicion;
            float escala = pantalla.EscalaDp;
            var centroPantalla = new Vector2(Screen.width / 2f, Screen.height / 2f) * escala;
            float desvio = marcador != null ? Vector2.Distance(marcador.Posicion, centroPantalla) : float.PositiveInfinity;
            var despues = pantalla.AccionUbicacionActual();
            Debug.Log($"PriceMap: captura de posición: círculo visible {marcador?.Visible ?? false} a {desvio:F1} dp del centro, " +
                      $"cono {marcador?.ConoVisible ?? false} a {marcador?.AnguloCono ?? 0f:F1}° (giro del mapa {mapa.Giro:F1}°); " +
                      $"distancia al centro {pantalla.DistanciaAlCentroDp():F1} dp; botón: {despues} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (marcador == null || !marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: no se ve el círculo de la posición con su cono.");
            else if (desvio >= ServicioUbicacion.UmbralCentradoDp) Debug.LogError($"PriceMap: el círculo no está centrado ({desvio:F1} dp).");
            if (despues != AccionUbicacion.OrientarNorte) Debug.LogError("PriceMap: centrado y con el mapa girado, el botón debería orientar al norte.");
            yield return Capturar("posicion");
            yield return new WaitForSeconds(1f);

            pantalla.TocarUbicacion(); // segundo toque: norte arriba
            yield return null;
            Debug.Log($"PriceMap: segundo toque: giro del mapa {mapa.Giro:F1}°; botón: {pantalla.AccionUbicacionActual()} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (!ServicioUbicacion.AlNorte(mapa.Giro)) Debug.LogError("PriceMap: el segundo toque no ha orientado el mapa al norte.");
        }

        /// <summary>
        /// Historia 2.6: la fila de acciones de la ficha enseña coche (elegido) y a pie con sus minutos e Ir, entre la
        /// cabecera y los conceptos, sin tapar ninguno de los dos.
        /// </summary>
        void ComprobarAcciones(FichaLugar ficha)
        {
            var a = ficha.Acciones;
            var cabecera = ficha.Hoja.Q("ficha-cabecera").worldBound;
            var fila = a.worldBound;
            var contenido = ficha.Contenido.worldBound;
            Debug.Log($"PriceMap: fila de acciones {fila} (visible {ficha.AccionesVisibles}); coche \"{a.Coche.Tiempo.text}\" " +
                      $"{a.Coche.worldBound}, a pie \"{a.APie.Tiempo.text}\" {a.APie.worldBound}, Ir {a.Ir.worldBound}; elegido {a.Elegido}; " +
                      $"TalkBack \"{a.Anuncio(ModoViaje.Coche)}\", \"{a.Anuncio(ModoViaje.APie)}\", \"{a.AnuncioIr}\"");
            if (!ficha.AccionesVisibles || fila.height < 48f) Debug.LogError("PriceMap: la fila de acciones de la ficha no se ve.");
            if (a.Elegido != ModoViaje.Coche || !a.Coche.Elegido || a.APie.Elegido) Debug.LogError("PriceMap: al abrir la ficha, el coche no es el modo elegido.");
            if (a.Coche.Estado != EstadoTiempo.Minutos || a.APie.Estado != EstadoTiempo.Minutos)
                Debug.LogError("PriceMap: la fila de acciones no tiene los minutos de los dos modos.");
            if (a.Coche.worldBound.height < 48f - 0.5f || a.Ir.worldBound.height < 52f - 0.5f)
                Debug.LogError("PriceMap: los modos no llegan a 48 dp o Ir a 52 dp.");
            if (fila.yMin < cabecera.yMax - 0.5f || contenido.yMin < fila.yMax - 0.5f)
                Debug.LogError($"PriceMap: la fila de acciones tapa la cabecera ({cabecera.yMax:F0}) o los conceptos ({contenido.yMin:F0}).");
        }

        /// <summary>
        /// Historia 1.8 (parte 1), captura "ficha": con Todos, el mapa centrado en Clínica Areas y un toque (simulado
        /// en la punta de su marcador llamando directamente a PantallaMapa.TocarMapa, sin pasar por CamaraMapa) abre su ficha. Registra áreas y filas
        /// y comprueba "desde 40 €", que no queda ningún "Consultar", el origen, la frescura y que ningún texto se monta
        /// (SolapesFicha); después el botón atrás la cierra. La repite a 360 dp con la fuente al 130 % (captura
        /// "ficha-estrecha"). Deja el filtro, la preferencia, el ancho y la fuente como estaban.
        /// </summary>
        IEnumerator Ficha()
        {
            var capa = pantalla != null ? pantalla.Capa : null;
            if (capa == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha que capturar."); yield break; }
            MarcadorLugar areas = null;
            foreach (var m in capa.Marcadores) if (m.Lugar.Id == "clinica-areas") areas = m;
            if (areas == null) { Debug.LogError("PriceMap: falta el marcador de Clínica Areas."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                mapa.Centrar(areas.Lugar.Posicion);
                yield return new WaitForSeconds(2f);
                yield return new WaitForEndOfFrame();
                var punta = mapa.Proyectar(areas.Lugar.Posicion);
                bool abierta = pantalla.TocarMapa(punta, pantalla.EscalaDp);
                var ficha = pantalla.Ficha;
                Debug.Log($"PriceMap: toque en Clínica Areas ({punta}): ficha abierta {abierta} ({ficha.Lugar?.Nombre ?? "-"}); " +
                          $"tipo \"{ficha.Tipo.text}\"; dirección \"{ficha.Direccion.text}\"; áreas: {string.Join(", ", ficha.Areas.Select(a => a.text))}");
                foreach (var f in ficha.Filas)
                    Debug.Log($"PriceMap:   {f.Concepto.Area} | {f.Nombre.text} | {f.Precio.text}{(f.Unidad != null ? " " + f.Unidad.text : "")} | {f.Origen.text} | {f.Frescura?.text ?? "-"}");
                if (!abierta || ficha.Lugar?.Id != "clinica-areas") Debug.LogError("PriceMap: el toque en Clínica Areas no ha abierto su ficha.");
                else
                {
                    var sesion = ficha.Fila("fisioterapia/sesion-de-fisioterapia");
                    if (sesion == null || sesion.Precio.text != "desde " + FormatoPrecio.Euros(4000)) Debug.LogError("PriceMap: falta \"Sesión de fisioterapia · desde 40 €\".");
                    else if (sesion.Frescura == null) Debug.LogError("PriceMap: la sesión de fisioterapia no tiene punto de frescura.");
                    // Los conceptos sin importe se borraron de los datos (18/11/2026)
                    if (ficha.Filas.Any(f => f.Precio.text == Textos.T(ClavesTexto.FichaConsultar))) Debug.LogError("PriceMap: la ficha de Clínica Areas aún tiene conceptos \"Consultar\".");
                    if (sesion != null && !sesion.Origen.text.Contains("13/11/2026")) Debug.LogError("PriceMap: el origen no lleva la fecha de la web.");
                }
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: hoja de la ficha {ficha.Hoja.worldBound} (panel {ficha.worldBound}); contenido {ficha.Contenido.worldBound}; " +
                          $"filas {ficha.Contenido.contentContainer.worldBound.height:F0} dp de alto en un viewport de {ficha.Contenido.contentViewport.worldBound.height:F0} dp");
                SolapesFicha($"{AnchoMovilDp:F0} dp");
                ComprobarAcciones(ficha);
                ComprobarCentrado(areas.Lugar);
                // El marcador de la ficha abierta no lo oculta la píldora aunque el centrado lo deje debajo
                Debug.Log($"PriceMap: con la ficha abierta, marcador de Clínica Areas visible {areas.Visible} en {areas.ZonaDp}");
                if (!areas.Visible) Debug.LogError("PriceMap: con su ficha abierta, el marcador de Clínica Areas no se ve.");
                yield return Capturar("ficha");
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                Debug.Log($"PriceMap: tras el botón atrás, ficha abierta {pantalla.FichaAbierta}");
                if (pantalla.FichaAbierta) Debug.LogError("PriceMap: el botón atrás no ha cerrado la ficha.");

                // La misma ficha en un móvil estrecho (360 dp) y con la fuente al 130 %
                EscalaFuente.Forzada = () => 1.3f;
                CambiarAnchoPanel(360f);
                yield return new WaitForSeconds(0.5f);
                pantalla.AbrirFicha(areas.Lugar);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                float anchoPanel = Screen.width * pantalla.EscalaDp;
                Debug.Log($"PriceMap: ficha estrecha en un panel de {anchoPanel:F0} dp con la fuente al 130 % " +
                          $"(título a {ficha.Titulo.resolvedStyle.fontSize:F1} dp)");
                if (Mathf.Abs(anchoPanel - 360f) > 0.5f) Debug.LogError($"PriceMap: la ficha estrecha se midió en un panel de {anchoPanel:F1} dp y no de 360 dp.");
                SolapesFicha("360 dp y fuente al 130 %");
                yield return Capturar("ficha-estrecha");
                yield return new WaitForSeconds(1f);
                // Se cierra la ficha y se vuelve a 412 dp y a la fuente del sistema; después, unos fotogramas para que se
                // disponga: si la siguiente ficha se abre en el mismo fotograma, la hoja aún tiene la medida de esta
                pantalla.CerrarFicha();
                RestaurarAnchoYFuente();
                yield return new WaitForSeconds(0.5f);
            }
            finally
            {
                RestaurarAnchoYFuente();
                pantalla.CerrarFicha();
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
            }
        }

        /// <summary>Panel de 412 dp y fuente del sistema, como antes de la ficha estrecha.</summary>
        void RestaurarAnchoYFuente()
        {
            if (EscalaFuente.Forzada == null) return;
            EscalaFuente.Forzada = null;
            CambiarAnchoPanel(AnchoMovilDp);
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            if (raiz != null) EscalaFuente.Aplicar(raiz, EscalaFuente.Sistema); // ficha y puntos creados con el 130 %
            pantalla.CapaPuntos?.OlvidarMedidas();
        }

        /// <summary>Cambia el ancho (dp) del panel de la captura; vuelve con AnchoMovilDp.</summary>
        void CambiarAnchoPanel(float anchoDp)
        {
            if (ajustesCambiados == null) return;
            ajustesCambiados.referenceResolution = new Vector2Int((int)anchoDp,
                Screen.width > 0 ? Mathf.RoundToInt(anchoDp * Screen.height / Screen.width) : 915);
        }

        /// <summary>
        /// Ninguna caja de texto de la ficha abierta pisa a otra (medio dp de tolerancia) y ningún texto necesita más
        /// alto del que tiene su caja (si no, se dibuja fuera de ella, encima de lo de debajo). Da Debug.LogError si falla.
        /// </summary>
        void SolapesFicha(string caso)
        {
            var hoja = pantalla.Ficha.Hoja;
            var textos = new List<TextElement>();
            hoja.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrEmpty(t.text) || t.resolvedStyle.display == DisplayStyle.None) return;
                var b = t.worldBound;
                if (float.IsNaN(b.x) || b.width <= 0f) return;
                textos.Add(t);
            });
            int pares = 0, desbordados = 0;
            string ejemplo = "-";
            for (int i = 0; i < textos.Count; i++)
            {
                var a = textos[i].worldBound;
                var ra = Rect.MinMaxRect(a.xMin + 0.5f, a.yMin + 0.5f, a.xMax - 0.5f, a.yMax - 0.5f);
                for (int j = i + 1; j < textos.Count; j++)
                {
                    if (!ra.Overlaps(textos[j].worldBound)) continue;
                    pares++;
                    if (ejemplo == "-") ejemplo = $"\"{textos[i].text}\" pisa \"{textos[j].text}\"";
                }
                // Alto que necesita el texto con su ancho actual (más 1 dp: medido justo a su ancho, el redondeo parte
                // en dos líneas textos que caben en una)
                var necesita = textos[i].MeasureTextSize(textos[i].text, textos[i].contentRect.width + 1f, VisualElement.MeasureMode.Exactly,
                    0f, VisualElement.MeasureMode.Undefined);
                if (necesita.y > textos[i].contentRect.height + 1f)
                {
                    desbordados++;
                    if (ejemplo == "-") ejemplo = $"\"{textos[i].text}\" necesita {necesita.y:F1} dp y tiene {textos[i].contentRect.height:F1}";
                }
            }
            Debug.Log($"PriceMap: ficha ({caso}): {textos.Count} textos; pares que se pisan {pares}; textos más altos que su caja {desbordados} (primero: {ejemplo})");
            if (textos.Count == 0) Debug.LogError($"PriceMap: ficha ({caso}) sin textos medidos.");
            if (pares > 0 || desbordados > 0) Debug.LogError($"PriceMap: la ficha ({caso}) tiene textos montados: {pares} pares y {desbordados} desbordados.");
        }

        /// <summary>
        /// Historia 1.8 (parte 2): con la ficha abierta, el lugar debe caer en el centro horizontal y a media altura de
        /// la zona del mapa sobre la hoja (±2 px).
        /// </summary>
        void ComprobarCentrado(Lugar lugar) => ComprobarCentrado(lugar.Nombre, lugar.Posicion);

        void ComprobarCentrado(string nombre, Coordenada posicion)
        {
            float escala = pantalla.EscalaDp;
            var hoja = pantalla.Ficha.Hoja.worldBound;
            if (escala <= 0f || float.IsNaN(hoja.yMin)) { Debug.LogError("PriceMap: la hoja de la ficha no tiene medida."); return; }
            var esperado = PantallaMapa.PuntoCentradoFicha(Screen.width, Screen.height, hoja.yMin / escala);
            var p = mapa.Proyectar(posicion);
            float desvio = Vector2.Distance(new Vector2(p.X, p.Y), new Vector2(esperado.X, esperado.Y));
            Debug.Log($"PriceMap: {nombre} con la ficha abierta en {p}; esperado {esperado} (borde de la hoja {hoja.yMin / escala:F0} px); desvío {desvio:F1} px");
            if (!p.Delante || desvio > 2f) Debug.LogError($"PriceMap: {nombre} no queda centrado sobre la hoja (desvío {desvio:F1} px).");
        }

        /// <summary>
        /// Historia 2.5 (parte 1), captura "punto": con el mapa en la calle Ancha, una pulsación larga (llamando a
        /// PantallaMapa.PulsarLargoMapa, sin pasar por CamaraMapa) abre la ficha del punto libre con la chincheta.
        /// Comprueba "Punto en el mapa", que Desproyectar devuelve el punto pulsado, el centrado sobre la hoja y la
        /// chincheta; espera la dirección de Photon hasta 8 s, sin dar error si no hay red (se quedan las
        /// coordenadas). Después el botón atrás cierra la ficha y quita la chincheta.
        /// </summary>
        IEnumerator Punto()
        {
            if (pantalla == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha para el punto libre."); yield break; }
            var calleAncha = new Coordenada(36.7781, -6.3515);
            mapa.Centrar(calleAncha);
            yield return new WaitForSeconds(2f);
            yield return new WaitForEndOfFrame();
            var enPantalla = mapa.Proyectar(calleAncha);
            var desproyectado = mapa.Desproyectar(enPantalla);
            double error = desproyectado.HasValue ? desproyectado.Value.DistanciaMetros(calleAncha) : double.PositiveInfinity;
            Debug.Log($"PriceMap: pulsación larga en {enPantalla}; Desproyectar da {desproyectado?.ToString() ?? "-"} ({error:F2} m del punto)");
            if (error > 1.0) Debug.LogError("PriceMap: Desproyectar no devuelve el punto pulsado.");
            bool abierta = pantalla.PulsarLargoMapa(enPantalla);
            var ficha = pantalla.Ficha;
            Debug.Log($"PriceMap: punto libre abierto {abierta}; título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; " +
                      $"debajo \"{ficha.Direccion.text}\"; filas {ficha.Filas.Count}");
            if (!abierta || ficha.Punto == null) { Debug.LogError("PriceMap: la pulsación larga no ha abierto la ficha del punto."); yield break; }
            if (ficha.Tipo.text != Textos.T(ClavesTexto.PuntoTipo)) Debug.LogError("PriceMap: la ficha del punto no dice \"Punto en el mapa\".");
            if (ficha.Filas.Count > 0 || ficha.SinPrecio != null) Debug.LogError("PriceMap: la ficha del punto enseña precios.");

            float espera = 0f;
            while (ficha.BuscandoDireccion && espera < 8f) { yield return new WaitForSeconds(0.25f); espera += 0.25f; }
            Debug.Log($"PriceMap: dirección del punto tras {espera:F2} s: título \"{ficha.Titulo.text}\"; debajo \"{ficha.Direccion.text}\"" +
                      (ficha.BuscandoDireccion ? " (Photon no ha contestado: se quedan las coordenadas)" : ""));
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            ComprobarCentrado("El punto libre", calleAncha);
            var chincheta = pantalla.Chincheta;
            Debug.Log($"PriceMap: chincheta visible {chincheta?.Visible ?? false} en {chincheta?.Posicion} dp; gota {chincheta?.Gota.worldBound}");
            if (chincheta == null || !chincheta.Visible) Debug.LogError("PriceMap: con la ficha del punto abierta no se ve la chincheta.");
            SolapesFicha("punto libre");
            yield return Capturar("punto");
            yield return new WaitForSeconds(1f);
            pantalla.Atras();
            yield return null;
            Debug.Log($"PriceMap: tras el botón atrás, ficha abierta {pantalla.FichaAbierta}; chincheta visible {chincheta?.Visible ?? false}");
            if (pantalla.FichaAbierta || (chincheta != null && chincheta.Visible)) Debug.LogError("PriceMap: el botón atrás no ha cerrado el punto libre.");
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// «Cómo llegar» (parte 5b), capturas "como-llegar", "como-llegar-oscuro" y "como-llegar-200": desde la ficha de
        /// Clínica Areas, Ir abre la hoja con tres rutas. Comprueba que las tres caben enteras entre el borde de arriba y la
        /// hoja, sus etiquetas y sus tarjetas, que no se ven la píldora, la cápsula ni la ficha, y que tocar la línea de la
        /// segunda la elige sin empezar (la oscura). Con la fuente al 200 %, que la lista se desplaza. Después, «Iniciar»:
        /// primero la cámara y luego las tarjetas.
        /// </summary>
        IEnumerator ComoLlegar()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.ComoLlegar == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar «Cómo llegar»."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            var fuenteAntes = EscalaFuente.Forzada;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 23, 22, 47, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarOpciones();
                yield return new WaitForSeconds(2f); // teselas del encuadre
                yield return new WaitForEndOfFrame();
                ComprobarComoLlegar("claro", 0);
                yield return Capturar("como-llegar");
                yield return new WaitForSeconds(1f);

                // Tocar la línea de la segunda (por el norte) la elige
                pantalla.TocarMapa(mapa.Proyectar(CalleCocheNorte[19]), pantalla.EscalaDp);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarComoLlegar("oscuro", 1);
                yield return Capturar("como-llegar-oscuro");
                yield return new WaitForSeconds(1f);
                tema.Alternar();

                // Texto del sistema al 200 %
                EscalaFuente.Forzada = () => 2f;
                EscalaFuente.Aplicar(pantalla.ComoLlegar, 2f);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                var lista = pantalla.ComoLlegar.Lista;
                Debug.Log($"PriceMap: cómo llegar al 200 %: hoja {pantalla.ComoLlegar.worldBound}; lista {lista.contentContainer.layout.height:F0} dp en {lista.contentViewport.layout.height:F0}");
                if (lista.contentContainer.layout.height <= lista.contentViewport.layout.height) Debug.LogError("PriceMap: con el texto al 200 % la lista no se desplaza.");
                yield return Capturar("como-llegar-200");
                yield return new WaitForSeconds(1f);
                EscalaFuente.Forzada = fuenteAntes;
                EscalaFuente.Aplicar(pantalla.ComoLlegar, EscalaFuente.Sistema);
                yield return null;

                // «Iniciar» de la segunda: primero la cámara, después las tarjetas
                pantalla.ComoLlegar.Tarjetas[1].PulsarIniciar();
                yield return null;
                if (!pantalla.AcercandoCamara || pantalla.TarjetasRutaVisibles || pantalla.Navegacion.Activa)
                    Debug.LogError("PriceMap: tras «Iniciar» la cámara no va primero al cursor.");
                yield return EsperarTarjetas();
                Debug.Log($"PriceMap: tras «Iniciar»: navegando {pantalla.Navegando}; cámara a {camara.distancia:F0} m, inclinada {camara.inclinacion:F0}°; {pantalla.RutaDibujada?.Puntos.Count ?? 0} puntos");
                if (!pantalla.Navegando || pantalla.RutaDibujada.Puntos.Count != CalleCocheNorte.Length) Debug.LogError("PriceMap: «Iniciar» no ha empezado la segunda ruta.");
                if (camara.distancia > ParametrosNegocio.CamaraSeguirDistanciaCoche * 1.2f) Debug.LogError("PriceMap: las tarjetas han salido antes de llegar la cámara.");
            }
            finally
            {
                EscalaFuente.Forzada = fuenteAntes;
                if (pantalla.EligiendoRuta) pantalla.CerrarFicha();
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>La hoja con las tres rutas, la elegida resaltada, y todas encuadradas encima; Debug.LogError si no.</summary>
        void ComprobarComoLlegar(string caso, int elegida)
        {
            var hoja = pantalla.ComoLlegar;
            float escala = pantalla.EscalaDp;
            Debug.Log($"PriceMap: cómo llegar ({caso}): hoja {hoja.worldBound}; {hoja.Titulo.text} {hoja.Destino.text}; coche \"{hoja.Coche.Tiempo.text}\", a pie \"{hoja.APie.Tiempo.text}\"; " +
                      string.Join(" / ", hoja.Tarjetas.Where(t => t.Visible).Select(t => $"{t.Minutos.text} · {t.Detalle.text}{(t.Elegida ? " (elegida)" : "")} {t.worldBound}")) +
                      $"; TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (!pantalla.EligiendoRuta || hoja.Rutas != 3) { Debug.LogError($"PriceMap: «Cómo llegar» ({caso}) no enseña tres rutas."); return; }
            if (hoja.Elegida != elegida || !hoja.Tarjetas[elegida].Elegida) Debug.LogError($"PriceMap: la elegida ({caso}) es la {hoja.Elegida + 1} y no la {elegida + 1}.");
            if (pantalla.Navegacion.Activa) Debug.LogError($"PriceMap: «Cómo llegar» ({caso}) ha empezado la navegación.");
            float suelo = hoja.worldBound.yMin / escala;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var r in pantalla.OpcionesRuta)
                foreach (var c in r.Puntos)
                {
                    var p = mapa.Proyectar(c);
                    x0 = Mathf.Min(x0, p.X); y0 = Mathf.Min(y0, p.Y); x1 = Mathf.Max(x1, p.X); y1 = Mathf.Max(y1, p.Y);
                }
            Debug.Log($"PriceMap: cómo llegar ({caso}): rutas en x {x0:F0}–{x1:F0}, y {y0:F0}–{y1:F0} px; hoja desde y {suelo:F0} (pantalla {Screen.width}×{Screen.height})");
            if (y0 < 0f || y1 > suelo || x0 < 0f || x1 > Screen.width) Debug.LogError($"PriceMap: las rutas ({caso}) no caben enteras encima de la hoja.");
            foreach (var e in pantalla.MinutosRuta.Etiquetas)
                if (!e.Visible || e.Texto.worldBound.width <= 0f || e.Texto.worldBound.yMax > hoja.worldBound.yMin)
                    Debug.LogError($"PriceMap: la etiqueta \"{e.Texto.text}\" ({caso}) no se ve encima de la hoja ({e.Texto.worldBound}).");
            foreach (var t in hoja.Tarjetas)
                if (t.Iniciar.worldBound.height < 47.5f) Debug.LogError($"PriceMap: «Iniciar» ({caso}) mide {t.Iniciar.worldBound}.");
            if (hoja.Tarjetas[2].worldBound.yMax > Screen.height * escala) Debug.LogError($"PriceMap: la tercera ruta ({caso}) no cabe en la hoja.");
            if (pantalla.Pildora != null && pantalla.Pildora.parent.resolvedStyle.display != DisplayStyle.None) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la píldora.");
            if (pantalla.Buscador.Visible) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la cápsula.");
            if (pantalla.Ficha.resolvedStyle.display != DisplayStyle.None) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la ficha.");
        }

        /// <summary>
        /// Historia 2.6 (parte 2a), capturas "ruta" (claro, coche) y "ruta-oscuro" (a pie): desde la ficha de Clínica
        /// Areas, Ir e Iniciar dibujan la ruta por las calles (RutasFalsas) y enseñan las dos tarjetas, con la cámara en el
        /// usuario. Comprueba que no se ven la píldora, el botón de tema ni la cápsula, y que el botón de ubicación queda
        /// encima de la tarjeta de abajo. La segunda reabre la ficha desde la
        /// tarjeta, elige "A pie" e Ir. Al acabar, atrás no quita la ruta y «Finalizar ruta» sí; deja el tema y la preferencia como estaban.
        /// </summary>
        IEnumerator Ruta()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Rutas == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la ruta."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarRuta("coche");
                yield return Capturar("ruta");
                yield return new WaitForSeconds(1f);

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                pantalla.ReabrirFichaRuta();
                yield return new WaitForSeconds(1f);
                if (!pantalla.FichaAbierta) Debug.LogError("PriceMap: reabrir la ficha desde la ruta no ha funcionado.");
                pantalla.Ficha.Acciones.Tocar(ModoViaje.APie);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarRuta("a pie");
                yield return Capturar("ruta-oscuro");
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                if (!pantalla.RutaActiva || !pantalla.TarjetasRutaVisibles) Debug.LogError("PriceMap: el botón atrás ha quitado la ruta.");
                pantalla.QuitarRuta();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta», ruta activa {pantalla.RutaActiva}; cápsula visible {pantalla.Buscador.Visible}");
                if (pantalla.RutaActiva || !pantalla.Buscador.Visible) Debug.LogError("PriceMap: «Finalizar ruta» no ha quitado la ruta.");
            }
            finally
            {
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.6 (parte 2b), capturas "ruta-aproximada" (claro, coche) y "ruta-aproximada-oscuro" (a pie): las
        /// rutas falsas fallan como sin conexión y la ruta sale de las calles de las teselas ya guardadas
        /// (RutasCallesGuardadas). Comprueba que es aproximada, que va por las calles (más de dos puntos), que las
        /// tarjetas llevan "≈", que el toast se ve bajo la tarjeta de arriba y lo que dice TalkBack. Vacía antes la
        /// caché (si no, saldría la ruta de la captura anterior) y al acabar devuelve la conexión, el tema y la preferencia.
        /// </summary>
        IEnumerator RutaAproximada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Rutas == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la ruta aproximada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            sinConexion = true;
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(2f);
                var fila = pantalla.Ficha.Acciones;
                Debug.Log($"PriceMap: ficha sin conexión: coche \"{fila.Coche.Tiempo.text}\" ({fila.Anuncio(ModoViaje.Coche)}), a pie \"{fila.APie.Tiempo.text}\" ({fila.Anuncio(ModoViaje.APie)})");
                if (!fila.Coche.Aproximados || !fila.APie.Aproximados) Debug.LogError("PriceMap: sin conexión la ficha no da los minutos aproximados.");
                fila.PulsarIr();
                yield return EsperarRuta();
                ComprobarRuta("aproximada, coche");
                ComprobarAproximada("coche", anuncios);
                yield return Capturar("ruta-aproximada");
                yield return new WaitForSeconds(3.5f); // se va el toast

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                pantalla.ReabrirFichaRuta();
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.APie);
                anuncios.Clear();
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                ComprobarRuta("aproximada, a pie");
                ComprobarAproximada("a pie", anuncios);
                yield return Capturar("ruta-aproximada-oscuro");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                sinConexion = false;
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.7 (parte 1), captura "navegacion" (claro, coche): Ir a Clínica Areas desde la Plaza del Cabildo y la
        /// ubicación falsa pasa a la mitad de Calle Regina (entre sus puntos 3 y 4, 4 m a un lado). Comprueba que la línea
        /// empieza en la posición (el punto proyectado), que la tarjeta de arriba da la maniobra siguiente (Calle Santa
        /// Ana) con su distancia ("En … m"), que el botón dice "Finalizar ruta" y que bajan los minutos. Al acabar,
        /// se termina la ruta y la ubicación vuelve al Cabildo.
        /// </summary>
        IEnumerator Navegacion()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null) { Debug.LogError("PriceMap: no se puede capturar la navegación."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                int minutosAntes = nav.Estado.MinutosRestantes;
                // A la mitad de Calle Regina, 4 m al sureste de la línea (que va hacia el noreste)
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var estado = nav.Estado;
                var arriba = pantalla.TarjetaManiobra;
                var abajo = pantalla.TarjetaRuta;
                var linea = nav.Regla.PuntosRestantes(estado);
                Debug.Log($"PriceMap: navegación: posición {mitad}; proyectado {estado.Proyectado} a {estado.DistanciaRuta:F1} m de la ruta; " +
                          $"línea desde {linea[0]} ({linea.Count} puntos); arriba \"{arriba.Distancia.text}\" \"{arriba.Principal.text}\" / \"{arriba.Siguiente.text}\"; " +
                          $"abajo \"{abajo.Llegada.text} · {abajo.Minutos.text} min · {abajo.Distancia.text} {abajo.RotuloDistancia.text}\" ({minutosAntes} min al empezar); " +
                          $"TalkBack \"{arriba.AnuncioConDistancia}\"; X \"{pantalla.Accesibilidad.Recorrido().FirstOrDefault(e => e == Textos.T(ClavesTexto.RutaFinalizar)) ?? "-"}\"");
                if (linea[0].DistanciaMetros(estado.Proyectado) > 0.5 || estado.DistanciaRuta > 10)
                    Debug.LogError("PriceMap: la línea de la navegación no empieza en la posición.");
                if (!arriba.Principal.text.Contains("Santa Ana")) Debug.LogError("PriceMap: la tarjeta de arriba no da la maniobra siguiente (Calle Santa Ana).");
                if (!arriba.Distancia.text.StartsWith("En ")) Debug.LogError("PriceMap: la tarjeta de arriba no da la distancia a la maniobra.");
                if (!pantalla.Navegando) Debug.LogError("PriceMap: la pantalla no está navegando.");
                yield return Capturar("navegacion");
                yield return new WaitForSeconds(1f);
                pantalla.QuitarRuta();
                yield return null;
                if (nav.Activa || pantalla.RutaActiva) Debug.LogError("PriceMap: «Finalizar ruta» no ha terminado la ruta.");
            }
            finally
            {
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Hoja de la ruta que solo informa (22/11/2026), capturas "ruta-desplegada" (claro) y "ruta-desplegada-oscuro":
        /// navegando a Clínica Areas en coche, tocar la hoja la despliega (no abre la ficha ni quita la ruta) con la fila
        /// del destino y "Finalizar ruta". Comprueba que la hoja crece y el botón de ubicación sigue encima, que la ruta
        /// sigue y lo que dice TalkBack. Al acabar, atrás la pliega (la ruta sigue) y "Finalizar ruta" la termina.
        /// </summary>
        IEnumerator RutaDesplegada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Navegacion == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la hoja desplegada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                var hoja = pantalla.TarjetaRuta;
                float altoPlegada = hoja.worldBound.height;
                hoja.Tocar();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarHojaDesplegada("claro", altoPlegada);
                yield return Capturar("ruta-desplegada");
                yield return new WaitForSeconds(1f);

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarHojaDesplegada("oscuro", altoPlegada);
                yield return Capturar("ruta-desplegada-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                if (hoja.Desplegada || !pantalla.RutaActiva) Debug.LogError("PriceMap: atrás con la hoja desplegada no la ha plegado (o ha quitado la ruta).");
                hoja.Desplegar();
                yield return null;
                hoja.PulsarFinalizar();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta», ruta activa {pantalla.RutaActiva}; navegando {pantalla.Navegacion.Activa}; cápsula visible {pantalla.Buscador.Visible}");
                if (pantalla.RutaActiva || pantalla.Navegacion.Activa || !pantalla.Buscador.Visible) Debug.LogError("PriceMap: «Finalizar ruta» no ha terminado la ruta.");
            }
            finally
            {
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>La hoja está desplegada con el destino y "Finalizar ruta", más alta, y la ruta sigue; Debug.LogError si no.</summary>
        void ComprobarHojaDesplegada(string caso, float altoPlegada)
        {
            var hoja = pantalla.TarjetaRuta;
            var recorrido = pantalla.Accesibilidad.Recorrido();
            var ubic = pantalla.BotonUbicacion?.worldBound;
            Debug.Log($"PriceMap: hoja desplegada ({caso}): {hoja.worldBound} (plegada {altoPlegada:F0} de alto); destino \"{hoja.DestinoNombre.text}\" / " +
                      $"\"{hoja.DestinoDetalle.text}\" {hoja.Destino.worldBound}; botón \"{hoja.TextoFinalizar.text}\" {hoja.Finalizar.worldBound}; " +
                      $"ubicación {ubic}; TalkBack: {string.Join(" | ", recorrido)}");
            if (!hoja.Desplegada || hoja.Finalizar.resolvedStyle.display == DisplayStyle.None) Debug.LogError($"PriceMap: tocar la hoja ({caso}) no la ha desplegado.");
            if (pantalla.FichaAbierta) Debug.LogError($"PriceMap: tocar la hoja ({caso}) ha abierto la ficha.");
            if (!pantalla.RutaActiva || !pantalla.Navegando) Debug.LogError($"PriceMap: tocar la hoja ({caso}) ha quitado la ruta.");
            if (hoja.worldBound.height <= altoPlegada + 40f) Debug.LogError($"PriceMap: la hoja desplegada ({caso}) no ha crecido.");
            if (hoja.TextoFinalizar.text != Textos.T(ClavesTexto.RutaFinalizar)) Debug.LogError($"PriceMap: el botón ({caso}) no dice «Finalizar ruta».");
            if (Mathf.Abs(hoja.Finalizar.worldBound.height - 52f) > 1f) Debug.LogError($"PriceMap: el botón ({caso}) no mide 52 dp de alto.");
            if (ubic.HasValue && ubic.Value.yMax > hoja.worldBound.yMin) Debug.LogError($"PriceMap: el botón de ubicación ({caso}) queda debajo de la hoja desplegada.");
            if (!recorrido.Contains(Textos.T(ClavesTexto.RutaFinalizar))) Debug.LogError($"PriceMap: TalkBack ({caso}) no tiene «Finalizar ruta».");
        }

        /// <summary>
        /// Historia 2.7 (parte 2b), capturas "navegacion-sigue" (claro y oscuro) y "volver-centrar": Ir a Clínica Areas en
        /// coche y la ubicación falsa a la mitad de Calle Regina (4 m a un lado); pasada la transición, la
        /// cámara sigue: inclinada 45°, a 350 m, con el rumbo de la marcha arriba y el punto sobre la línea en el tercio de
        /// abajo. Después, un gesto mueve el mapa y el botón de ubicación pasa al icono de recentrar ("Volver a centrar").
        /// </summary>
        IEnumerator NavegacionSigue()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar la cámara que sigue."); yield break; }
            // La captura "navegacion" pudo terminar con la cámara ya empezando a inclinarse: la vista de siempre
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo)
                    Debug.LogError($"PriceMap: al iniciar la cámara debería seguir ({pantalla.EstadoCamara}).");
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                var estado = nav.Estado;
                var visto = pantalla.PosicionMostrada;
                var enPantalla = visto.HasValue ? mapa.Proyectar(visto.Value) : PuntoPantalla.Ninguno;
                var objetivo = pantalla.PuntoSeguir();
                Debug.Log($"PriceMap: cámara que sigue: {pantalla.EstadoCamara}; inclinación {camara.inclinacion:F1}°, distancia {camara.distancia:F0} m, " +
                          $"giro {camara.giro:F0}° (rumbo {pantalla.RumboCamara:F0}°); punto {visto} (proyectado {estado.Proyectado}, a {estado.DistanciaRuta:F1} m) " +
                          $"en ({enPantalla.X:F0}, {enPantalla.Y:F0}) px, objetivo ({objetivo.X:F0}, {objetivo.Y:F0}); botón \"{Textos.T(pantalla.ClaveBotonUbicacion())}\"");
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo) Debug.LogError("PriceMap: la cámara no sigue.");
                if (Mathf.Abs(camara.inclinacion - ParametrosNegocio.CamaraSeguirInclinacion) > 1f) Debug.LogError("PriceMap: la cámara no está inclinada 45°.");
                if (Mathf.Abs(camara.distancia - ParametrosNegocio.CamaraSeguirDistanciaCoche) > 5f) Debug.LogError("PriceMap: la cámara no está a 350 m.");
                if (!visto.HasValue || visto.Value.DistanciaMetros(estado.Proyectado) > 0.5) Debug.LogError("PriceMap: en coche el punto no va sobre la línea.");
                if (Vector2.Distance(new Vector2(enPantalla.X, enPantalla.Y), new Vector2(objetivo.X, objetivo.Y)) > 10f)
                    Debug.LogError("PriceMap: la posición no está en el tercio de abajo de la zona libre.");
                yield return Capturar("navegacion-sigue");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("navegacion-sigue-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // El usuario mueve el mapa: la cámara se suelta y el botón pasa a "Volver a centrar"
                camara.SimularGesto();
                camara.pivote += new Vector3(120f, 0f, 160f);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var boton = pantalla.BotonUbicacion;
                Debug.Log($"PriceMap: tras mover el mapa: {pantalla.EstadoCamara}; icono {boton?.Icono}; botón \"{Textos.T(pantalla.ClaveBotonUbicacion())}\"");
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Suelto || boton == null || boton.Icono != UI.Icono.Recentrar)
                    Debug.LogError("PriceMap: tras mover el mapa el botón de ubicación no es «Volver a centrar».");
                yield return Capturar("volver-centrar");
                pantalla.TocarUbicacion();
                yield return null;
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo || boton.Icono != UI.Icono.Navegar)
                    Debug.LogError("PriceMap: «Volver a centrar» no vuelve a seguir.");
                pantalla.QuitarRuta();
                yield return null;
                if (nav.Activa || pantalla.EstadoCamara != UI.EstadoSeguimiento.Apagado || boton.Icono != UI.Icono.Navegar)
                    Debug.LogError("PriceMap: al terminar la ruta la cámara y el botón no vuelven a lo de siempre.");
            }
            finally
            {
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            // La cámara se queda inclinada donde estaba al terminar: vuelve a la vista de siempre para lo que sigue
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.7 (parte 2c), capturas "navegacion-flecha" (claro y oscuro) y "sin-senal": Ir a Clínica Areas en
        /// coche, la ubicación falsa a la mitad de Calle Regina y la cámara siguiendo: la posición es la flecha hacia arriba,
        /// sin cono. Después la ubicación deja de dar lecturas: a los 10 s el disco se atenúa, sale la pastilla "Buscando
        /// señal GPS" bajo la tarjeta de arriba y TalkBack lo anuncia; al volver las lecturas se va con "Señal GPS
        /// recuperada". Al terminar la ruta vuelve el círculo.
        /// </summary>
        IEnumerator NavegacionFlecha()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            var marcador = pantalla?.MarcadorPosicion;
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null || camara == null || marcador == null)
            { Debug.LogError("PriceMap: no se puede capturar la flecha."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: flecha: visible {marcador.FlechaVisible}, ángulo {marcador.AnguloFlecha:F1}° (rumbo {pantalla.RumboCamara:F0}°, giro {mapa.Giro:F0}°), " +
                          $"cono {marcador.ConoVisible}, círculo {marcador.Punto.resolvedStyle.display}, atenuada {marcador.Atenuado}");
                if (!marcador.FlechaVisible || marcador.ConoVisible) Debug.LogError("PriceMap: en coche la posición no es la flecha sin cono.");
                if (Mathf.Abs(Mathf.DeltaAngle(marcador.AnguloFlecha, 0f)) > 3f) Debug.LogError("PriceMap: con la cámara siguiendo, la flecha no apunta hacia arriba.");
                if (pantalla.PastillaSenal.Visible) Debug.LogError("PriceMap: con lecturas del GPS ha salido «Buscando señal GPS».");
                yield return Capturar("navegacion-flecha");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("navegacion-flecha-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Sin lecturas del GPS: a los 10 s, atenuada y la pastilla
                anuncios.Clear();
                ubicacionCaptura.SinSenal = true;
                yield return new WaitForSeconds((float)ParametrosNegocio.NavegacionSinSenalSegundos + 1.5f);
                yield return new WaitForEndOfFrame();
                var pastilla = pantalla.PastillaSenal;
                Debug.Log($"PriceMap: sin señal: {nav.SinSenal}; pastilla \"{pastilla.Texto.text}\" visible {pastilla.Visible} en {pastilla.Texto.worldBound} " +
                          $"(tarjeta de arriba {pantalla.TarjetaManiobra.worldBound}); atenuada {marcador.Atenuado} (disco {marcador.Disco.resolvedStyle.opacity:F2}, flecha {marcador.Flecha.resolvedStyle.opacity:F2}, marcador {marcador.resolvedStyle.opacity:F2}); " +
                          $"anuncios: {string.Join(" | ", anuncios)}");
                if (!nav.SinSenal || !pastilla.Visible || pastilla.Texto.text != Textos.T(ClavesTexto.SenalBuscando))
                    Debug.LogError("PriceMap: sin lecturas del GPS no ha salido «Buscando señal GPS».");
                if (!marcador.Atenuado || !marcador.FlechaVisible || Mathf.Abs(marcador.Disco.resolvedStyle.opacity - MarcadorPosicion.OpacidadDiscoSinSenal) > 0.01f
                    || marcador.resolvedStyle.opacity < 1f || marcador.Flecha.resolvedStyle.opacity < 1f)
                    Debug.LogError("PriceMap: sin señal no está atenuado solo el disco de la flecha.");
                if (pastilla.Texto.worldBound.yMin < pantalla.TarjetaManiobra.worldBound.yMax)
                    Debug.LogError("PriceMap: la pastilla no está bajo la tarjeta de arriba.");
                if (!anuncios.Contains(Textos.T(ClavesTexto.SenalBuscando))) Debug.LogError("PriceMap: TalkBack no anuncia «Buscando señal GPS».");
                yield return Capturar("sin-senal");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                if (!pastilla.Visible || !marcador.Atenuado) Debug.LogError("PriceMap: en oscuro no se ve la pastilla o el disco no está atenuado.");
                yield return Capturar("sin-senal-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Vuelven las lecturas
                ubicacionCaptura.SinSenal = false;
                yield return null;
                yield return null;
                if (nav.SinSenal || pastilla.Visible || marcador.Atenuado || !anuncios.Contains(Textos.T(ClavesTexto.SenalRecuperada)))
                    Debug.LogError("PriceMap: al volver la señal no se ha ido la pastilla o no se ha anunciado «Señal GPS recuperada».");
                pantalla.QuitarRuta();
                yield return null;
                yield return null;
                if (nav.Activa || marcador.FlechaVisible || marcador.Atenuado) Debug.LogError("PriceMap: al terminar la ruta no vuelve el círculo.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                ubicacionCaptura.SinSenal = false;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.8, capturas "voz" y "voz-oscuro": Ir a Clínica Areas en coche y, navegando, tocar el botón de voz de la
        /// columna (encima de "Volver a centrar"): la fila de cristal con los tres modos sale a su derecha, con el elegido
        /// en el acento. Elegir "Solo las importantes" la cierra, cambia el icono del botón y lo anuncia; se deja el modo
        /// como estaba. Al terminar la ruta el botón de voz se va.
        /// </summary>
        IEnumerator NavegacionVoz()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.Voz == null || pantalla.BotonVoz == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar el botón de voz."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var vozGuardada = preferencias.Leer(ServicioVoz.ClavePreferencia);
            var modoAntes = pantalla.Voz.Modo;
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.Voz.Elegir(ModoVoz.Todo);
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                if (!pantalla.Navegacion.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                ubicacionCaptura.Mover(new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025));
                yield return new WaitForSeconds(3.5f); // la transición
                if (!pantalla.BotonVozVisible) Debug.LogError("PriceMap: navegando no se ve el botón de voz.");
                pantalla.BotonVoz.Pulsar();
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                var fila = pantalla.FilaVoz;
                var boton = pantalla.BotonVoz;
                var ubicacionBoton = pantalla.BotonUbicacion;
                Debug.Log($"PriceMap: voz: botón {boton.worldBound} (icono {boton.Icono}), ubicación {ubicacionBoton?.worldBound}, fila abierta {fila.Abierta} en {fila.worldBound}, " +
                          $"elegido {fila.Elegido}");
                if (!fila.Abierta || fila.resolvedStyle.display == DisplayStyle.None) Debug.LogError("PriceMap: al tocar el botón de voz no se abre la fila.");
                if (ubicacionBoton != null && boton.worldBound.yMax > ubicacionBoton.worldBound.yMin + 1f)
                    Debug.LogError("PriceMap: el botón de voz no está encima del de ubicación.");
                if (fila.worldBound.xMin < boton.worldBound.xMax) Debug.LogError("PriceMap: la fila de la voz no sale a la derecha del botón.");
                foreach (var m in UI.FilaVoz.Modos)
                {
                    var o = fila.Opcion(m).worldBound;
                    if (o.width < 47.5f || o.height < 47.5f) Debug.LogError($"PriceMap: el icono {m} de la fila mide {o.width:F1}×{o.height:F1} dp.");
                }
                yield return Capturar("voz");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("voz-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                anuncios.Clear();
                fila.Opcion(ModoVoz.Importante).Pulsar();
                yield return null;
                if (fila.Abierta || pantalla.Voz.Modo != ModoVoz.Importante || boton.Icono != UI.Icono.VozImportante
                    || !anuncios.Contains(Textos.T(ClavesTexto.VozImportante)))
                    Debug.LogError("PriceMap: elegir «Solo las importantes» no cierra la fila, no cambia el icono o no se anuncia.");
                pantalla.QuitarRuta();
                yield return null;
                if (pantalla.BotonVozVisible) Debug.LogError("PriceMap: al terminar la ruta sigue el botón de voz.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                pantalla.Voz.Elegir(modoAntes);
                if (vozGuardada == null) preferencias.Borrar(ServicioVoz.ClavePreferencia);
                else preferencias.Guardar(ServicioVoz.ClavePreferencia, vozGuardada);
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.9, capturas "llegada" (claro) y "llegada-oscuro": Ir a Clínica Areas en coche y la ubicación falsa por
        /// la última calle hasta menos de 30 m: en el sitio de la tarjeta de arriba, "Has llegado" con la marca y el destino;
        /// abajo, solo "Finalizar ruta" y el aviso del cierre; sin línea ni botón de voz y con la cámara siguiendo. Atrás no
        /// la termina y "Finalizar ruta" sí, con motivo Llegada. También mide la tarjeta y la hoja con la fuente al 200 %.
        /// </summary>
        IEnumerator Llegada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.HojaLlegada == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar la llegada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            var motivos = new List<MotivoFinRuta>();
            void AnotarMotivo(MotivoFinRuta m) => motivos.Add(m);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            pantalla.Navegacion.RutaTerminada += AnotarMotivo;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[12];
                var b = CalleCoche[13];
                Coordenada Entre(double t) => new Coordenada(a.Latitud + (b.Latitud - a.Latitud) * t, a.Longitud + (b.Longitud - a.Longitud) * t);
                ubicacionCaptura.Mover(Entre(0.1));
                yield return new WaitForSeconds(2.5f);
                if (nav.Llegado) Debug.LogError("PriceMap: a más de 30 m ya ha llegado.");
                anuncios.Clear();
                ubicacionCaptura.Mover(Entre(0.6));
                yield return new WaitForSeconds(3f); // la transición de la cámara
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("claro", anuncios);
                yield return Capturar("llegada");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("oscuro", null);
                yield return Capturar("llegada-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Fuente al 200 %: nada se corta
                EscalaFuente.Forzada = () => 2f;
                EscalaFuente.Aplicar(pantalla.HojaLlegada, 2f);
                EscalaFuente.Aplicar(pantalla.TarjetaLlegada, 2f);
                yield return null;
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("200 %", null);
                EscalaFuente.Forzada = null;
                EscalaFuente.Aplicar(pantalla.HojaLlegada, EscalaFuente.Sistema);
                EscalaFuente.Aplicar(pantalla.TarjetaLlegada, EscalaFuente.Sistema);
                yield return null;

                pantalla.Atras();
                yield return null;
                if (!pantalla.LlegadaVisible) Debug.LogError("PriceMap: atrás ha quitado «Has llegado».");
                pantalla.HojaLlegada.PulsarFinalizar();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta» en el destino: motivos {string.Join(", ", motivos)}; ruta activa {pantalla.RutaActiva}; cápsula visible {pantalla.Buscador.Visible}");
                if (nav.Activa || pantalla.RutaActiva || !pantalla.Buscador.Visible || motivos.LastOrDefault() != MotivoFinRuta.Llegada)
                    Debug.LogError("PriceMap: «Finalizar ruta» en el destino no ha terminado la ruta con motivo Llegada.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                pantalla.Navegacion.RutaTerminada -= AnotarMotivo;
                EscalaFuente.Forzada = null;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>"Has llegado" a la vista en su sitio, con sus textos enteros y sin las tarjetas de navegar; Debug.LogError si no.</summary>
        void ComprobarLlegada(string caso, List<string> anuncios)
        {
            var arriba = pantalla.TarjetaLlegada;
            var hoja = pantalla.HojaLlegada;
            var ubic = pantalla.BotonUbicacion?.worldBound;
            Debug.Log($"PriceMap: llegada ({caso}): \"{arriba.Titulo.text}\" / \"{arriba.Destino.text}\" {arriba.worldBound} (marca {arriba.Marca.worldBound}); " +
                      $"hoja {hoja.worldBound}: \"{hoja.TextoFinalizar.text}\" {hoja.Finalizar.worldBound}, \"{hoja.Aviso.text}\" {hoja.Aviso.worldBound}; " +
                      $"ubicación {ubic}; cámara {pantalla.EstadoCamara}; TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}" +
                      (anuncios != null ? $"; anuncios: {string.Join(" | ", anuncios)}" : ""));
            if (!pantalla.LlegadaVisible || arriba.resolvedStyle.display == DisplayStyle.None || hoja.resolvedStyle.display == DisplayStyle.None)
            { Debug.LogError($"PriceMap: no se ve «Has llegado» ({caso})."); return; }
            if (pantalla.TarjetaManiobra.resolvedStyle.display != DisplayStyle.None || pantalla.TarjetaRuta.resolvedStyle.display != DisplayStyle.None)
                Debug.LogError($"PriceMap: con «Has llegado» ({caso}) siguen las tarjetas de navegar.");
            if (pantalla.BotonVozVisible) Debug.LogError($"PriceMap: con «Has llegado» ({caso}) sigue el botón de voz.");
            if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo) Debug.LogError($"PriceMap: al llegar ({caso}) la cámara ha dejado de seguir.");
            if (hoja.Finalizar.worldBound.height < 51.5f) Debug.LogError($"PriceMap: «Finalizar ruta» ({caso}) mide menos de 52 dp de alto.");
            if (ubic.HasValue && ubic.Value.yMax > hoja.worldBound.yMin) Debug.LogError($"PriceMap: el botón de ubicación ({caso}) queda debajo de la hoja.");
            foreach (var (texto, contenedor) in new[] { (arriba.Titulo, (VisualElement)arriba), (arriba.Destino, arriba), (hoja.TextoFinalizar, hoja.Finalizar), (hoja.Aviso, hoja) })
            {
                var t = texto.worldBound;
                var c = contenedor.worldBound;
                if (t.xMin < c.xMin - 0.5f || t.xMax > c.xMax + 0.5f || t.yMin < c.yMin - 0.5f || t.yMax > c.yMax + 0.5f)
                    Debug.LogError($"PriceMap: «{texto.text}» ({caso}) se sale de su sitio: {t} en {c}.");
            }
            if (anuncios != null && anuncios.Count(x => x == Textos.T(ClavesTexto.LlegadaAnuncio, arriba.Destino.text)) != 1)
                Debug.LogError("PriceMap: TalkBack no anuncia la llegada una vez.");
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

        /// <summary>
        /// Historia 1.8 (parte 2), captura "variantes": un lugar sintético (los datos reales no tienen variantes) con
        /// una franja que incluye la hora actual, días laborables y "con bono", abierto con PantallaMapa.AbrirFicha.
        /// Comprueba que la franja va destacada con "Ahora" y el centrado sobre la hoja.
        /// </summary>
        IEnumerator Variantes()
        {
            if (pantalla == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha para las variantes."); yield break; }
            // La franja empieza una hora antes: el "ahora" del Arranque es de hace unos segundos
            int hora = DateTime.Now.Hour;
            var franja = CondicionVariante.Horario(TimeSpan.FromHours((hora + 23) % 24), TimeSpan.FromHours((hora + 2) % 24));
            var web = new Func<ValorPrecio, FuentesPrecio>(v =>
                new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(v, "https://ejemplo.es/tarifas", DateTime.UtcNow.Date)));
            var variantes = new[]
            {
                new Variante("pista@franja", franja, web(ValorPrecio.Fijo(2400))),
                new Variante("pista@laborables", CondicionVariante.EnDias(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                    DayOfWeek.Thursday, DayOfWeek.Friday), web(ValorPrecio.Fijo(1800))),
                new Variante("pista@con-bono", CondicionVariante.DeCliente("con-bono"), web(ValorPrecio.Desde(1500))),
            };
            var lugar = new Lugar("padel-captura", "Pádel de prueba", "Club de pádel", Plantilla.Ocio, PantallaMapa.VistaInicial,
                "Lugar sintético de la captura",
                conceptos: new[] { new Concepto("pista", "Pistas", "Pista de pádel", "hora", web(ValorPrecio.Fijo(2000)), variantes) });
            try
            {
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var fila = pantalla.Ficha.Filas.FirstOrDefault();
                if (fila == null) { Debug.LogError("PriceMap: la ficha sintética no tiene el concepto."); yield break; }
                foreach (var v in fila.Variantes)
                    Debug.Log($"PriceMap:   variante {v.Variante.Id}: {(v.Vigente ? "[" + v.Chip.text + "] " : "")}{v.Texto}");
                if (fila.Variantes.Count != 3) Debug.LogError($"PriceMap: se esperaban 3 variantes y hay {fila.Variantes.Count}.");
                var vigente = fila.Variantes.Where(v => v.Vigente).ToList();
                if (vigente.Count != 1 || vigente[0].Variante.Id != "pista@franja" || vigente[0].Chip == null)
                    Debug.LogError("PriceMap: la franja de la hora actual no va destacada con \"Ahora\".");
                ComprobarCentrado(lugar);
                SolapesFicha("variantes");
                yield return Capturar("variantes");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                pantalla.CerrarFicha();
            }
        }

        /// <summary>
        /// Historia 2.2 (parte 1), capturas "buscador" (tema claro) y "buscador-oscuro": la hoja del buscador a media
        /// altura con los chips de categorías y "Encuentra cerca". Antes comprueba la cápsula plegada (56 dp como
        /// mínimo, sin pisar la atribución ni los controles) y, a media altura, que la hoja está donde se dejó, que los
        /// 8 chips se ven dentro de ella y que no pisa la píldora ni la columna de controles. Al final, el botón atrás
        /// la pliega. Deja el tema y su preferencia como estaban.
        /// </summary>
        IEnumerator Buscador()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador que capturar."); yield break; }
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            var columna = raiz?.Q("columna-controles");
            var atribucion = raiz?.Q("atribucion");
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var capsula = buscador.worldBound;
                Debug.Log($"PriceMap: cápsula del buscador {capsula} ({buscador.AltoCapsula:F1} dp de alto); atribución {atribucion?.worldBound}; " +
                          $"campo \"{buscador.Campo.textEdition.placeholder}\"");
                if (capsula.height < HojaBuscador.AltoCapsulaMin - 0.5f) Debug.LogError($"PriceMap: la cápsula mide {capsula.height:F1} dp de alto (mínimo 56).");
                SinSolape("la cápsula", capsula, ("la atribución", atribucion), ("la columna de controles", columna), ("la píldora", pantalla.Pildora));

                buscador.Poner(0.5f);
                yield return new WaitForSeconds(1f); // la transición dura 0,32 s
                yield return new WaitForEndOfFrame();
                var hoja = buscador.worldBound;
                float esperado = buscador.Top;
                var viewport = buscador.Panel.contentViewport.worldBound;
                int chipsVisibles = buscador.Chips.Count(c => viewport.Contains(c.worldBound.center));
                Debug.Log($"PriceMap: hoja del buscador a media altura en {hoja} (top esperado {esperado:F1} dp, recorrido {buscador.Fisica.AltoUtil:F1} dp); " +
                          $"chips visibles {chipsVisibles} de {buscador.Chips.Count}; \"Encuentra cerca\" en {buscador.Cerca.worldBound}");
                if (Mathf.Abs(hoja.yMin - esperado) > 1f) Debug.LogError($"PriceMap: la hoja no está donde se dejó ({hoja.yMin:F1} dp y no {esperado:F1}).");
                if (chipsVisibles != HojaBuscador.Categorias.Length) Debug.LogError("PriceMap: a media altura no se ven los 8 chips de categorías.");
                if (!viewport.Contains(buscador.Cerca.worldBound.center)) Debug.LogError("PriceMap: a media altura no se ve \"Encuentra cerca\".");
                SinSolape("la hoja", hoja, ("la columna de controles", columna), ("la píldora", pantalla.Pildora));

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("buscador");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("buscador-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                Debug.Log($"PriceMap: tras el botón atrás, hoja del buscador en {buscador.Fraccion:F2}");
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha plegado la hoja del buscador.");
            }
            finally
            {
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Hoja con tres paradas, capturas "buscador-mitad" (tema claro) y "buscador-mitad-oscuro": se arrastra la hoja
        /// con el gesto real desde la cápsula hasta el 40 % y se suelta despacio; tiene que quedar en la parada de la
        /// mitad (fracción 0,5, a la mitad del recorrido). Después, un lanzamiento hacia arriba la abre completa y el
        /// botón atrás la cierra. Deja el tema y su preferencia como estaban.
        /// </summary>
        IEnumerator BuscadorMitad()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador que capturar."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                buscador.Plegar();
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();

                // Arrastre lento hasta el 40 % y soltar con el dedo parado (sin lanzamiento)
                float y0 = buscador.TopPlegada + 20f, recorrido = buscador.Fisica.AltoUtil;
                buscador.Bajar(new Vector2(buscador.worldBound.center.x, y0), 0.0);
                for (int i = 1; i <= 10; i++)
                    buscador.Mover(new Vector2(buscador.worldBound.center.x, y0 - recorrido * 0.04f * i), 50.0 * i);
                var suelta = buscador.Soltar(800.0);
                yield return new WaitForSeconds(1f); // la transición dura 0,32 s
                yield return new WaitForEndOfFrame();
                float esperado = buscador.TopPlegada - 0.5f * recorrido;
                var hoja = buscador.worldBound;
                Debug.Log($"PriceMap: hoja soltada al 40 %: parada {suelta.Destino}, fracción {buscador.Fraccion:F2}, " +
                          $"top {hoja.yMin:F1} dp (esperado {esperado:F1} dp, recorrido {recorrido:F1} dp)");
                if (suelta.Destino != DestinoHoja.Mitad || Mathf.Abs(buscador.Fraccion - FisicaHoja.FraccionMitad) > 0.001f)
                    Debug.LogError($"PriceMap: soltada al 40 % la hoja no está en la mitad ({suelta.Destino}, {buscador.Fraccion:F2}).");
                if (Mathf.Abs(hoja.yMin - esperado) > 1f)
                    Debug.LogError($"PriceMap: la hoja no está a la mitad del recorrido ({hoja.yMin:F1} dp y no {esperado:F1}).");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("buscador-mitad");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("buscador-mitad-oscuro");
                yield return new WaitForSeconds(1f);

                // Lanzamiento hacia arriba desde la mitad: completa
                float y1 = buscador.Top + 20f;
                buscador.Bajar(new Vector2(buscador.worldBound.center.x, y1), 0.0);
                buscador.Mover(new Vector2(buscador.worldBound.center.x, y1 - 30f), 20.0);
                buscador.Soltar(25.0);
                yield return null;
                Debug.Log($"PriceMap: tras lanzar hacia arriba desde la mitad, fracción {buscador.Fraccion:F2}");
                if (!buscador.AbiertaDelTodo) Debug.LogError("PriceMap: lanzada hacia arriba desde la mitad, la hoja no se ha abierto completa.");

                pantalla.Atras();
                yield return null;
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha cerrado la hoja del buscador.");
            }
            finally
            {
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Historia 2.3 (parte 1), capturas "busqueda" (tema claro) y "busqueda-oscuro": la hoja abierta del todo con
        /// "clinica" escrito y sus resultados. Comprueba que el primero es un lugar de la app con "Clínica", que no hay
        /// más de 20, que los chips no se ven y que la X sí; registra qué encuentra "mercadona" con las teselas
        /// cargadas. Al final, atrás pliega la hoja sin borrar el texto y la X lo vacía. Deja el tema como estaba.
        /// </summary>
        IEnumerator Busqueda()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador para la búsqueda."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(2f); // teselas de la vista inicial cargadas: sus puntos de interés
                if (pantalla.Busqueda == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el ServicioBusqueda."); yield break; }
                var mercadona = pantalla.Busqueda.Buscar("mercadona", pantalla.PuntoCercania());
                Debug.Log($"PriceMap: \"mercadona\" encuentra {mercadona.Count}: " +
                          string.Join("; ", mercadona.Take(5).Select(r => $"{r.Nombre} ({r.Tipo}, {r.Categoria}, {r.Metros:F0} m)")));

                buscador.Abrir();
                buscador.Campo.value = "clinica"; // como el teclado: pasa por el aviso de cambio del campo
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var filas = buscador.Filas;
                int filasAntes = filas.Count; // Filas es la lista viva: se guarda cuántas había
                Debug.Log($"PriceMap: \"clinica\" da {filas.Count} resultados: " +
                          string.Join("; ", filas.Take(6).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Precio?.text ?? "-"} | TalkBack \"{f.Anuncio}\"")));
                if (filas.Count == 0) Debug.LogError("PriceMap: \"clinica\" no encuentra nada.");
                else if (filas[0].Resultado.Tipo != TipoResultado.Lugar || !filas[0].Resultado.Nombre.StartsWith("Clínica"))
                    Debug.LogError($"PriceMap: el primer resultado de \"clinica\" es {filas[0].Resultado} y no un lugar \"Clínica …\".");
                if (filas.Count > ServicioBusqueda.MaximoResultados) Debug.LogError($"PriceMap: {filas.Count} resultados (máximo {ServicioBusqueda.MaximoResultados}).");
                if (buscador.FilaChips.resolvedStyle.display != DisplayStyle.None) Debug.LogError("PriceMap: con texto se siguen viendo los chips.");
                if (buscador.Borrar.resolvedStyle.display == DisplayStyle.None) Debug.LogError("PriceMap: con texto no se ve la X.");
                if (filas.Count > 0 && filas[0].worldBound.height < 55.5f) Debug.LogError($"PriceMap: la fila de resultado mide {filas[0].worldBound.height:F1} dp (mínimo 56).");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("busqueda-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha plegado la hoja con resultados.");
                if (buscador.Campo.value != "clinica" || buscador.Filas.Count != filasAntes)
                    Debug.LogError($"PriceMap: al plegar la hoja se ha perdido la búsqueda (\"{buscador.Campo.value}\", {buscador.Filas.Count} filas).");
                pantalla.BorrarBusqueda();
                yield return null;
                if (buscador.Campo.value != "" || buscador.MostrandoResultados) Debug.LogError("PriceMap: la X no ha vaciado la búsqueda.");

                yield return Direcciones(buscador);
                yield return CalleGuardada(buscador);
                yield return DireccionFicha(buscador);
                yield return Enlace(buscador);
                yield return Compartido(buscador);
            }
            finally
            {
                buscador.BorrarTexto();
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Historia 2.3 (parte 2), captura "busqueda-direccion" (tema claro): "calle ancha 10" escrito y, tras la
        /// espera y la respuesta de Photon, las direcciones debajo de los resultados locales. Sin red no es un error:
        /// solo se registra (y se comprueba que se ve el aviso de conexión).
        /// </summary>
        IEnumerator Direcciones(HojaBuscador buscador)
        {
            if (pantalla.Direcciones == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el BuscadorDirecciones."); yield break; }
            buscador.Abrir();
            buscador.Campo.value = "calle ancha 10";
            // 350 ms de espera y la respuesta (Photon da por fallida la petición a los 10 s)
            float limite = Time.realtimeSinceStartup + 12f;
            yield return new WaitForSeconds(0.5f);
            while (pantalla.Direcciones.Pendiente && Time.realtimeSinceStartup < limite) yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            var filas = buscador.Filas;
            var direcciones = filas.Where(f => f.Resultado.Tipo == TipoResultado.Direccion).ToList();
            if (direcciones.Count > 0)
            {
                Debug.Log($"PriceMap: \"calle ancha 10\" da {direcciones.Count} direcciones (de {filas.Count} filas): " +
                          string.Join("; ", direcciones.Take(4).Select(f => $"{f.Nombre.text} | {f.Detalle.text}")));
                int primera = filas.ToList().FindIndex(f => f.Resultado.Tipo == TipoResultado.Direccion);
                if (filas.Skip(primera).Any(f => f.Resultado.Tipo != TipoResultado.Direccion))
                    Debug.LogError("PriceMap: hay resultados locales detrás de las direcciones.");
                if (buscador.DireccionesVisibles > BuscadorDirecciones.MaximoDirecciones)
                    Debug.LogError($"PriceMap: {buscador.DireccionesVisibles} direcciones (máximo {BuscadorDirecciones.MaximoDirecciones}).");
                if (direcciones.Count - buscador.DireccionesVisibles > ReglaCalles.MaximoCalles)
                    Debug.LogError($"PriceMap: más de {ReglaCalles.MaximoCalles} calles guardadas.");
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda-direccion");
                yield return new WaitForSeconds(1f);
            }
            else
            {
                Debug.Log($"PriceMap: \"calle ancha 10\" sin direcciones (¿sin red?); aviso de conexión {(buscador.AvisoDireccionesVisible ? "visible" : "oculto")}, " +
                          $"botón \"Buscar como dirección\" {(buscador.BuscarDireccionVisible ? "visible" : "oculto")}.");
            }
            pantalla.BorrarBusqueda();
            yield return null;
            if (pantalla.Direcciones.Pendiente) Debug.LogError("PriceMap: la X no ha cancelado la petición de direcciones.");
        }

        /// <summary>
        /// Calles guardadas (spec buscar-calles-guardadas), capturas "busqueda-calle", "busqueda-calle-oscuro" y
        /// "calle-ficha": «calle farinas 12» da «Calle Fariñas» de Sanlúcar, de las teselas en disco, conteste Photon o
        /// no. Comprueba que elegirla abre su ficha en la calle, con los minutos.
        /// </summary>
        IEnumerator CalleGuardada(HojaBuscador buscador)
        {
            if (pantalla.Calles == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el BuscadorCalles."); yield break; }
            buscador.Abrir();
            float inicio = Time.realtimeSinceStartup;
            buscador.Campo.value = "calle farinas 12";
            while (pantalla.Calles.Pendiente && Time.realtimeSinceStartup < inicio + 10f) yield return null;
            float ms = (Time.realtimeSinceStartup - inicio) * 1000f;
            float limite = Time.realtimeSinceStartup + 12f;
            while (pantalla.Direcciones != null && pantalla.Direcciones.Pendiente && Time.realtimeSinceStartup < limite) yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            var fila = buscador.Filas.FirstOrDefault(f => f.Resultado.Tipo == TipoResultado.Direccion);
            Debug.Log($"PriceMap: \"calle farinas 12\" ({ms:F0} ms): " +
                      string.Join("; ", buscador.Filas.Take(5).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Resultado.Posicion}")));
            if (fila == null || fila.Nombre.text != "Calle Fariñas" || fila.Resultado.Direccion.Localidad != "Sanlúcar de Barrameda")
                Debug.LogError("PriceMap: «calle farinas 12» no da la Calle Fariñas guardada en primer lugar.");
            else
            {
                if (buscador.SinResultadosVisible || buscador.BuscarDireccionVisible)
                    Debug.LogError("PriceMap: con una calle guardada se ve «No hay resultados».");
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda-calle");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("busqueda-calle-oscuro");
                yield return new WaitForSeconds(1f);
                tema.Alternar();

                var calle = fila.Resultado;
                pantalla.ElegirResultado(calle);
                yield return new WaitForSeconds(2f);
                yield return new WaitForEndOfFrame();
                var ficha = pantalla.Ficha;
                if (pantalla.PuntoAbierto != calle.Posicion || ficha.Titulo.text != "Calle Fariñas" || ficha.Direccion.text != "Sanlúcar de Barrameda")
                    Debug.LogError($"PriceMap: la ficha de la calle guardada no lleva sus datos (\"{ficha.Titulo.text}\", \"{ficha.Direccion.text}\").");
                if (!ficha.AccionesVisibles || ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos)
                    Debug.LogError("PriceMap: la ficha de la calle guardada no enseña los minutos.");
                ComprobarCentrado("La calle guardada", calle.Posicion);
                yield return Capturar("calle-ficha");
                yield return new WaitForSeconds(1f);
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
            if (pantalla.Calles.Pendiente) Debug.LogError("PriceMap: la X no ha cancelado la búsqueda de calles.");
        }

        /// <summary>
        /// Ir a una dirección buscada (22/11/2026), capturas "direccion-ficha" (claro) y "direccion-ficha-oscuro": elegir
        /// «Calle Ancha 10» (un resultado fijo, sin depender de Photon) abre la ficha de punto libre ya con la dirección,
        /// los minutos e Ir. Comprueba los textos, el centrado, la chincheta y que al cerrarla sigue el texto del buscador;
        /// después, lo mismo con el primer punto del mapa que salga (nombre y categoría), captura "punto-ficha" (claro).
        /// </summary>
        IEnumerator DireccionFicha(HojaBuscador buscador)
        {
            const string texto = "calle ancha 10";
            var calleAncha = new Coordenada(36.7781, -6.3515);
            var direccion = new Direccion("Calle Ancha 10", "Sanlúcar de Barrameda", calleAncha, "Calle Ancha", "10");
            buscador.Abrir();
            buscador.Campo.value = texto;
            yield return new WaitForSeconds(1f);
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            pantalla.ElegirResultado(ResultadoBusqueda.DeDireccion(direccion, pantalla.PuntoCercania().DistanciaMetros(calleAncha)));
            yield return new WaitForSeconds(2f);
            yield return new WaitForEndOfFrame();
            var ficha = pantalla.Ficha;
            Debug.Log($"PriceMap: dirección elegida: título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; debajo \"{ficha.Direccion.text}\"; " +
                      $"coche \"{ficha.Acciones.Coche.Tiempo.text}\", a pie \"{ficha.Acciones.APie.Tiempo.text}\"");
            if (pantalla.PuntoAbierto != calleAncha || buscador.Abierta) Debug.LogError("PriceMap: elegir una dirección no ha abierto su ficha.");
            if (ficha.Titulo.text != "Calle Ancha, 10" || ficha.Direccion.text != "Sanlúcar de Barrameda" || ficha.BuscandoDireccion)
                Debug.LogError("PriceMap: la ficha de la dirección elegida no lleva sus datos.");
            if (!ficha.AccionesVisibles || ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos)
                Debug.LogError("PriceMap: la ficha de la dirección elegida no enseña los minutos.");
            if (pantalla.Chincheta == null || !pantalla.Chincheta.Visible) Debug.LogError("PriceMap: con la ficha de la dirección no se ve la chincheta.");
            ComprobarCentrado("La dirección elegida", calleAncha);
            SolapesFicha("dirección elegida");
            yield return Capturar("direccion-ficha");
            yield return new WaitForSeconds(1f);
            tema.Alternar();
            yield return new WaitForSeconds(1.5f);
            yield return new WaitForEndOfFrame();
            yield return Capturar("direccion-ficha-oscuro");
            yield return new WaitForSeconds(1f);
            tema.Alternar();

            pantalla.Atras();
            yield return null;
            if (pantalla.FichaAbierta || !buscador.Visible || buscador.Campo.value != texto)
                Debug.LogError($"PriceMap: al cerrar la ficha de la dirección no ha vuelto el buscador con su texto (\"{buscador.Campo.value}\").");

            var punto = pantalla.Busqueda?.Buscar("caixabank", pantalla.PuntoCercania()).FirstOrDefault(r => r.Tipo == TipoResultado.Punto)
                        ?? pantalla.Busqueda?.Buscar("mercadona", pantalla.PuntoCercania()).FirstOrDefault(r => r.Tipo == TipoResultado.Punto);
            if (punto == null) Debug.Log("PriceMap: ni \"caixabank\" ni \"mercadona\" están en las teselas cargadas.");
            else
            {
                pantalla.ElegirResultado(punto);
                yield return new WaitForSeconds(2f); // el tema claro, los minutos y el centrado
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: punto del mapa elegido: título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; debajo \"{ficha.Direccion.text}\"");
                if (pantalla.PuntoAbierto != punto.Posicion || ficha.Titulo.text != punto.Nombre || ficha.BuscandoDireccion)
                    Debug.LogError("PriceMap: elegir un punto del mapa no ha abierto su ficha.");
                if (ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos) Debug.LogError("PriceMap: la ficha del punto del mapa no enseña los minutos.");
                SolapesFicha("punto del mapa elegido");
                yield return Capturar("punto-ficha");
                yield return new WaitForSeconds(1f);
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.5 (parte 2), captura "enlace" (tema claro): un enlace de Google Maps con @lat,lng pegado en el
        /// campo. Comprueba que la única fila es «Ir a este punto» con sus coordenadas y que no se piden direcciones;
        /// al tocarla se abre la ficha de punto libre en esa coordenada (y se cierra).
        /// </summary>
        IEnumerator Enlace(HojaBuscador buscador)
        {
            const string enlace = "https://www.google.com/maps/place/Plaza+del+Cabildo/@36.7781,-6.3515,17z";
            var esperado = new Coordenada(36.7781, -6.3515);
            buscador.Abrir();
            buscador.Campo.value = enlace;
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            var filas = buscador.Filas;
            Debug.Log($"PriceMap: enlace pegado da {filas.Count} filas: " +
                      string.Join("; ", filas.Select(f => $"{f.Nombre.text} | {f.Detalle.text} | TalkBack \"{f.Anuncio}\"")));
            if (filas.Count != 1 || filas[0].Resultado.Tipo != TipoResultado.Coordenada)
                Debug.LogError("PriceMap: el enlace pegado no da una sola fila «Ir a este punto».");
            else
            {
                if (filas[0].Nombre.text != Textos.T(ClavesTexto.BuscadorIrAPunto) || filas[0].Detalle.text != "36,7781, -6,3515")
                    Debug.LogError($"PriceMap: la fila del enlace dice \"{filas[0].Nombre.text}\" / \"{filas[0].Detalle.text}\".");
                if (filas[0].Resultado.Posicion != esperado) Debug.LogError($"PriceMap: el enlace se ha leído como {filas[0].Resultado.Posicion}.");
            }
            if (pantalla.Direcciones != null && pantalla.Direcciones.Pendiente) Debug.LogError("PriceMap: con un enlace se han pedido direcciones.");
            if (buscador.SinResultadosVisible || buscador.BuscarDireccionVisible) Debug.LogError("PriceMap: con el enlace se ve el texto sin resultados.");
            // El enlace largo se recorta dentro del campo: el texto no llega a la X ni la X sale del campo
            var caja = buscador.Campo.worldBound;
            var equis = buscador.Borrar.worldBound;
            Debug.Log($"PriceMap: campo del buscador x {caja.xMin:F0}–{caja.xMax:F0}, X {equis.xMin:F0}–{equis.xMax:F0}.");
            if (caja.xMax > equis.xMin + 0.5f) Debug.LogError("PriceMap: el texto del buscador pasa por debajo de la X.");
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            yield return Capturar("enlace");
            yield return new WaitForSeconds(1f);

            if (filas.Count == 1)
            {
                pantalla.ElegirResultado(filas[0].Resultado);
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PuntoAbierto != esperado) Debug.LogError("PriceMap: «Ir a este punto» no ha abierto la ficha del punto.");
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.5 (parte 3), captura "compartido" (tema claro): llega un <c>geo:</c> compartido con la app (como
        /// «Abrir con» desde otra app) con la hoja plegada. Comprueba que el enlace queda en el campo y que se abre sola
        /// la ficha de punto libre en su coordenada (y se cierra).
        /// </summary>
        IEnumerator Compartido(HojaBuscador buscador)
        {
            const string geo = "geo:36.7781,-6.3515?q=36.7781,-6.3515(Plaza%20del%20Cabildo)"; // como llega de Android
            var esperado = new Coordenada(36.7781, -6.3515);
            buscador.Plegar();
            yield return null;
            pantalla.RecibirCompartido(geo);
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            if (buscador.Campo.value != geo) Debug.LogError($"PriceMap: lo compartido no está en el campo (\"{buscador.Campo.value}\").");
            if (pantalla.PuntoAbierto != esperado) Debug.LogError($"PriceMap: lo compartido no ha abierto la ficha del punto ({pantalla.PuntoAbierto}).");
            else Debug.Log("PriceMap: geo: compartido abre la ficha de punto libre en " + esperado + ".");
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            yield return Capturar("compartido");
            yield return new WaitForSeconds(1f);
            pantalla.CerrarFicha();
            yield return new WaitForSeconds(0.5f);
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.4 (parte 1), captura "cerca" (tema claro): la hoja abierta del todo con la lista de Salud.
        /// Comprueba que Clínica Areas (con precio) está entre los primeros, que los de precio van delante, que no hay
        /// más de 50 filas y que se ven la cabecera y no los chips. Al final, atrás vuelve a las categorías.
        /// </summary>
        IEnumerator Cerca()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador para \"cerca\"."); yield break; }
            if (pantalla.Cerca == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el ServicioCerca."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(2f); // teselas de la vista inicial: sus puntos de interés
                buscador.BorrarTexto();
                buscador.Abrir();
                buscador.ElegirCategoria(CategoriaPoi.Salud); // como el toque en el chip
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var filas = buscador.Filas;
                Debug.Log($"PriceMap: \"Salud cerca\" da {filas.Count} filas: " +
                          string.Join("; ", filas.Take(8).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Precio?.text ?? "-"}")));
                if (!buscador.MostrandoCerca || buscador.CabeceraCerca.resolvedStyle.display == DisplayStyle.None)
                    Debug.LogError("PriceMap: no se ve la lista \"cerca\" con su cabecera.");
                if (buscador.FilaChips.resolvedStyle.display != DisplayStyle.None) Debug.LogError("PriceMap: con la lista \"cerca\" se siguen viendo los chips.");
                if (filas.Count > ServicioCerca.MaximoResultados) Debug.LogError($"PriceMap: {filas.Count} filas (máximo {ServicioCerca.MaximoResultados}).");
                int areas = filas.ToList().FindIndex(f => f.Resultado.Lugar?.Id == "clinica-areas");
                if (areas < 0 || areas > 4) Debug.LogError($"PriceMap: Clínica Areas no está entre los primeros de Salud (posición {areas}).");
                else if (filas[areas].Precio == null) Debug.LogError("PriceMap: Clínica Areas sale sin precio en la lista de Salud.");
                int primeraSinPrecio = filas.ToList().FindIndex(f => f.Resultado.Precio == null);
                if (primeraSinPrecio >= 0 && filas.Skip(primeraSinPrecio).Any(f => f.Resultado.Precio != null))
                    Debug.LogError("PriceMap: hay lugares con precio detrás de los que no lo tienen.");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("cerca");
                yield return new WaitForSeconds(1f);

                // Historia 2.4 (parte 2), captura "cerca-mapa": la hoja plegada, el mapa solo con Salud y la píldora
                // "Salud ✕"; después la píldora quita la categoría y vuelve el filtro guardado
                var filtroAntes = filtro.Actual;
                pantalla.PlegarBuscador();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                if (pantalla.CategoriaMapa != CategoriaPoi.Salud) Debug.LogError("PriceMap: al plegar la hoja el mapa ya no está filtrado por Salud.");
                var pildora = pantalla.Pildora;
                if (pildora == null || !pildora.ClassListContains(PildoraPrecios.ClaseCategoria) || pildora.Texto.text != Textos.T(ClavesTexto.BuscadorSalud))
                    Debug.LogError($"PriceMap: la píldora no dice \"Salud ✕\" (\"{pildora?.Texto.text}\").");
                var marcadoresFuera = pantalla.Capa.Marcadores.Where(m => m.Visible && !ReglaCerca.Incluye(CategoriaPoi.Salud, m.Lugar)).ToList();
                if (marcadoresFuera.Count > 0)
                    Debug.LogError("PriceMap: con Salud se ven marcadores de otras categorías: " + string.Join(", ", marcadoresFuera.Select(m => m.Lugar.Nombre)));
                var puntosFuera = pantalla.CapaPuntos.Vistas.Where(v => v.Visible && !ReglaCerca.Incluye(CategoriaPoi.Salud, v.Categoria)).ToList();
                if (puntosFuera.Count > 0)
                    Debug.LogError("PriceMap: con Salud se ven puntos de otras categorías: " + string.Join(", ", puntosFuera.Select(v => v.Punto.Nombre)));
                Debug.Log($"PriceMap: mapa de Salud con {pantalla.Capa.Marcadores.Count(m => m.Visible)} marcadores y {pantalla.CapaPuntos.Visibles} puntos.");
                yield return Capturar("cerca-mapa");
                yield return new WaitForSeconds(1f);

                pantalla.PulsarPildora();
                yield return null;
                if (pildora == null || pantalla.CercaActiva || pantalla.CategoriaMapa != null || filtro.Actual != filtroAntes
                    || pildora.ClassListContains(PildoraPrecios.ClaseCategoria) || pildora.Texto.text != Textos.T(TextosFiltro.ClavePildora(filtroAntes)))
                    Debug.LogError("PriceMap: la píldora \"Salud ✕\" no ha quitado la categoría o no ha vuelto el filtro guardado.");

                // Otra vez Salud con la hoja abierta: el botón atrás vuelve a las categorías
                buscador.Abrir();
                buscador.ElegirCategoria(CategoriaPoi.Salud);
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                if (pantalla.CercaActiva || !buscador.MostrandoCategorias || !buscador.Abierta)
                    Debug.LogError("PriceMap: el botón atrás no ha vuelto a las categorías con la hoja abierta.");
                if (pantalla.CategoriaMapa != null || filtro.Actual != filtroAntes)
                    Debug.LogError("PriceMap: el botón atrás no ha devuelto el filtro guardado al mapa.");
            }
            finally
            {
                pantalla.QuitarCategoria();
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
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

        /// <summary>
        /// Ningún par de marcadores visibles que se pisa y ningún punto de interés visible encima de un marcador;
        /// tampoco nada debajo de un control (cuenta además los sin precio visibles, solo informativo). Con las cajas
        /// reales tras la disposición y medio dp de tolerancia (bordes que solo se tocan por redondeo).
        /// </summary>
        void SolapesConMarcadores(CapaMarcadores capa)
        {
            static Rect Encoger(Rect r) => Rect.MinMaxRect(r.xMin + 0.25f, r.yMin + 0.25f, r.xMax - 0.25f, r.yMax - 0.25f);
            static Rect Unir(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                                                                Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
            int sinPrecio = 0;
            var zonas = new List<(Rect zona, string id)>();
            foreach (var m in capa.Marcadores)
            {
                if (!m.Visible) continue;
                if (!m.TienePrecio) sinPrecio++;
                var zona = Unir(m.Cuerpo.worldBound, m.Punta.worldBound);
                if (!float.IsNaN(zona.x)) zonas.Add((Encoger(zona), m.Lugar.Id));
            }
            int paresMarcadores = 0; string ejemplo = "-";
            for (int i = 0; i < zonas.Count; i++)
                for (int j = i + 1; j < zonas.Count; j++)
                    if (zonas[i].zona.Overlaps(zonas[j].zona)) { paresMarcadores++; if (ejemplo == "-") ejemplo = $"{zonas[i].id} y {zonas[j].id}"; }

            int paresPuntos = 0;
            var cajas = new List<Rect>();
            var capaPuntos = pantalla.CapaPuntos;
            if (capaPuntos != null)
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    var caja = v.Icono.worldBound;
                    if (v.Nombre != null && v.Nombre.worldBound.width > 0f) caja = Unir(caja, v.Nombre.worldBound);
                    if (float.IsNaN(caja.x)) continue;
                    caja = Encoger(caja);
                    cajas.Add(caja);
                    foreach (var z in zonas)
                        if (caja.Overlaps(z.zona)) { paresPuntos++; if (ejemplo == "-") ejemplo = $"\"{v.Punto.Nombre}\" sobre {z.id}"; }
                }

            // Controles (las mismas zonas que usa la pantalla: píldora, menú abierto y columnas): ni marcadores ni puntos debajo
            int bajoControles = 0;
            var controles = new List<Rect>(pantalla.ZonasControles()); // copia: la pantalla rehace la lista cada fotograma
            if (controles.Count == 0) Debug.LogError("PriceMap: la pantalla no da ninguna zona de controles medida.");
            // La cápsula del buscador se mide aparte (no de la lista de la pantalla): si faltara en ella, aquí se ve
            var buscador = pantalla.Buscador;
            if (buscador != null && buscador.Visible && !float.IsNaN(buscador.worldBound.x)) controles.Add(buscador.worldBound);
            foreach (var c in controles)
            {
                var r = Encoger(c);
                foreach (var z in zonas) if (r.Overlaps(z.zona)) bajoControles++;
                foreach (var k in cajas) if (r.Overlaps(k)) bajoControles++;
            }

            Debug.Log($"PriceMap: marcadores sin precio visibles {sinPrecio}; ocultos por solape {capa.OcultosPorSolape}; " +
                      $"pares que se pisan {paresMarcadores + paresPuntos} (marcadores {paresMarcadores}, puntos sobre marcador {paresPuntos}; " +
                      $"primero: {ejemplo}); bajo un control {bajoControles}");
            if (paresMarcadores + paresPuntos > 0) Debug.LogError($"PriceMap: {paresMarcadores + paresPuntos} pares se pisan con un marcador.");
            if (bajoControles > 0) Debug.LogError($"PriceMap: {bajoControles} marcadores o puntos debajo de un control.");
        }

        IEnumerator MarcadoresConTodos(CapaMarcadores capa)
        {
            MarcadorLugar areas = null;
            foreach (var m in capa.Marcadores) if (m.Lugar.Id == "clinica-areas") areas = m;
            if (areas == null) { Debug.LogError("PriceMap: falta el marcador de Clínica Areas."); yield break; }

            mapa.Centrar(areas.Lugar.Posicion);
            yield return new WaitForSeconds(3f);
            // Al final del fotograma: la disposición ya está hecha y la cámara no se mueve hasta el siguiente Update
            yield return new WaitForEndOfFrame();
            float escala = pantalla.EscalaDp;
            float mayor = 0f; int medidos = 0; string peor = "-";
            foreach (var m in capa.Marcadores)
            {
                if (!m.Visible) continue;
                var b = m.Punta.worldBound;
                if (float.IsNaN(b.x) || escala <= 0f) continue;
                var puntaPx = new Vector2(b.center.x, b.yMax) / escala;
                var p = mapa.Proyectar(m.Lugar.Posicion);
                float desvio = Vector2.Distance(puntaPx, new Vector2(p.X, p.Y));
                medidos++;
                if (desvio > mayor) { mayor = desvio; peor = m.Lugar.Id; }
            }
            Debug.Log($"PriceMap: marcadores visibles {medidos} de {capa.Marcadores.Count}; Clínica Areas con € = {areas.Insignia != null}; " +
                      $"mayor desvío punta-proyección {mayor:F3} px ({peor})");
            if (medidos == 0) Debug.LogError("PriceMap: ningún marcador visible en la captura de marcadores.");
            else if (mayor >= 1f) Debug.LogError($"PriceMap: desvío de los marcadores {mayor:F3} px ≥ 1 px");
            if (!areas.Visible) Debug.LogError("PriceMap: Clínica Areas no se ve en la captura de marcadores.");
            SolapesConMarcadores(capa);
            yield return Capturar("marcadores");
            yield return new WaitForSeconds(1f);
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
        /// Historia 3.1, capturas "bienvenida-1" a "-3" y "bienvenida-aviso" (y "-oscuro"), con la ubicación permitida y las
        /// notificaciones sin contestar, y con el texto al 200 % "bienvenida-200" (paso 3) y "bienvenida-200-1", "-2" y
        /// "-aviso". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %, también con
        /// 360 dp de ancho. Al acabar, «Empezar» la quita y la guarda (en memoria).
        /// </summary>
        IEnumerator Bienvenida()
        {
            if (pantalla == null) yield break;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var prefs = new PreferenciasCaptura();
            ServicioBienvenida Nuevo() => new ServicioBienvenida(prefs, new ServicioUbicacion(new UbicacionCaptura(), prefs), new NotificacionesCaptura());
            var servicio = Nuevo();
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirBienvenida(servicio);
                yield return new WaitForSeconds(1.5f);
                if (!pantalla.BienvenidaAbierta) { Debug.LogError("PriceMap: la bienvenida no sale."); yield break; }
                if (!pantalla.TapaPunto(new Vector2(Screen.width / 2f, Screen.height / 2f))) Debug.LogError("PriceMap: con la bienvenida se puede mover el mapa.");
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    for (int pagina = 0; pagina <= PantallaBienvenida.PaginaAviso; pagina++)
                    {
                        IrAPagina(servicio, pagina);
                        yield return new WaitForSeconds(0.5f);
                        yield return new WaitForEndOfFrame();
                        ComprobarBienvenida($"página {pagina + 1}{sufijo}", cabeEntera: true);
                        yield return Capturar((pagina == PantallaBienvenida.PaginaAviso ? "bienvenida-aviso" : "bienvenida-" + (pagina + 1)) + sufijo);
                        yield return new WaitForSeconds(0.5f);
                    }
                }
                tema.Alternar();
                // Con el texto del sistema al 200 %, se abre otra vez, como la app
                servicio.Terminar();
                prefs.Borrar(ServicioBienvenida.ClaveVista);
                EscalaFuente.Forzada = () => 2f;
                servicio = Nuevo();
                pantalla.AbrirBienvenida(servicio);
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    for (int pagina = 0; pagina <= PantallaBienvenida.PaginaAviso; pagina++)
                    {
                        IrAPagina(servicio, pagina);
                        yield return new WaitForSeconds(0.7f);
                        yield return new WaitForEndOfFrame();
                        ComprobarBienvenida($"página {pagina + 1} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        if (ancho == AnchoMovilDp)
                            yield return Capturar("bienvenida-200" + (pagina == PantallaBienvenida.PaginaAviso ? "-aviso" : pagina == 2 ? "" : "-" + (pagina + 1)));
                        yield return new WaitForSeconds(0.5f);
                    }
                }
                IrAPagina(servicio, 2);
                servicio.AhoraNoNotificaciones();
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                ComprobarBienvenida("«Ahora no» al 200 % con 360 dp", cabeEntera: false);
                pantalla.Bienvenida.PulsarPrincipal();
                yield return null;
                if (pantalla.BienvenidaAbierta || servicio.Pendiente || prefs.Leer(ServicioBienvenida.ClaveVista) != "1")
                    Debug.LogError("PriceMap: «Empezar» no termina la bienvenida.");
            }
            finally
            {
                if (pantalla.BienvenidaAbierta) servicio.Terminar();
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Lleva la bienvenida a esa página (paso o aviso) con las órdenes del servicio, sin pulsar sus botones.</summary>
        static void IrAPagina(ServicioBienvenida servicio, int pagina)
        {
            int paso = pagina == PantallaBienvenida.PaginaAviso ? ServicioBienvenida.PasoPrivacidad : pagina;
            if (servicio.AvisoAbierto) servicio.Atras();
            while (servicio.Paso > paso) servicio.Atras();
            while (servicio.Paso < paso) servicio.Siguiente();
            if (pagina == PantallaBienvenida.PaginaAviso) servicio.AbrirAviso();
        }

        /// <summary>
        /// Ningún texto de la página a la vista necesita más alto o más ancho (su palabra más larga) del que tiene, los botones
        /// miden 48 dp o más, todo cae dentro del ancho y, con el texto normal, la página cabe sin desplazarla.
        /// </summary>
        void ComprobarBienvenida(string caso, bool cabeEntera)
        {
            var vista = pantalla.Bienvenida;
            var pagina = vista.Paginas[vista.Pagina];
            float ancho = vista.layout.width, contenido = pagina.contentContainer.layout.height, visto = pagina.contentViewport.layout.height;
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var pie = vista.Principal.parent.worldBound;
            if (pie.yMax > vista.worldBound.yMax + 0.5f || visto < 100f) Mal($"el pie {pie} no deja sitio a la página ({visto:F0} dp)");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: bienvenida ({caso}): {ancho:F0} dp; {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la bienvenida ({caso}) tiene {malos} fallos: {ejemplo}");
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
                if (t is Button && b.height < 47.5f) mal($"el botón \"{t.name}\" mide {b}");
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

        /// <summary>
        /// Historia 3.3 (el correo, en CuentaCorreo), capturas "cuenta", "cuenta-error" y "cuenta-bienvenida" (y "-oscuro"), "cuenta-sesion" (y "-oscuro"
        /// y "-200": la letra cabe en el avatar y el toast no pisa los controles) y, con el texto al 200 %, "cuenta-200" y
        /// "cuenta-bienvenida-200". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %,
        /// también con 360 dp de ancho.
        /// </summary>
        IEnumerator Cuenta()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas que capturar."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var responder = cuentasCaptura.Responder;
            PonerTipoCaptura(conTipo: true, XpCaptura); // al entrar no se pregunta el tipo (sus capturas, en TipoDeCuenta)
            void Abrir(bool completa)
            {
                cuentas.AhoraNo();
                if (completa) { preferenciasCuenta.Borrar(ServicioCuentas.ClaveOfrecida); cuentas.Ofrecer(); }
                else AbrirEntradaCaptura();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { cuentas.AhoraNo(); tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Abrir(completa: false);
                    yield return new WaitForSeconds(0.7f);
                    ComprobarCuenta("hoja" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta" + sufijo);
                    cuentasCaptura.Responder = _ => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(ErroresCuenta.SinConexion));
                    pantalla.Cuenta?.PulsarEntrar();
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Cuenta == null || !pantalla.Cuenta.AvisoVisible) Debug.LogError("PriceMap: no se ve el error al entrar.");
                    ComprobarCuenta("error" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-error" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                    Abrir(completa: true);
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Cuenta == null || !pantalla.Cuenta.Completa) Debug.LogError("PriceMap: tras la bienvenida no sale la pantalla de la cuenta.");
                    ComprobarCuenta("pantalla completa" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-bienvenida" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                }
                cuentas.AhoraNo();
                if (pantalla.CuentaAbierta) Debug.LogError("PriceMap: «Ahora no» no cierra la cuenta.");
                tema.Alternar();

                // Entrar: la letra en el avatar y el toast
                cuentasCaptura.Responder = responder;
                foreach (var sufijo in new[] { "", "-oscuro", "-200" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); } // oscuro y otra vez claro
                    if (sufijo == "-200")
                    {
                        EscalaFuente.Forzada = () => 2f;
                        var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                        if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                        yield return new WaitForSeconds(0.5f);
                    }
                    // Sin los ajustes que subió la vuelta anterior: si no, al entrar la cuenta vuelve a poner su tema (3.6c)
                    PonerTipoCaptura(conTipo: true, XpCaptura);
                    Abrir(completa: false);
                    yield return new WaitForSeconds(0.5f);
                    pantalla.Cuenta?.PulsarEntrar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarSesion("sesión" + sufijo);
                    yield return Capturar("cuenta-sesion" + sufijo);
                    // Historia 4.11, parte 3: el anillo de nivel en la cápsula, ya sin el toast
                    yield return new WaitForSeconds(3.3f);
                    ComprobarSesion("anillo" + sufijo, conToast: false);
                    yield return Capturar("avatar-nivel" + sufijo);
                    cuentasCaptura.Poner(null);
                }

                // Con el texto del sistema al 200 %, en hoja (con su error) y a pantalla completa
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    cuentasCaptura.Responder = _ => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(ErroresCuenta.NoDisponible));
                    foreach (bool completa in new[] { false, true })
                    {
                        Abrir(completa);
                        yield return new WaitForSeconds(0.8f);
                        ComprobarCuenta($"{(completa ? "pantalla completa" : "hoja")} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        if (ancho == AnchoMovilDp) yield return Capturar(completa ? "cuenta-bienvenida-200" : "cuenta-200");
                        yield return new WaitForSeconds(0.5f);
                        pantalla.Cuenta?.PulsarEntrar();
                        yield return new WaitForSeconds(0.8f);
                        ComprobarCuenta($"error {(completa ? "a pantalla completa" : "en hoja")} al 200 % con {ancho:F0} dp", cabeEntera: false);
                    }
                }
            }
            finally
            {
                cuentas.AhoraNo();
                cuentasCaptura.Responder = responder;
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 3.3, parte 2: capturas "cuenta-correo" (y "-oscuro"), "cuenta-correo-entrar" con un error,
        /// "cuenta-correo-usado", "cuenta-correo-olvidada" (oscuro), "cuenta-correo-teclado" (con el campo enfocado) y, al
        /// 200 %, "cuenta-correo-200". En cada paso, que ningún texto se corta ni se sale y que los botones llegan a 48 dp;
        /// con el campo enfocado, que el botón principal queda en la mitad de arriba. Al 200 %, también con 360 dp de ancho.
        /// </summary>
        IEnumerator CuentaCorreo()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) yield break;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var responder = cuentasCaptura.ResponderCorreo;
            PonerTipoCaptura(conTipo: true); // al entrar no se pregunta el tipo
            void Fallar(string error) =>
                cuentasCaptura.ResponderCorreo = (_, __, ___) => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(error));
            void Abrir(PasoCuenta paso, string contrasena)
            {
                cuentas.AhoraNo();
                AbrirEntradaCaptura();
                cuentas.IrA(paso);
                var f = pantalla.Cuenta.Formulario;
                f.Correo.SetValueWithoutNotify("ana@example.com");
                f.Contrasena.SetValueWithoutNotify(contrasena);
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { cuentas.AhoraNo(); tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Abrir(PasoCuenta.Crear, "12345678");
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("crear" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Fallar(ErroresCuenta.NoCoinciden);
                    Abrir(PasoCuenta.Entrar, "12345");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("entrar con error" + sufijo, cabeEntera: true);
                    if (!pantalla.Cuenta.Formulario.CajaContrasena.ClassListContains(FormularioCuenta.ClaseMal)) Debug.LogError("PriceMap: el error de la contraseña no está junto a su campo.");
                    yield return Capturar("cuenta-correo-entrar" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Fallar(ErroresCuenta.CorreoUsado);
                    Abrir(PasoCuenta.Crear, "12345678");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("correo usado" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo-usado" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Abrir(PasoCuenta.Olvidada, "");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    if (!cuentas.Enviado) Debug.LogError("PriceMap: no sale el aviso del enlace enviado.");
                    ComprobarFormulario("enlace enviado" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo-olvidada" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                }
                cuentas.AhoraNo();
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el campo enfocado: los botones, debajo de los campos
                cuentasCaptura.ResponderCorreo = responder;
                Abrir(PasoCuenta.Crear, "12345678");
                yield return new WaitForSeconds(0.5f);
                pantalla.Cuenta.Formulario.Contrasena.Focus();
                yield return new WaitForSeconds(0.7f);
                var conTeclado = pantalla.Cuenta.Formulario;
                float mitad = conTeclado.worldBound.yMin + conTeclado.layout.height * (1f - FormularioCuenta.FraccionTeclado);
                if (!conTeclado.ConTeclado || conTeclado.Principal.worldBound.yMax > mitad)
                    Debug.LogError($"PriceMap: con el teclado ({conTeclado.ConTeclado}), el botón {conTeclado.Principal.worldBound} pasa de {mitad:F0}.");
                ComprobarFormulario("con el teclado", cabeEntera: false);
                yield return Capturar("cuenta-correo-teclado");
                yield return new WaitForSeconds(0.5f);

                // Con el texto del sistema al 200 %
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    foreach (var (paso, error) in new[] { (PasoCuenta.Crear, null), (PasoCuenta.Crear, ErroresCuenta.CorreoUsado),
                        (PasoCuenta.Crear, ErroresCuenta.NoDisponible), (PasoCuenta.Entrar, ErroresCuenta.NoCoinciden), (PasoCuenta.Olvidada, "") })
                    {
                        Abrir(paso, "12345678");
                        if (!string.IsNullOrEmpty(error)) Fallar(error);
                        if (error != null) pantalla.Cuenta.Formulario.Enviar();
                        yield return new WaitForSeconds(0.8f);
                        ComprobarFormulario($"{paso} {error} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        var f = pantalla.Cuenta.Formulario;
                        if (ancho == AnchoMovilDp && error == null) yield return Capturar("cuenta-correo-200");
                        if (ancho == AnchoMovilDp && error == ErroresCuenta.CorreoUsado) yield return Capturar("cuenta-correo-usado-200");
                        // Hasta el final: los botones se ven enteros
                        f.Pagina.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.3f);
                        if (f.Secundario.worldBound.yMax > f.Pagina.contentViewport.worldBound.yMax + 0.5f)
                            Debug.LogError($"PriceMap: {paso} {error} al 200 %: los botones no se ven ni desplazando ({f.Secundario.worldBound}).");
                        yield return new WaitForSeconds(0.2f);
                    }
                    cuentasCaptura.ResponderCorreo = responder;
                    Abrir(PasoCuenta.Crear, "12345678");
                    yield return new WaitForSeconds(0.5f);
                    pantalla.Cuenta.Formulario.Contrasena.Focus();
                    yield return new WaitForSeconds(0.7f);
                    var g = pantalla.Cuenta.Formulario;
                    float tope = g.worldBound.yMin + g.layout.height * (1f - FormularioCuenta.FraccionTeclado);
                    Debug.Log($"PriceMap: cuenta con correo al 200 % con el teclado y {ancho:F0} dp: botón {g.Principal.worldBound}, hasta {tope:F0}.");
                    g.Pagina.scrollOffset = new Vector2(0f, 100000f);
                    yield return new WaitForSeconds(0.3f);
                    if (g.Principal.worldBound.yMax > tope + 0.5f) Debug.LogError($"PriceMap: al 200 % el teclado tapa el botón incluso desplazando ({g.Principal.worldBound}, hasta {tope:F0}).");
                }

                // Entra: se cierra con su saludo
                Abrir(PasoCuenta.Crear, "12345678");
                pantalla.Cuenta.Formulario.Enviar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.CuentaAbierta || cuentas.Usuario == null) Debug.LogError("PriceMap: con correo no se entra.");
            }
            finally
            {
                cuentas.AhoraNo();
                cuentasCaptura.ResponderCorreo = responder;
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 3.4, parte 2: capturas "tipo-cuenta" (nada marcado), "tipo-cuenta-marcada" (con «Negocio») y sus "-oscuro" y,
        /// con el texto al 200 %, "tipo-cuenta-200". En cada una, que ningún texto se corta ni se sale y que los botones y las
        /// tarjetas llegan a 48 dp; al 200 %, también con 360 dp de ancho y desplazando hasta el final. Atrás cierra la sesión
        /// y «Continuar» la deja con su tipo y saluda.
        /// </summary>
        IEnumerator TipoDeCuenta()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para el tipo de cuenta."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            void Entrar()
            {
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false); // cuenta nueva
                AbrirEntradaCaptura();
                pantalla.Cuenta?.PulsarEntrar();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Entrar();
                    yield return new WaitForSeconds(0.7f);
                    if (!pantalla.TipoCuentaAbierta) { Debug.LogError("PriceMap: al entrar con una cuenta nueva no sale el tipo de cuenta."); yield break; }
                    if (pantalla.Toast.Visible) Debug.LogError("PriceMap: el saludo se ve con el tipo de cuenta delante.");
                    ComprobarTipoCuenta("sin marcar" + sufijo, cabeEntera: true);
                    yield return Capturar("tipo-cuenta" + sufijo);
                    pantalla.VistaTipoCuenta.Marcar(TipoCuenta.Negocio);
                    yield return new WaitForSeconds(0.5f);
                    ComprobarTipoCuenta("negocio" + sufijo, cabeEntera: true);
                    yield return Capturar("tipo-cuenta-marcada" + sufijo);
                    pantalla.Atras();
                    yield return new WaitForSeconds(0.5f);
                    if (pantalla.TipoCuentaAbierta || cuentas.Usuario != null) Debug.LogError("PriceMap: atrás no cierra la sesión en el tipo de cuenta.");
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // «Continuar»: con su tipo y el saludo
                Entrar();
                yield return new WaitForSeconds(0.5f);
                pantalla.VistaTipoCuenta?.PulsarContinuar();
                if (!pantalla.TipoCuentaAbierta) Debug.LogError("PriceMap: «Continuar» sin marca ha hecho algo.");
                pantalla.VistaTipoCuenta?.Marcar(TipoCuenta.Cliente);
                pantalla.VistaTipoCuenta?.PulsarContinuar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.TipoCuentaAbierta || cuentas.Tipo != TipoCuenta.Cliente || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras «Continuar», abierta {pantalla.TipoCuentaAbierta}, tipo {cuentas.Tipo}, saludo {pantalla.Toast.Visible}.");
                cuentasCaptura.Poner(null);

                // Con el texto del sistema al 200 %: la página se desplaza y lo de abajo se ve entero
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    Entrar();
                    yield return new WaitForSeconds(0.8f);
                    var vista = pantalla.VistaTipoCuenta;
                    if (vista == null) { Debug.LogError("PriceMap: al 200 % no sale el tipo de cuenta."); break; }
                    vista.Marcar(TipoCuenta.Negocio);
                    yield return new WaitForSeconds(0.4f);
                    ComprobarTipoCuenta($"al 200 % con {ancho:F0} dp", cabeEntera: false);
                    if (ancho == AnchoMovilDp) yield return Capturar("tipo-cuenta-200");
                    vista.Pagina.scrollOffset = new Vector2(0f, 100000f);
                    yield return new WaitForSeconds(0.3f);
                    if (vista.Negocio.worldBound.yMax > vista.Pagina.contentViewport.worldBound.yMax + 0.5f)
                        Debug.LogError($"PriceMap: al 200 % con {ancho:F0} dp, «Negocio» no se ve ni desplazando ({vista.Negocio.worldBound}).");
                    pantalla.Atras();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                if (pantalla.TipoCuentaAbierta) cuentas.CancelarEleccion();
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Sin sesión, el avatar abre el perfil (historia 3.5) y su «Entrar o crear cuenta», la hoja de la cuenta.</summary>
        void AbrirEntradaCaptura()
        {
            pantalla.TocarAvatar();
            pantalla.Perfil?.PulsarEntrar();
        }

        /// <summary>
        /// Historia 3.5, parte 1: capturas "perfil-sin-cuenta", "perfil" (con cuenta de cliente), "perfil-cerrar", "perfil-borrar-1"
        /// y "perfil-borrar-2" (Google), con sus "-oscuro"; "perfil-borrar-2-correo" (con la contraseña mala) y, con el texto al
        /// 200 %, "perfil-200". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %,
        /// también con 360 dp de ancho y en cada paso. Cerrar sesión y borrar dejan la app sin cuenta con su aviso.
        /// </summary>
        IEnumerator Perfil()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para el perfil."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var confirmar = cuentasCaptura.ResponderConfirmar;
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            var anaConCorreo = new UsuarioCuenta(ana.Uid, ana.Nombre, ana.Correo); // la misma, con correo y contraseña
            void Entrar(UsuarioCuenta usuario)
            {
                PonerTipoCaptura(conTipo: true, XpCaptura);
                if (cuentas.Usuario != usuario) cuentasCaptura.Poner(usuario);
            }
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    // Sin cuenta: la invitación
                    if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.7f);
                    if (!pantalla.PerfilAbierto) { Debug.LogError("PriceMap: el avatar no abre el perfil."); yield break; }
                    ComprobarPerfil("sin cuenta" + sufijo, cabeEntera: true);
                    yield return Capturar("perfil-sin-cuenta" + sufijo);
                    Cerrar();

                    // Con cuenta de cliente, sus pasos
                    Entrar(ana);
                    yield return new WaitForSeconds(0.3f);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarPerfil("con cuenta" + sufijo, cabeEntera: true);
                    yield return Capturar("perfil" + sufijo);
                    foreach (var (paso, nombre) in new[] { (VistaPerfil.CerrarSesion, "perfil-cerrar"), (VistaPerfil.Borrar, "perfil-borrar-1"), (VistaPerfil.Confirmar, "perfil-borrar-2") })
                    {
                        if (paso != VistaPerfil.Confirmar) pantalla.Perfil.Ir(VistaPerfil.Perfil);
                        pantalla.Perfil.Ir(paso);
                        yield return new WaitForSeconds(0.6f);
                        ComprobarPerfil(paso + sufijo, cabeEntera: true);
                        yield return Capturar(nombre + sufijo);
                    }
                    Cerrar();
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con correo: la contraseña y su error
                cuentasCaptura.ResponderConfirmar = (_, __) => System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.NoCoinciden));
                Entrar(anaConCorreo);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Borrar);
                pantalla.Perfil.Ir(VistaPerfil.Confirmar);
                pantalla.Perfil.Contrasena.SetValueWithoutNotify("12345678");
                pantalla.Perfil.PulsarBorrar();
                yield return new WaitForSeconds(0.7f);
                if (!pantalla.Perfil.Aviso.text.Contains("contraseña")) Debug.LogError("PriceMap: no se ve el error de la contraseña al borrar.");
                ComprobarPerfil("correo con error", cabeEntera: true);
                yield return Capturar("perfil-borrar-2-correo");
                cuentasCaptura.ResponderConfirmar = confirmar;
                Cerrar();

                // Cerrar sesión y borrar: sin cuenta y con su aviso
                Entrar(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.CerrarSesion);
                pantalla.Perfil.PulsarCerrarSesion();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PerfilAbierto || cuentas.Usuario != null || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras cerrar sesión, perfil {pantalla.PerfilAbierto}, sesión {cuentas.Usuario != null}, aviso {pantalla.Toast.Visible}.");
                Entrar(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Borrar);
                pantalla.Perfil.Ir(VistaPerfil.Confirmar);
                pantalla.Perfil.PulsarBorrar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PerfilAbierto || cuentas.Usuario != null || almacenCaptura.Borrados.Count == 0 || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras borrar, perfil {pantalla.PerfilAbierto}, sesión {cuentas.Usuario != null}, borrados {almacenCaptura.Borrados.Count}, aviso {pantalla.Toast.Visible}.");
                yield return new WaitForSeconds(0.5f);

                // Con el texto del sistema al 200 %: cada paso se desplaza y lo de abajo se ve entero
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    Entrar(anaConCorreo);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.8f);
                    ComprobarPerfil($"al 200 % con {ancho:F0} dp", cabeEntera: false);
                    if (ancho == AnchoMovilDp) yield return Capturar("perfil-200");
                    foreach (var paso in new[] { VistaPerfil.CerrarSesion, VistaPerfil.Borrar, VistaPerfil.Confirmar })
                    {
                        if (paso != VistaPerfil.Confirmar) pantalla.Perfil.Ir(VistaPerfil.Perfil);
                        pantalla.Perfil.Ir(paso);
                        yield return new WaitForSeconds(0.5f);
                        ComprobarPerfil($"{paso} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        var pagina = paso == VistaPerfil.Borrar ? pantalla.Perfil.ContenidoBorrar : paso == VistaPerfil.Confirmar ? pantalla.Perfil.ContenidoConfirmar : null;
                        VisualElement ultimo = paso == VistaPerfil.Borrar ? pantalla.Perfil.CancelarBorrar
                            : paso == VistaPerfil.Confirmar ? pantalla.Perfil.CancelarConfirmar : pantalla.Perfil.CancelarCerrar;
                        if (pagina != null) pagina.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.3f);
                        float tope = pagina != null ? pagina.contentViewport.worldBound.yMax : pantalla.Perfil.worldBound.yMax;
                        if (ultimo.worldBound.yMax > tope + 0.5f)
                            Debug.LogError($"PriceMap: {paso} al 200 % con {ancho:F0} dp: «Cancelar» no se ve ni desplazando ({ultimo.worldBound}).");
                    }
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                cuentasCaptura.ResponderConfirmar = confirmar;
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        IEnumerator Preguntas()
        {
            if (pantalla?.Cuentas == null || pantalla.Capa == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan pantalla, cuentas, almacén, capa o tema en la captura de preguntas."); yield break; }
            PonerTipoCaptura(true); cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var servicio = pantalla.Cuentas?.Visitas; var aportes = pantalla.Cuentas?.Aportes;
            if (servicio == null || aportes == null || pantalla.Cuentas.Usuario == null)
            { Debug.LogError("PriceMap: faltan los servicios de preguntas en la captura."); yield break; }
            var campo = typeof(PantallaMapa).GetField("lugaresPreguntas", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var lugares = campo?.GetValue(pantalla) as ServicioLugares;
            var campoIndice = typeof(ServicioLugares).GetField("porId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var indice = lugares == null ? null : campoIndice?.GetValue(lugares) as Dictionary<string, Lugar>;
            if (indice == null)
            { Debug.LogError("PriceMap: faltan los campos de lugares en la captura de preguntas."); yield break; }
            var lugaresPendientes = pantalla.Capa.Marcadores.Select(m => m.Lugar).Where(l => !l.Publico).Take(3).ToArray();
            if (lugaresPendientes.Length < 3)
            { Debug.LogError("PriceMap: faltan lugares para la captura de pendientes."); yield break; }
            var rutasPendientes = new List<string>();
            void PonerPendientes(int cantidad)
            {
                foreach (var pendiente in rutasPendientes) almacenCaptura.Poner(pendiente, null);
                rutasPendientes.Clear();
                for (int i = 0; i < cantidad; i++)
                {
                    var creado = DateTime.UtcNow.AddHours(-2 - i);
                    var pendiente = new Visita(lugaresPendientes[i].Id, creado, EstadoVisita.Pendiente);
                    var documento = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + pendiente.Id;
                    rutasPendientes.Add(documento);
                    almacenCaptura.Poner(documento, new Dictionary<string, object> {
                        ["lugarId"] = pendiente.LugarId, ["estado"] = "pendiente", ["creado"] = creado, ["aporteHecho"] = false });
                }
            }
            FuentesPrecio Fuente(int precio) => new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(precio), "https://ejemplo.es", DateTime.UtcNow));
            var lugar = new Lugar("preguntas-captura", "Clínica Areas", "Clínica", Plantilla.ServicioLocal, PantallaMapa.VistaInicial, conceptos: new[] {
                new Concepto("sesion", "", "Sesión de fisioterapia", "sesión", Fuente(4000), new[] {
                    new Variante("sesion@con-bono", CondicionVariante.DeCliente("con-bono"), Fuente(3500)) }),
                new Concepto("consulta", "", "Primera consulta", "consulta", new FuentesPrecio(Plantilla.ServicioLocal)) });
            indice[lugar.Id] = lugar;
            var visita = new Visita(lugar.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string ruta = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visita.Id;
            void Abrir()
            {
                almacenCaptura.Poner(ruta, new Dictionary<string, object> { ["lugarId"] = lugar.Id, ["estado"] = "pendiente", ["creado"] = visita.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visita.Id);
            }
            // 4.6: un bar (hostelería) con su visita para el paso de los tramos.
            var bar = new Lugar("tramos-captura", "Bar Cachón", "Bar", Plantilla.Hosteleria, PantallaMapa.VistaInicial);
            indice[bar.Id] = bar;
            var visitaBar = new Visita(bar.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string rutaBar = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visitaBar.Id;
            void AbrirBar()
            {
                almacenCaptura.Poner(rutaBar, new Dictionary<string, object> { ["lugarId"] = bar.Id, ["estado"] = "pendiente", ["creado"] = visitaBar.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visitaBar.Id);
            }
            // 4.7b: un sitio de servicios sin conceptos, con sugeridos del catálogo.
            var pionero = new Lugar("pionero-captura", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, PantallaMapa.VistaInicial);
            indice[pionero.Id] = pionero;
            var visitaPionero = new Visita(pionero.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string rutaPionero = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visitaPionero.Id;
            void AbrirPionero()
            {
                almacenCaptura.Poner(rutaPionero, new Dictionary<string, object> { ["lugarId"] = pionero.Id, ["estado"] = "pendiente", ["creado"] = visitaPionero.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visitaPionero.Id);
            }
            // 4.10c: aportes públicos de «Sesión de fisioterapia» (42 € ×3, 40 € ×2, 38 €, 45 €) solo durante su captura
            var rutasPastillas = new List<string>();
            void PonerAportesPastillas(bool poner)
            {
                foreach (var r in rutasPastillas) almacenCaptura.Poner(r, null);
                rutasPastillas.Clear();
                if (!poner) return;
                int[] importes = { 4200, 4200, 4200, 4000, 4000, 3800, 4500 };
                for (int i = 0; i < importes.Length; i++)
                {
                    string r = AportesPublicosAlmacen.Coleccion(lugar.Id) + "/pastilla" + i;
                    rutasPastillas.Add(r);
                    almacenCaptura.Poner(r, new Dictionary<string, object> { ["lugarId"] = lugar.Id, ["conceptoId"] = "sesion",
                        ["forma"] = "fijo", ["importeCent"] = importes[i], ["creado"] = DateTime.UtcNow.AddDays(-1 - i) });
                }
            }
            try
            {
                foreach (bool oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    PonerPendientes(1);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-una" + sufijo);
                    pantalla.AbrirPendientes();
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta" + sufijo);
                    pantalla.Atras(); PonerPendientes(3);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-tres" + sufijo);
                    pantalla.AbrirPendientes();
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-lista" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-lista-200" + sufijo);
                    var lista = pantalla.PendientesVista;
                    lista.Lista.ScrollTo(lista.Nota); yield return new WaitForSeconds(.3f);
                    if (lista.Nota.worldBound.yMax > lista.Lista.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: no se puede alcanzar el final de pendientes al 200 %.");
                    yield return Capturar("preguntas-lista-200-final" + sufijo);
                    pantalla.Atras(); RestaurarAnchoYFuente(); PonerPendientes(0);
                    Abrir(); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-has-ido" + sufijo);
                    aportes.HasIdo(true); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-que-usaste" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-que-usaste-200" + sufijo);
                    var vista = pantalla.PreguntaVista; var ultimo = vista.Botones.Last().boton;
                    vista.Contenido.ScrollTo(ultimo); yield return new WaitForSeconds(.3f);
                    if (ultimo.worldBound.yMax > vista.Contenido.contentViewport.worldBound.yMax + 1f) Debug.LogError("PriceMap: final de opciones inaccesible al 200 %.");
                    yield return Capturar("pregunta-que-usaste-200-final" + sufijo); RestaurarAnchoYFuente();
                    aportes.Elegir("sesion"); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-te-costo" + sufijo);
                    aportes.OtroPrecio(); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio" + sufijo);
                    // 4.10c: aportes inventados solo en la captura → pastillas encima de la regla; se toca la primera (en
                    // oscuro, 40 €: cuenta también el 40 € que confirmó la vuelta en claro)
                    PonerAportesPastillas(true); yield return new WaitForSeconds(.8f);
                    var conPastillas = pantalla.PreguntaVista;
                    if (conPastillas?.Pastillas.Count != 3) Debug.LogError("PriceMap: el paso «otro precio» no tiene tres pastillas.");
                    else
                    {
                        conPastillas.ElegirPastilla(0); yield return new WaitForSeconds(.3f);
                        if (conPastillas.Aviso.worldBound.yMax > conPastillas.RotuloPastillas.worldBound.yMin + 1f
                            || conPastillas.RotuloPastillas.worldBound.yMax > conPastillas.FilaPastillas.worldBound.yMin + 1f
                            || conPastillas.FilaPastillas.worldBound.yMax > conPastillas.Regla.worldBound.yMin + 1f)
                            Debug.LogError("PriceMap: las pastillas se solapan con el texto de ayuda o con la regla.");
                        if (conPastillas.Pastillas.Any(p => p.worldBound.height < 44f - .5f)) Debug.LogError("PriceMap: pastilla menor de 44 dp.");
                        if (!conPastillas.PastillaElegida(0) || conPastillas.Valor != conPastillas.Aportados[0].ImporteCent)
                            Debug.LogError("PriceMap: tocar la pastilla no pone su importe.");
                    }
                    yield return Capturar("pregunta-pastillas" + sufijo);
                    PonerAportesPastillas(false); yield return new WaitForSeconds(.3f);
                    var precio = pantalla.PreguntaVista;
                    precio.EditarPrecio(); precio.Campo.value = "14,5";
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-teclado" + sufijo);
                    precio.Campo.value = "0";
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-aviso" + sufijo);
                    precio.Campo.value = "14,5"; precio.TerminarEdicion();
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-200" + sufijo);
                    precio.Contenido.ScrollTo(precio.Enviar); yield return new WaitForSeconds(.3f);
                    if (precio.Enviar.worldBound.yMax > precio.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: Enviar precio inaccesible al 200 %.");
                    yield return Capturar("pregunta-otro-precio-200-final" + sufijo);
                    RestaurarAnchoYFuente(); aportes.Atras();
                    var envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("pregunta-gracias" + sufijo);
                    pantalla.RecompensaVista?.Cerrar();
                    // XP previa al envío: la cuenta se actualiza al confirmar el lote.
                    almacenCaptura.Poner("usuarios/" + pantalla.Cuentas.Usuario.Uid, new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 140L });
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("recompensa-nivel" + sufijo);
                    pantalla.RecompensaVista?.Cerrar();
                    // Se deja el lote sin respuesta hasta después de la captura sin conexión.
                    var pendienteRecompensa = new System.Threading.Tasks.TaskCompletionSource<Resultado<bool>>();
                    almacenCaptura.ResponderLote = () => pendienteRecompensa.Task;
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("recompensa-sin-conexion" + sufijo);
                    pantalla.RecompensaVista?.Cerrar(); pendienteRecompensa.SetResult(Resultado<bool>.Exito(true));
                    almacenCaptura.ResponderLote = null;
                    foreach (var escritura in almacenCaptura.Escrituras.Where(e => e.ruta.StartsWith(AportesPublicosAlmacen.Coleccion(pionero.Id) + "/")).ToArray())
                        almacenCaptura.Poner(escritura.ruta, null);
                    AbrirPionero(); aportes.HasIdo(true);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero" + sufijo);
                    var pioneroVista = pantalla.PreguntaVista;
                    if (pioneroVista == null || pioneroVista.Sugeridos.Count == 0 || aportes.Flujo?.Paso != PasoPregunta.Pionero)
                    {
                        Debug.LogError("PriceMap: faltan sugeridos o la hoja de pionero no está en Pionero.");
                    }
                    else
                    {
                        EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                        EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                        yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero-lista-200" + sufijo);
                        var ultimoPionero = pioneroVista.Sugeridos.Last();
                        pioneroVista.Contenido.ScrollTo(ultimoPionero); yield return new WaitForSeconds(.3f);
                        if (ultimoPionero.worldBound.yMax > pioneroVista.Contenido.contentViewport.worldBound.yMax + 1f)
                            Debug.LogError("PriceMap: último sugerido pionero inaccesible al 200 %.");
                        yield return Capturar("pregunta-pionero-lista-200-final" + sufijo); RestaurarAnchoYFuente();
                        aportes.ElegirSugerido(aportes.Flujo.Sugeridos[0].Id); yield return new WaitForSeconds(.5f);
                    yield return Capturar("pregunta-pionero-precio" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero-200" + sufijo);
                    var pioneroEnviar = pantalla.PreguntaVista.Enviar;
                    pantalla.PreguntaVista.Contenido.ScrollTo(pioneroEnviar); yield return new WaitForSeconds(.3f);
                    if (pioneroEnviar.worldBound.yMax > pantalla.PreguntaVista.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: Enviar precio pionero inaccesible al 200 %.");
                    yield return Capturar("pregunta-pionero-200-final" + sufijo); RestaurarAnchoYFuente();
                    var envioPionero = aportes.EnviarOtro(1400); yield return new WaitUntil(() => envioPionero.IsCompleted);
                    if (pantalla.RecompensaVista == null)
                        Debug.LogError("PriceMap: falta la recompensa del pionero.");
                    yield return new WaitForSeconds(.8f); yield return Capturar("pregunta-pionero-gracias" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("recompensa-200" + sufijo);
                    var premio = pantalla.RecompensaVista;
                    if (premio != null)
                    {
                        premio.Contenido.ScrollTo(premio.Xp); yield return new WaitForSeconds(.3f);
                        if (premio.Contenido.worldBound.yMax > premio.Volver.worldBound.yMin + 1f)
                            Debug.LogError("PriceMap: la recompensa se solapa con Volver al mapa al 200 %.");
                        yield return Capturar("recompensa-200-final" + sufijo);
                        premio.Cerrar();
                    }
                    RestaurarAnchoYFuente();
                    }
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    almacenCaptura.ResponderLote = () => System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-caducada" + sufijo);
                    aportes.MasTarde(); almacenCaptura.ResponderLote = null;
                    AbrirBar(); aportes.HasIdo(true);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos" + sufijo);
                    var tramos = pantalla.PreguntaVista;
                    if (tramos?.Tramos.Count != 5) Debug.LogError("PriceMap: faltan los tramos de hostelería.");
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos-200" + sufijo);
                    var ultimoTramo = pantalla.PreguntaVista.Tramos.Last();
                    pantalla.PreguntaVista.Contenido.ScrollTo(ultimoTramo); yield return new WaitForSeconds(.3f);
                    if (ultimoTramo.worldBound.yMax > pantalla.PreguntaVista.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: último tramo inaccesible al 200 %.");
                    yield return Capturar("pregunta-tramos-200-final" + sufijo); RestaurarAnchoYFuente();
                    var lote = new System.Threading.Tasks.TaskCompletionSource<Resultado<bool>>();
                    almacenCaptura.ResponderLote = () => lote.Task;
                    var envioTramo = aportes.ElegirTramo(2);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos-enviando" + sufijo);
                    lote.SetResult(Resultado<bool>.Exito(true));
                    yield return new WaitUntil(() => envioTramo.IsCompleted);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-valorar" + sufijo);
                    var valoracion = pantalla.PreguntaVista;
                    valoracion.Puntuar("calidad", 4); valoracion.Puntuar("servicio", 5);
                    if (!oscuro)
                    {
                        yield return new WaitForSeconds(.3f); yield return Capturar("pregunta-valorar-puntuada");
                        EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                        EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                        yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-valorar-200");
                        valoracion.Contenido.ScrollTo(valoracion.MasTarde); yield return new WaitForSeconds(.3f);
                        if (valoracion.MasTarde.worldBound.yMax > valoracion.Contenido.contentViewport.worldBound.yMax + 1f)
                            Debug.LogError("PriceMap: Saltar valoración inaccesible al 200 %.");
                        yield return Capturar("pregunta-valorar-200-final"); RestaurarAnchoYFuente();
                    }
                    almacenCaptura.ResponderLote = null; aportes.MasTarde(); pantalla.RecompensaVista?.Cerrar();
                }
            }
            finally
            {
                PonerAportesPastillas(false);
                pantalla.RecompensaVista?.Cerrar();
                aportes.MasTarde(); almacenCaptura.ResponderLote = null; almacenCaptura.Poner(ruta, null);
                almacenCaptura.Poner(rutaBar, null); almacenCaptura.Poner(rutaPionero, null); indice.Remove(bar.Id); indice.Remove(pionero.Id);
                PonerPendientes(0);
                indice.Remove(lugar.Id); RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
            }
        }

        /// <summary>
        /// Historia 4.10, parte 2, capturas "ficha-clientes" (+"-oscuro") y "ficha-sugerido" (+"-oscuro"): aportes públicos
        /// en el almacén de la captura. Un bar (Bar Cachón, con una carta de prueba: ningún bar de los datos tiene conceptos)
        /// con 4 tramos («Gasto por persona», primera fila) y 3 aportes del menú; ChemaBarber con 3 aportes de «Corte de pelo».
        /// </summary>
        IEnumerator Clientes()
        {
            if (pantalla?.Capa == null || pantalla.Ficha == null || almacenCaptura == null || pantalla.AportesLugares == null)
            { Debug.LogError("PriceMap: sin ficha o sin aportes en tiempo real que capturar."); yield break; }
            var barReal = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "bar-cachon");
            var barberia = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "chemabarber");
            if (barReal == null || barberia == null) { Debug.LogError("PriceMap: faltan Bar Cachón o ChemaBarber."); yield break; }
            var hoy = DateTime.UtcNow;
            var bar = new Lugar(barReal.Id, barReal.Nombre, barReal.Tipo, barReal.Plantilla, barReal.Posicion, barReal.Direccion,
                conceptos: new[] { new Concepto("menu-del-dia", "", "Menú del día", "persona",
                    new FuentesPrecio(Plantilla.Hosteleria, new PrecioWeb(ValorPrecio.Fijo(1200), "https://ejemplo.es/carta", hoy.Date.AddDays(-30)))) });
            var rutas = new List<string>();
            void Aporte(string lugar, Dictionary<string, object> campos)
            {
                string ruta = AportesPublicosAlmacen.Coleccion(lugar) + "/captura" + rutas.Count;
                campos["lugarId"] = lugar;
                campos["creado"] = hoy.AddDays(-1 - rutas.Count % 5);
                rutas.Add(ruta);
                almacenCaptura.Poner(ruta, campos);
            }
            void Tramo(int min, int? max) => Aporte(bar.Id, new Dictionary<string, object>
                { ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = min, ["maxCent"] = max });
            void Fijo(string lugar, string concepto, int cent) => Aporte(lugar, new Dictionary<string, object>
                { ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent });
            Tramo(1000, 2000); Tramo(1000, 2000); Tramo(2000, 3000); Tramo(3000, 5000);
            Fijo(bar.Id, "menu-del-dia", 1300); Fijo(bar.Id, "menu-del-dia", 1350); Fijo(bar.Id, "menu-del-dia", 1400);
            Fijo(barberia.Id, "corte-de-pelo", 1000); Fijo(barberia.Id, "corte-de-pelo", 1200); Fijo(barberia.Id, "corte-de-pelo", 1200);
            var temaAntes = tema.Actual;
            try
            {
                foreach (var (lugar, nombre) in new[] { (bar, "ficha-clientes"), (barberia, "ficha-sugerido") })
                    foreach (var oscuro in new[] { false, true })
                    {
                        if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                        mapa.Centrar(lugar.Posicion);
                        pantalla.AbrirFicha(lugar);
                        yield return new WaitForSeconds(1f);
                        yield return new WaitForEndOfFrame();
                        var ficha = pantalla.Ficha;
                        foreach (var f in ficha.Filas)
                            Debug.Log($"PriceMap:   {nombre}: {f.Nombre.text} | {f.Precio.text} | {f.Origen.text}");
                        if (lugar == bar)
                        {
                            var primera = ficha.Filas.FirstOrDefault();
                            if (primera?.Nombre.text != Textos.T(ClavesTexto.FichaGastoPersona)
                                || primera.Origen.text != Textos.T(ClavesTexto.FichaOrigenClientes, "4"))
                                Debug.LogError("PriceMap: la primera fila del bar no es «Gasto por persona» según 4 clientes.");
                            if (ficha.Fila("menu-del-dia")?.Origen.text != Textos.T(ClavesTexto.FichaOrigenClientes, "3"))
                                Debug.LogError("PriceMap: el menú del bar no va según 3 clientes.");
                        }
                        else if (ficha.Fila("corte-de-pelo")?.Nombre.text != "Corte de pelo")
                            Debug.LogError("PriceMap: ChemaBarber no tiene la fila «Corte de pelo».");
                        SolapesFicha(nombre);
                        yield return Capturar(nombre + (oscuro ? "-oscuro" : ""));
                        pantalla.CerrarFicha();
                        yield return new WaitForSeconds(0.5f);
                    }
            }
            finally
            {
                pantalla.CerrarFicha();
                foreach (var ruta in rutas) almacenCaptura.Poner(ruta, null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        IEnumerator Favoritos()
        {
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var servicio = pantalla.Cuentas.Favoritos;
            var lugares = pantalla.Capa.Marcadores.Select(m => m.Lugar).Take(5).ToArray();
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            foreach (var lugar in lugares) servicio.Guardar(lugar.Id);
            servicio.Guardar(clinica.Id);
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.6f);
                    SolapesFicha("favoritos");
                    if (pantalla.Ficha.BotonFavorito.worldBound.width < 48f) Debug.LogError("PriceMap: favorito menor de 48 dp.");
                    yield return Capturar("favoritos" + (oscuro ? "-oscuro" : ""));
                    pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                    yield return new WaitForSeconds(0.6f);
                    var seccion = pantalla.Buscador.Favoritos;
                    if (seccion.resolvedStyle.display != DisplayStyle.Flex || !(seccion.resolvedStyle.height > 0))
                        Debug.LogError("PriceMap: la sección de favoritos no está a la vista.");
                    if (pantalla.Buscador.Favoritos.Filas.Count != 3) Debug.LogError("PriceMap: favoritos no muestra tres filas.");
                    yield return Capturar("favoritos-buscador" + (oscuro ? "-oscuro" : ""));
                    pantalla.PlegarBuscador();
                }
                var puntoFavorito = new Coordenada(clinica.Posicion.Latitud + .0001, clinica.Posicion.Longitud);
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    pantalla.AbrirPunto(puntoFavorito);
                    pantalla.Ficha.PonerDireccionPunto(new Direccion("Calle Ancha, 10", "Sanlúcar de Barrameda", puntoFavorito, "Calle Ancha", "10"));
                    pantalla.Ficha.BotonFavorito.Pulsar();
                    yield return new WaitForSeconds(.6f);
                    yield return Capturar("favorito-punto-nombre" + (oscuro ? "-oscuro" : ""));
                    pantalla.Atras();
                }
                pantalla.Ficha.BotonFavorito.Pulsar();
                pantalla.NombreFavorito.Campo.value = "Casa de mamá";
                pantalla.NombreFavorito.Guardar();
                float limitePunto = Time.realtimeSinceStartup + 5f;
                yield return new WaitUntil(() => servicio.Favoritos.Any(f => f.EsPunto) || Time.realtimeSinceStartup > limitePunto);
                var guardado = servicio.Favoritos.FirstOrDefault(f => f.EsPunto);
                if (guardado == null) Debug.LogError("PriceMap: el punto favorito no se ha guardado.");
                else
                {
                    pantalla.CerrarFicha();
                    pantalla.Buscador.Favoritos.Alternar(); // todas las filas, con el punto
                    foreach (var oscuro in new[] { false, true })
                    {
                        if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                        pantalla.AbrirFavorito(new ElementoFavorito(guardado));
                        yield return new WaitForSeconds(.6f);
                        yield return Capturar("favorito-punto-ficha" + (oscuro ? "-oscuro" : ""));
                        pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                        yield return new WaitForSeconds(.6f);
                        yield return Capturar("favoritos-buscador-puntos" + (oscuro ? "-oscuro" : ""));
                        pantalla.PlegarBuscador();
                    }
                    pantalla.Buscador.Favoritos.Alternar();
                }
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirFicha(clinica);
                servicio.Quitar(clinica.Id);
                yield return Capturar("favoritos-quitado");
                pantalla.Toast.PulsarAccion();
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.6f);
                SolapesFicha("favoritos al 200 %");
                yield return Capturar("favoritos-200");
                pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                yield return new WaitForSeconds(0.6f);
                yield return Capturar("favoritos-buscador-200");
                pantalla.PlegarBuscador(); pantalla.AbrirPunto(puntoFavorito);
                pantalla.Ficha.BotonFavorito.Pulsar();
                pantalla.NombreFavorito.Campo.value = "Casa de mamá";
                yield return new WaitForSeconds(.6f);
                yield return Capturar("favorito-punto-nombre-200");
                pantalla.Atras();
            }
            finally
            {
                pantalla.CerrarFicha(); pantalla.PlegarBuscador();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
            }
        }

        /// <summary>
        /// Historia 3.5, parte 2: capturas "ajustes" (tema Sistema, arriba), "ajustes-abajo" (desplazada al final),
        /// "ajustes-oscuro" (tema Oscuro), "ajustes-aviso" (el aviso de privacidad) y, con el texto al 200 %, "ajustes-200"
        /// (también comprobada con 360 dp). Se abre desde el perfil sin cuenta; en cada una, que ningún texto se corta ni se
        /// sale, que los botones llegan a 48 dp y que las siete secciones van en su orden. El tema se devuelve como estaba.
        /// </summary>
        IEnumerator Ajustes()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null) { Debug.LogError("PriceMap: no hay cuentas para abrir el perfil y los ajustes."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var preferenciaTemaGuardada = tema.Preferencia;
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            bool Abrir()
            {
                if (cuentas.Usuario != null) cuentasCaptura?.Poner(null);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.AjustesFila)?.Pulsar();
                if (pantalla.AjustesAbiertos) return true;
                Debug.LogError("PriceMap: «Ajustes de la app» no abre los ajustes.");
                return false;
            }
            try
            {
                foreach (var (preferencia, sufijo) in new[] { (PreferenciaTema.Sistema, ""), (PreferenciaTema.Oscuro, "-oscuro") })
                {
                    tema.Elegir(preferencia);
                    yield return new WaitForSeconds(1f);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Ajustes.Tema.Elegida != (int)preferencia) Debug.LogError($"PriceMap: Ajustes no marca el tema {preferencia}.");
                    ComprobarAjustes("arriba" + sufijo);
                    yield return Capturar("ajustes" + sufijo);
                    if (sufijo == "")
                    {
                        pantalla.Ajustes.Contenido.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.4f);
                        yield return Capturar("ajustes-abajo");
                        pantalla.Ajustes.Ir(VistaAjustes.Aviso);
                        yield return new WaitForSeconds(0.6f);
                        ComprobarAjustes("aviso");
                        yield return Capturar("ajustes-aviso");
                        pantalla.Atras();
                        if (!pantalla.AjustesAbiertos || pantalla.Ajustes.Vista != VistaAjustes.Ajustes)
                            Debug.LogError("PriceMap: atrás en el aviso no vuelve a Ajustes.");
                    }
                    pantalla.Atras();
                    if (pantalla.AjustesAbiertos || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en Ajustes no vuelve al perfil.");
                    Cerrar();
                }
                tema.Elegir(PreferenciaTema.Sistema);
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: los segmentados en columna y nada cortado
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    ComprobarAjustes($"al 200 % con {ancho:F0} dp");
                    if (ancho == AnchoMovilDp) yield return Capturar("ajustes-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                RestaurarAnchoYFuente();
                tema.Elegir(preferenciaTemaGuardada);
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 5.1, parte 2: la tienda de un cliente con 120 monedas (nada comprado), en claro ("tienda") y oscuro
        /// ("tienda-oscuro"), la hoja de comprar la discontinua ("tienda-comprar"), al 200 % ("tienda-200") y la recompensa
        /// con «Ir a la tienda» ("tienda-recompensa").
        /// </summary>
        IEnumerator Tienda()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la tienda."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            bool Abrir()
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura, ["monedas"] = 120L });
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.TiendaFila)?.Pulsar();
                if (pantalla.TiendaAbierta) return true;
                Debug.LogError("PriceMap: la fila «Tienda» no abre la tienda.");
                return false;
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Tienda.SaldoTexto.text != "120") Debug.LogError($"PriceMap: la tienda enseña {pantalla.Tienda.SaldoTexto.text} monedas y no 120.");
                    ComprobarTienda("tienda" + sufijo);
                    yield return Capturar("tienda" + sufijo);
                    if (sufijo == "")
                    {
                        pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                        yield return new WaitForSeconds(0.6f);
                        if (pantalla.Tienda.Vista != VistaTienda.Confirmar) Debug.LogError("PriceMap: «Comprar · 100» no abre la hoja.");
                        ComprobarTienda("comprar");
                        yield return Capturar("tienda-comprar");
                        pantalla.Atras();
                        if (!pantalla.TiendaAbierta || pantalla.Tienda.Vista != VistaTienda.Tienda) Debug.LogError("PriceMap: atrás en la hoja no vuelve a la tienda.");
                    }
                    pantalla.Atras();
                    if (pantalla.TiendaAbierta || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la tienda no vuelve al perfil.");
                    Cerrar();
                    if (sufijo == "")
                    {
                        // La recompensa con «Ir a la tienda» debajo de «Volver al mapa»; el botón lleva a la tienda
                        typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 0L });
                        yield return new WaitForSeconds(0.8f);
                        var recompensa = pantalla.RecompensaVista;
                        if (recompensa?.IrATienda == null) Debug.LogError("PriceMap: la recompensa no tiene «Ir a la tienda».");
                        else
                        {
                            yield return Capturar("tienda-recompensa");
                            recompensa.PulsarTienda();
                            yield return new WaitForSeconds(0.4f);
                            if (!pantalla.TiendaAbierta || !pantalla.PerfilAbierto || pantalla.RecompensaVista != null)
                                Debug.LogError("PriceMap: «Ir a la tienda» no cierra la recompensa y abre la tienda encima del perfil.");
                            Cerrar();
                        }
                        pantalla.RecompensaVista?.Cerrar();
                    }
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: una tarjeta por fila y nada cortado
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    ComprobarTienda($"al 200 % con {ancho:F0} dp");
                    if (ancho == AnchoMovilDp) yield return Capturar("tienda-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 6.1: «Tu actividad» (maqueta B del 02/12/2026), desde el perfil de un cliente: con cuatro aportes (confirmación,
        /// otro precio, pionero y un tramo) en «Aportes» ("actividad", "-oscuro"), sin ninguno ("actividad-vacia") y con el texto
        /// al 200 % ("actividad-200").
        /// </summary>
        IEnumerator Actividad()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la actividad."); yield break; }
            if (cuentas.Actividad == null) { Debug.LogError("PriceMap: no hay ServicioActividad en la captura."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            string Ruta(int i) => ServicioCuentas.RutaUsuario(ana.Uid) + "/" + AportesFirestore.ColeccionAportes + "/a" + i.ToString("D19");
            void Aporte(int i, string lugar, string concepto, int cent, string tipo, double minutos) =>
                almacenCaptura.Poner(Ruta(i), new Dictionary<string, object>
                {
                    ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["tipo"] = tipo,
                    ["creado"] = DateTime.UtcNow.AddMinutes(-minutos), ["visitaId"] = lugar + "_20261201",
                });
            void Datos(bool con)
            {
                for (int i = 1; i <= 4; i++) almacenCaptura.Poner(Ruta(i), null);
                if (!con) return;
                const string lugar = "bar-cachon";
                Aporte(1, lugar, "cafe", 250, "confirmacion", 20);
                almacenCaptura.Poner(Ruta(2), new Dictionary<string, object>
                {
                    ["lugarId"] = lugar, ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = 2000,
                    ["creado"] = DateTime.UtcNow.AddHours(-26), ["visitaId"] = lugar + "_20261130",
                });
                Aporte(3, lugar, "menu-del-dia", 1200, "pionero", 60 * 24 * 4);
                Aporte(4, lugar, "cafe", 275, "distinto", 60 * 24 * 12);
            }
            void Cerrar() { for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras(); }
            bool Abrir(bool con)
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura });
                Datos(con);
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.ActividadFila)?.Pulsar();
                if (pantalla.ActividadAbierta) return true;
                Debug.LogError("PriceMap: la fila «Ver mi actividad» no abre la actividad.");
                return false;
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir(true)) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Actividad.FilasAportes.Count != 4) Debug.LogError($"PriceMap: la actividad enseña {pantalla.Actividad.FilasAportes.Count} aportes y no 4.");
                    yield return Capturar("actividad" + sufijo);
                    if (sufijo == "")
                    {
                        Cerrar();
                        if (!Abrir(false)) yield break;
                        yield return new WaitForSeconds(0.6f);
                        if (pantalla.Actividad.Vacio == null) Debug.LogError("PriceMap: la actividad sin aportes no enseña su texto.");
                        yield return Capturar("actividad-vacia");
                    }
                    pantalla.Atras();
                    if (pantalla.ActividadAbierta || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la actividad no vuelve al perfil.");
                    Cerrar();
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir(true)) yield break;
                    yield return new WaitForSeconds(0.8f);
                    if (ancho == AnchoMovilDp) yield return Capturar("actividad-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                Datos(false);
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 5.4: la reputación (maqueta A del 02/12/2026). Fiable con 12 aportes: el perfil con su etiqueta
        /// ("reputacion", "-oscuro"), la hoja de detalle ("reputacion-hoja", "-oscuro"), la recompensa que sube de Nueva a
        /// Fiable ("reputacion-recompensa", "-oscuro") y, con el texto al 200 %, el perfil y la hoja ("reputacion-200",
        /// "reputacion-hoja-200").
        /// </summary>
        IEnumerator Reputacion()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la reputación."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            void Cerrar() { for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras(); }
            bool Abrir()
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura, [AportesFirestore.CampoAportes] = 12L });
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                var etiqueta = pantalla.Perfil?.Reputacion;
                if (etiqueta != null && etiqueta.style.display.value != DisplayStyle.None && etiqueta.Reputacion == Dominio.Reputacion.Fiable) return true;
                Debug.LogError("PriceMap: el perfil no enseña la reputación Fiable.");
                return false;
            }
            void Comprobar(string caso, VisualElement vista)
            {
                int malos = 0; string ejemplo = "-";
                void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
                int textos = RevisarTextos(vista, Mal);
                var e = pantalla.Perfil?.Reputacion;
                if (e != null && e.style.display.value != DisplayStyle.None && e.worldBound.xMax > pantalla.Perfil.worldBound.xMax + 0.5f) Mal("la etiqueta se sale");
                Debug.Log($"PriceMap: reputación ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la reputación ({caso}) tiene {malos} fallos: {ejemplo}");
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    Comprobar("perfil" + sufijo, pantalla.Perfil);
                    yield return Capturar("reputacion" + sufijo);
                    pantalla.Perfil.Reputacion.Pulsar();
                    yield return new WaitForSeconds(0.5f);
                    if (pantalla.Perfil.Vista != VistaPerfil.Reputacion) { Debug.LogError("PriceMap: la etiqueta no abre la hoja."); yield break; }
                    Comprobar("hoja" + sufijo, pantalla.Perfil);
                    yield return Capturar("reputacion-hoja" + sufijo);
                    pantalla.Atras();
                    if (pantalla.Perfil.Vista != VistaPerfil.Perfil || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la hoja no vuelve al perfil.");
                    Cerrar();
                    // La recompensa del aporte que lleva de 4 a 5 aportes: «¡Ahora eres Fiable!»
                    typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 4L });
                    yield return new WaitForSeconds(0.8f);
                    var recompensa = pantalla.RecompensaVista;
                    if (recompensa == null || recompensa.Asciende != Dominio.Reputacion.Fiable) Debug.LogError("PriceMap: la recompensa no avisa de que ahora eres Fiable.");
                    else
                    {
                        Debug.Log($"PriceMap: reputación (recompensa{sufijo}): {recompensa.Anuncio}");
                        yield return Capturar("reputacion-recompensa" + sufijo);
                    }
                    pantalla.RecompensaVista?.Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: la etiqueta y la hoja sin cortes
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    Comprobar($"perfil al 200 % con {ancho:F0} dp", pantalla.Perfil);
                    if (ancho == AnchoMovilDp) yield return Capturar("reputacion-200");
                    pantalla.Perfil.Reputacion.Pulsar();
                    yield return new WaitForSeconds(0.6f);
                    Comprobar($"hoja al 200 % con {ancho:F0} dp", pantalla.Perfil);
                    if (ancho == AnchoMovilDp) yield return Capturar("reputacion-hoja-200");
                    Cerrar();
                    // La tarjeta «¡Ahora eres Fiable!» de la recompensa, con la misma comprobación de texto cortado
                    typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 4L });
                    yield return new WaitForSeconds(0.8f);
                    if (pantalla.RecompensaVista == null) Debug.LogError("PriceMap: no sale la recompensa al 200 %.");
                    else
                    {
                        Comprobar($"recompensa al 200 % con {ancho:F0} dp", pantalla.RecompensaVista);
                        var tarjeta = pantalla.RecompensaVista.TarjetaReputacion;
                        if (tarjeta.worldBound.xMin < pantalla.RecompensaVista.worldBound.xMin - 0.5f || tarjeta.worldBound.xMax > pantalla.RecompensaVista.worldBound.xMax + 0.5f)
                            Debug.LogError($"PriceMap: la tarjeta de la reputación se sale al 200 % con {ancho:F0} dp.");
                        if (ancho == AnchoMovilDp) yield return Capturar("reputacion-recompensa-200");
                        pantalla.RecompensaVista.Cerrar();
                    }
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                pantalla.RecompensaVista?.Cerrar();
                Cerrar();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 5.2: lo equipado en la tienda, en el mapa (maqueta del 02/12/2026). A pie en la Plaza del Cabildo, el
        /// círculo y el cono dorados ("cosmetico-pie") y neón con halo en oscuro ("cosmetico-pie-oscuro"); navegando en coche
        /// a Clínica Areas, la flecha dorada ("cosmetico-coche") y neón con halo en oscuro ("cosmetico-coche-oscuro"); con la
        /// misma ruta, la línea dorada ("cosmetico-ruta-dorada") y discontinua ("cosmetico-ruta-discontinua", también
        /// "-oscuro"). Lo equipado llega como desde otro dispositivo (el documento de la cuenta cambia): la ruta no se quita.
        /// </summary>
        IEnumerator Cosmeticos()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            var marcador = pantalla?.MarcadorPosicion;
            if (cuentas?.Progreso == null || cuentasCaptura == null || almacenCaptura == null || lugar == null || pantalla.Navegacion == null
                || ubicacionCaptura == null || camara == null || marcador == null)
            { Debug.LogError("PriceMap: no se pueden capturar los cosméticos."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            var rutaUsuario = ServicioCuentas.RutaUsuario(ana.Uid);
            var compras = new Dictionary<string, object>();
            foreach (var id in new[] { CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaDorada, CatalogoCosmeticos.RutaDiscontinua })
                compras[id] = DateTime.UtcNow;
            // Como desde otro dispositivo: cambia el documento de la cuenta
            void Equipar(string posicion, string ruta) =>
                almacenCaptura.Poner(rutaUsuario, new Dictionary<string, object>
                {
                    ["tipo"] = "cliente", ["xp"] = XpCaptura, ["monedas"] = 0L, ["compras"] = compras,
                    ["equipados"] = new Dictionary<string, object> { ["posicion"] = posicion, ["ruta"] = ruta },
                });
            void Comprobar(string caso, string posicion, string ruta)
            {
                Debug.Log($"PriceMap: cosméticos ({caso}): posición {marcador.Aspecto} (punto {marcador.Punto.resolvedStyle.backgroundColor}, flecha {marcador.Flecha.resolvedStyle.color}, " +
                          $"halo {marcador.Halo.resolvedStyle.display} {marcador.Halo.resolvedStyle.width:F0} dp); ruta {mapa.AspectoRuta} (discontinua {mapa.RutaDiscontinua})");
                if (marcador.Aspecto != posicion) Debug.LogError($"PriceMap: ({caso}) la posición lleva {marcador.Aspecto} y no {posicion}.");
                if (mapa.AspectoRuta != ruta) Debug.LogError($"PriceMap: ({caso}) la ruta lleva {mapa.AspectoRuta} y no {ruta}.");
                bool halo = marcador.Halo.resolvedStyle.display != DisplayStyle.None;
                if (halo != (posicion == CatalogoCosmeticos.PosicionNeon)) Debug.LogError($"PriceMap: ({caso}) el halo neón no está como debe.");
            }
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                Equipar(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                camara.inclinacion = 50f;
                camara.giro = -15f;
                camara.distancia = 300f;
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                if (!marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: a pie no se ven el círculo y el cono.");
                Comprobar("a pie", CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-pie");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("a pie, oscuro", CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-pie-oscuro");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                camara.distancia = 900f;
                yield return new WaitForSeconds(1.5f);

                // En coche: la flecha, y con la misma ruta la línea dorada y la discontinua
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                ubicacionCaptura.Mover(new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025));
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                if (!marcador.FlechaVisible) Debug.LogError("PriceMap: en coche la posición no es la flecha.");
                Comprobar("coche", CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-coche");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("coche, oscuro", CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-coche-oscuro");
                tema.Alternar();

                var ruta = nav.Ruta;
                Equipar(CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDorada);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("ruta dorada", CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDorada);
                yield return Capturar("cosmetico-ruta-dorada");
                Equipar(CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDiscontinua);
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("ruta discontinua", CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDiscontinua);
                if (!mapa.RutaDiscontinua) Debug.LogError("PriceMap: la ruta no va a trazos.");
                yield return Capturar("cosmetico-ruta-discontinua");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                yield return Capturar("cosmetico-ruta-discontinua-oscuro");
                tema.Alternar();
                if (!nav.Activa || nav.Ruta != ruta) Debug.LogError("PriceMap: al cambiar el cosmético de ruta se ha quitado o recalculado la ruta.");
            }
            finally
            {
                pantalla.QuitarRuta();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            if (marcador.Aspecto != CatalogoCosmeticos.PosicionClasica || mapa.AspectoRuta != CatalogoCosmeticos.RutaClasica)
                Debug.LogError("PriceMap: al cerrar sesión no vuelven las clásicas.");
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Los textos y botones de la tienda a la vista (RevisarTextos: 48 dp, sin cortes) y las tarjetas dentro de la pantalla.</summary>
        void ComprobarTienda(string caso)
        {
            var vista = pantalla.Tienda;
            if (vista == null) { Debug.LogError($"PriceMap: la tienda ({caso}) no está abierta."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            foreach (var t in vista.Tarjetas)
            {
                if (t.worldBound.xMax > vista.worldBound.xMax + 0.5f || t.worldBound.xMin < vista.worldBound.xMin - 0.5f) Mal($"{t.name} se sale por un lado");
                if (t.Boton.worldBound.xMax > t.worldBound.xMax + 0.5f) Mal($"el botón de {t.name} se sale de la tarjeta");
            }
            if (vista.Saldo.worldBound.xMax > vista.worldBound.xMax + 0.5f) Mal("el saldo se sale");
            Debug.Log($"PriceMap: tienda ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la tienda ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos y botones de Ajustes a la vista (RevisarTextos), las opciones de 48 dp y las secciones en orden.</summary>
        void ComprobarAjustes(string caso)
        {
            var vista = pantalla.Ajustes;
            if (vista == null) { Debug.LogError($"PriceMap: Ajustes ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var esperadas = new[]
            {
                ClavesTexto.AjustesApariencia, ClavesTexto.AjustesNavegacion, ClavesTexto.AjustesNotificaciones, ClavesTexto.AjustesPrivacidad,
                ClavesTexto.AjustesAccesibilidad, ClavesTexto.AjustesIdioma, ClavesTexto.AjustesAyuda,
            };
            if (!vista.Secciones.SequenceEqual(esperadas)) Mal("las secciones no van en el orden de FR58: " + string.Join(", ", vista.Secciones));
            if (vista.Vista == VistaAjustes.Ajustes)
                foreach (var o in vista.Query<OpcionSegmento>().ToList())
                    if (o.worldBound.height < 47.5f) Mal($"{o.name} mide {o.worldBound.height:F1} dp de alto");
            Debug.Log($"PriceMap: ajustes ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: Ajustes ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos y botones del perfil a la vista (RevisarTextos), todo dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarPerfil(string caso, bool cabeEntera)
        {
            var vista = pantalla.Perfil;
            if (vista == null) { Debug.LogError($"PriceMap: el perfil ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var pagina = vista.Vista == VistaPerfil.Borrar ? vista.ContenidoBorrar : vista.Vista == VistaPerfil.Confirmar ? vista.ContenidoConfirmar : vista.Contenido;
            float contenido = pagina.contentContainer.layout.height, visto = pagina.contentViewport.layout.height;
            if (visto < 100f) Mal($"la página solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            if (vista.Vista == VistaPerfil.CerrarSesion && vista.CancelarCerrar.worldBound.yMax > vista.worldBound.yMax + 0.5f) Mal("«Cancelar» de la hoja se sale");
            if (Mathf.Abs(vista.Avatar.worldBound.width - 64f) > 1f && vista.Cabecera.resolvedStyle.display == DisplayStyle.Flex && vista.Vista == VistaPerfil.Perfil)
                Mal($"el avatar mide {vista.Avatar.worldBound.size}");
            // Historia 4.11, parte 3: el cliente con progreso ve el anillo, la insignia dentro de la tarjeta y la línea de nivel
            if (pantalla.NivelCuenta is Nivel n && vista.Vista == VistaPerfil.Perfil && vista.Cabecera.resolvedStyle.display == DisplayStyle.Flex)
            {
                if (vista.InsigniaNivel.text != n.Numero.ToString() || vista.NivelTexto.resolvedStyle.display != DisplayStyle.Flex)
                    Mal($"no se ve el nivel {n} (insignia \"{vista.InsigniaNivel.text}\", línea \"{vista.NivelTexto.text}\")");
                var tarjeta = vista.Cabecera.worldBound;
                var insignia = vista.InsigniaNivel.worldBound;
                if (insignia.xMax > tarjeta.xMax + 0.5f || insignia.yMax > tarjeta.yMax + 0.5f) Mal($"la insignia {insignia} se sale de {tarjeta}");
                Debug.Log($"PriceMap: perfil ({caso}): {n}, anillo {vista.Anillo.Fraccion:P0}, «{vista.NivelTexto.text}», TalkBack «{vista.TextoCabecera}»");
            }
            Debug.Log($"PriceMap: perfil ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el perfil ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos, tarjetas y botones del tipo de cuenta (RevisarTextos), el pie dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarTipoCuenta(string caso, bool cabeEntera)
        {
            var vista = pantalla.VistaTipoCuenta;
            if (vista == null) { Debug.LogError($"PriceMap: el tipo de cuenta ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            if (vista.Continuar.worldBound.yMax > vista.worldBound.yMax + 0.5f) Mal($"«Continuar» se sale ({vista.Continuar.worldBound})");
            if (visto < 100f) Mal($"la página solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            // Los iconos y los círculos no encogen con el texto grande (1 dp de margen: con 360 dp de ancho el dp no cae en
            // píxel entero y el redondeo los mueve hasta 0,9 dp)
            foreach (var (e, lado) in new (VisualElement, float)[]
            {
                (vista.Cliente.Icono, 52f), (vista.Cliente.Glifo, 26f), (vista.Cliente.Anillo, 24f),
                (vista.Negocio.Icono, 52f), (vista.Negocio.Glifo, 26f), (vista.Negocio.Anillo, 24f), (vista.Info, 20f),
            })
                if (Mathf.Abs(e.worldBound.width - lado) > 1f || Mathf.Abs(e.worldBound.height - lado) > 1f) Mal($"{e.name} mide {e.worldBound.size} y no {lado}");
            Debug.Log($"PriceMap: tipo de cuenta ({caso}): icono {vista.Cliente.Glifo.worldBound.size}, info {vista.Info.worldBound.size}, círculo {vista.Cliente.Anillo.worldBound.size}");
            Debug.Log($"PriceMap: tipo de cuenta ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el tipo de cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos y botones del formulario a la vista (RevisarTextos) y, si toca, todo sin desplazar.</summary>
        void ComprobarFormulario(string caso, bool cabeEntera)
        {
            var vista = pantalla.Cuenta?.Formulario;
            if (vista == null) { Debug.LogError($"PriceMap: el formulario de la cuenta ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            var zona = vista.parent.worldBound;
            if (vista.worldBound.yMax > zona.yMax + 0.5f || vista.worldBound.yMin < zona.yMin - 0.5f) Mal($"{vista.worldBound} se sale de {zona}");
            foreach (var c in new VisualElement[] { vista.CajaCorreo, vista.CajaContrasena, vista.BotonAtras })
                if (c.worldBound.height > 0f && c.worldBound.height < 47f) Mal( // medio píxel de redondeo
                    $"{c.name} mide {c.worldBound}");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"el contenido mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: cuenta con correo ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el formulario de la cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>
        /// Recién entrado: se ve el toast, sin pisar ni la columna de controles ni la píldora; la letra cabe en el círculo del
        /// avatar (la mayúscula, 0,7 del tamaño de letra de alto) y su zona llega a 48 dp.
        /// </summary>
        void ComprobarSesion(string caso, bool conToast = true)
        {
            var toast = pantalla.Toast;
            var buscador = pantalla.Buscador;
            var letra = buscador.Inicial;
            if (pantalla.CuentaAbierta || toast.Visible != conToast || letra.text != "A")
                Debug.LogError($"PriceMap: al entrar ({caso}), cuenta abierta {pantalla.CuentaAbierta}, toast visible {toast.Visible}, letra \"{letra.text}\".");
            var caja = toast.Texto.worldBound;
            var columna = pantalla.GetComponent<UIDocument>().rootVisualElement.Q("pila-derecha").worldBound;
            var pildora = pantalla.Pildora.worldBound;
            if (conToast && (caja.Overlaps(columna) || caja.Overlaps(pildora)))
                Debug.LogError($"PriceMap: el toast ({caso}) {caja} pisa la columna {columna} o la píldora {pildora}.");
            // Con el anillo de nivel (historia 4.11, parte 3) la letra va encogida en el disco de 30 dp
            float escala = letra.resolvedStyle.scale.value.x;
            float ancho = letra.MeasureTextSize(letra.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * escala;
            float alto = letra.resolvedStyle.fontSize * 0.7f * escala;
            var circulo = buscador.Avatar.worldBound;
            var nivel = buscador.NivelAvatar;
            float radio = nivel != null ? 15f : circulo.width / 2f;
            float descentrada = (letra.worldBound.center - circulo.center).magnitude;
            if (Mathf.Sqrt(ancho * ancho + alto * alto) / 2f + descentrada > radio)
                Debug.LogError($"PriceMap: la letra del avatar ({caso}) mide {ancho:F1} x {alto:F1} dp, a {descentrada:F1} del centro, y no cabe en {radio} dp de radio.");
            var zona = buscador.ZonaAvatar.worldBound;
            if (zona.width < 47.5f || zona.height < 47.5f) Debug.LogError($"PriceMap: la zona del avatar ({caso}) no llega a 48 dp: {zona}.");
            if (Mathf.Abs(circulo.width - 40f) > 0.5f || Mathf.Abs(circulo.height - 40f) > 0.5f) Debug.LogError($"PriceMap: el avatar ({caso}) mide {circulo.size} y no 40 dp.");
            if (pantalla.NivelCuenta != null)
            {
                // Cliente con progreso: anillo e insignia, sin que la cápsula los recorte
                var insignia = buscador.InsigniaNivel;
                var interior = buscador.Interior.worldBound;
                if (nivel == null || insignia.resolvedStyle.display != DisplayStyle.Flex || insignia.text != nivel.Value.Numero.ToString())
                    Debug.LogError($"PriceMap: el avatar ({caso}) no enseña el nivel: {nivel}, insignia \"{insignia.text}\".");
                else if (insignia.worldBound.xMax > interior.xMax + 0.5f || insignia.worldBound.yMax > interior.yMax + 0.5f)
                    Debug.LogError($"PriceMap: la insignia ({caso}) {insignia.worldBound} se sale de la cápsula {interior}.");
                Debug.Log($"PriceMap: anillo ({caso}): {nivel}, {buscador.Anillo.Fraccion:P0}, insignia {insignia.worldBound}.");
            }
            Debug.Log($"PriceMap: cuenta ({caso}): toast \"{toast.Texto.text}\" en {caja}; columna {columna}; píldora {pildora}; " +
                      $"letra {ancho:F1} x {alto:F1} dp en {circulo}; zona {zona}");
        }

        /// <summary>Los textos y botones de la cuenta (RevisarTextos), todo dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarCuenta(string caso, bool cabeEntera)
        {
            var vista = pantalla.Cuenta;
            if (vista == null) { Debug.LogError($"PriceMap: la cuenta ({caso}) no está abierta."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            var tarjeta = vista.Tarjeta.worldBound;
            if (tarjeta.yMin < vista.worldBound.yMin - 0.5f || tarjeta.yMax > vista.worldBound.yMax + 0.5f) Mal($"la tarjeta {tarjeta} se sale de {vista.worldBound}");
            if (vista.AhoraNo.worldBound.yMax > tarjeta.yMax + 0.5f) Mal("«Ahora no» se sale");
            if (visto < 60f) Mal($"el texto solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"el texto mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: cuenta ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; tarjeta {tarjeta}; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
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
