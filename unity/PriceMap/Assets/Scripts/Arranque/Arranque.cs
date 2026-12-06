using System;
using System.Threading.Tasks;
using PriceMap.Adaptadores.Busqueda;
using PriceMap.Adaptadores.Datos;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Adaptadores.Fotos;
using PriceMap.Adaptadores.Gps;
using PriceMap.Adaptadores.Rutas;
using PriceMap.Adaptadores.Sistema;
using PriceMap.Adaptadores.Voz;
using PriceMap.Adaptadores.Sonidos;
using PriceMap.Aplicacion;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEngine;

namespace PriceMap.Arranque
{
    /// <summary>
    /// Raíz de composición (AD-2): el único sitio que crea o localiza adaptadores y servicios
    /// y se los entrega a la UI. Debe haber uno solo, en la escena principal.
    /// </summary>
    public class Arranque : MonoBehaviour
    {
        [SerializeField] MapaVectorial mapa;
        [SerializeField] PantallaMapa pantallaMapa;

        ServicioUbicacion ubicacion;
        ServicioVoz voz;
        IServidor servidor;

        /// <summary>Fotogramas por segundo con la app delante: Android limita a 30 por defecto (NFR-1 pide ≥ 30).</summary>
        public const int FotogramasDelante = 60;
        /// <summary>Fotogramas por segundo en segundo plano navegando (historia 2.8, parte 2): sin dibujar, solo la lógica.</summary>
        public const int FotogramasSegundoPlano = 5;

        void Start()
        {
            Application.targetFrameRate = FotogramasDelante;

            // Pantalla de inicio (spec pantalla-de-inicio): la pone Android encima de Unity; sus 4 s cuentan desde aquí
            var inicio = CapturaPruebas.SePide() ? null : new ServicioInicio(new PantallaInicioAndroid(), () => Time.realtimeSinceStartupAsDouble);

            if (mapa == null) mapa = FindFirstObjectByType<MapaVectorial>();
            if (pantallaMapa == null) pantallaMapa = FindFirstObjectByType<PantallaMapa>();

            var preferencias = new PreferenciasLocales();
            var tema = new ServicioTema(preferencias, new TemaSistemaAndroid());
            var filtro = new ServicioFiltro(preferencias);

            // Lugares base empaquetados (historia 1.4). Si fallan, el adaptador ya lo ha registrado y
            // la app sigue con el mapa sin marcadores.
            var lugares = new ServicioLugares(new RepositorioLugaresJson());
            if (lugares.Cargar().Ok) Debug.Log($"PriceMap: {lugares.Lugares.Count} lugares cargados.");

            // Posición del usuario (historia 1.7): GPS y brújula del móvil. La captura de pruebas usa una
            // ubicación falsa para no pedir permisos ni depender del GPS del PC.
            IUbicacion fuenteUbicacion = CapturaPruebas.SePide() ? CapturaPruebas.UbicacionFalsa() : gameObject.AddComponent<UbicacionUnity>();
            ubicacion = new ServicioUbicacion(fuenteUbicacion, preferencias);
            // Bienvenida del primer arranque (historia 3.1); en la captura de pruebas la pone ella
            // El permiso de notificaciones: el mismo para la bienvenida y para Ajustes (historia 3.5, parte 2)
            var notificaciones = new NotificacionesAndroid();
            var bienvenida = CapturaPruebas.SePide() ? null : new ServicioBienvenida(preferencias, ubicacion, notificaciones);
            // Ajustes de la app sin servicio propio: modo de viaje por defecto y «Reducir animaciones»
            var ajustes = new ServicioAjustes(preferencias);

            // Servidor (historia 3.2), sin empezar aún, y la cuenta (historia 3.3), que lo espera
            servidor = CrearServidor();
            var cuentas = CapturaPruebas.SePide() ? CapturaPruebas.CuentasFalsas() : CrearCuentas(servidor, preferencias);

            // "mapa != null" usa la comparación de Unity (objeto destruido = nulo) antes de pasarlo como interfaz.
            // "Ahora" lo da el Arranque (AD-12): con él se calcula el resumen del precio de cada lugar.
            // "Quitar animaciones" del sistema (UX-DR19): la hoja del buscador cambia de altura sin transición
            var accesibilidadSistema = new AccesibilidadSistemaAndroid();
            // El buscador (historia 2.3) lo crea Componer con el mapa ya comprobado y el mismo "ahora"
            // Direcciones (historia 2.3, parte 2): Photon, 350 ms después de la última tecla
            // Dirección del punto libre (historia 2.5): el mismo Photon, con /reverse
            var photon = new GeocodificadorPhoton();
            var direcciones = new BuscadorDirecciones(photon, Task.Delay);
            // Enlaces cortos pegados en el buscador (historia 2.5, parte 2): se siguen sus redirecciones
            var resolutor = new ResolutorEnlacesWeb();
            // Tiempos e Ir de la ficha (historia 2.6): Valhalla y, si falla o tarda 8 s, OSRM. La captura de pruebas
            // usa rutas falsas para no depender de la red. Sin conexión (los dos caen), la ruta aproximada por las calles
            // de las teselas guardadas (parte 2b); la captura usa la misma, con las teselas de Sanlúcar ya en disco
            var callesGuardadas = new RutasCallesGuardadas(Application.persistentDataPath,
                mapa != null ? mapa.zoom : RutasCallesGuardadas.Zoom); // el zoom con el que el mapa guarda las teselas
            // Calles del buscador (spec buscar-calles-guardadas): los nombres de esas mismas teselas, sin red
            var calles = new BuscadorCalles(new BusquedaCallesGuardadas(Application.persistentDataPath, callesGuardadas.ZoomTeselas));
            var rutas = CapturaPruebas.SePide()
                ? new ServicioRutas(CapturaPruebas.RutasFalsas(), null, Task.Delay, local: callesGuardadas)
                : new ServicioRutas(new RutasValhalla(), new RutasOsrm(), Task.Delay, local: callesGuardadas);
            // Seguir la ruta tras Ir (historia 2.7, parte 1): recálculo con las mismas rutas y la notificación en es-ES
            var navegacion = new ServicioNavegacion(ubicacion, rutas, Task.Delay,
                textoNotificacion: (destino, minutos) => Textos.T(ClavesTexto.NotificacionNavegando, destino, minutos),
                textoLlegada: destino => Textos.T(ClavesTexto.LlegadaA, destino));
            // Indicaciones por voz (historia 2.8): el TextToSpeech de Android; en el PC, el editor y la captura, callada
            voz = new ServicioVoz(navegacion, CrearVoz(), preferencias, textoLlegada: destino => Textos.T(ClavesTexto.LlegadaA, destino));
            var sonidos = CrearSonidos();
            if (!Componer(mapa != null ? mapa : null, pantallaMapa, tema, lugares, filtro, DateTime.UtcNow, ubicacion,
                    accesibilidadSistema, direcciones: direcciones, geocodificador: photon, resolutorEnlaces: resolutor, rutas: rutas,
                    navegacion: navegacion, pantallaSistema: new PantallaSistemaUnity(), voz: voz, calles: calles, inicio: inicio,
                    cuentas: cuentas, bienvenida: bienvenida, ajustes: ajustes, notificaciones: notificaciones, preferenciasVisitas: preferencias, sonidos: sonidos, registroEventos: CrearRegistro(servidor)))
            { inicio?.Irse(null); enabled = false; return; }

            mapa.EntradaBloqueada = pantallaMapa.TapaPunto;
            CapturaPruebas.SiSePide(gameObject, tema, filtro, preferencias, mapa, pantallaMapa);

            // Servidor: se prepara sin esperarlo, con la app ya en marcha
            IniciarServidor(servidor);

            // Ubicaciones y textos compartidos con la app (historia 2.5, parte 3): al arrancar y al volver delante
            compartida = new EntradaCompartidaAndroid();
            PasarCompartido(compartida, pantallaMapa);

            // Pregunta de llegada (historia 4.3): la notificación que abrió la app y las visitas cuya hora ya pasó
            cuentasApp = cuentas;
            RevisarVisitas(cuentasApp, delante: true, activo: enabled);
        }

        IEntradaCompartida compartida;
        ServicioCuentas cuentasApp;
        double siguienteComprobacion;

        /// <summary>Cada cuánto (s) se comprueban las visitas con la app delante (historia 4.3).</summary>
        internal const double SegundosComprobarVisitas = 60;

        // Con la app delante más de una hora seguida, las visitas también pasan a pendiente y caducan (una vez por minuto)
        void Update() => ComprobarVisitas(cuentasApp, Time.realtimeSinceStartupAsDouble, ref siguienteComprobacion);

        /// <summary>Comprueba las visitas si ya toca (cada SegundosComprobarVisitas); devuelve si lo ha hecho.</summary>
        internal static bool ComprobarVisitas(ServicioCuentas cuentas, double ahora, ref double siguiente)
        {
            if (ahora < siguiente) return false;
            siguiente = ahora + SegundosComprobarVisitas;
            cuentas?.Visitas?.Comprobar();
            cuentas?.Ofertas?.Refrescar(); // 8.4: una oferta que caduca con la app abierta repinta la ficha y el «%»
            return true;
        }

        /// <summary>
        /// Con la app delante y el Arranque activo, las visitas miran la notificación tocada y pasan a pendiente las que
        /// llevan más de una hora (historia 4.3). Sin servicio de visitas, nada.
        /// </summary>
        internal static void RevisarVisitas(ServicioCuentas cuentas, bool delante, bool activo)
        {
            if (!delante || !activo) return;
            // La notificación tocada es de una sola lectura: «Avísame si cambia» la toma primero y pasa a las visitas lo que no es suyo
            cuentas?.Vigilancia?.Revisar();
            cuentas?.Visitas?.Revisar();
            // Volver delante (o abrir) es cuándo se miran los lugares vigilados; ServicioVigilancia limita a una vez cada 15 min
            _ = cuentas?.Vigilancia?.Comprobar();
        }

        /// <summary>La voz del móvil (Android) o la que no suena (PC, editor y captura de pruebas).</summary>
        static IVoz CrearVoz()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!CapturaPruebas.SePide()) return new VozAndroid();
#endif
            return new VozNula();
        }

        internal static IRegistroEventos CrearRegistro(IServidor servidor) =>
            servidor is ServidorNulo ? (IRegistroEventos)new RegistroNulo() : new RegistroFirestore(servidor);

        static ISonidos CrearSonidos()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!CapturaPruebas.SePide()) { var fuente = new GameObject("Sonidos").AddComponent<AudioSource>(); fuente.playOnAwake = false; return new SonidosUnity(fuente, new SilencioAndroid().EstaEnSilencio); }
#endif
            return new SonidosNulos();
        }

        /// <summary>Firebase (Android, sin empezar) o ninguno (PC, editor y captura de pruebas: no se toca).</summary>
        internal static IServidor CrearServidor()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool conFirebase = !CapturaPruebas.SePide();
#else
            bool conFirebase = false;
#endif
            return CrearServidor(conFirebase, () => new InicioFirebase());
        }

        internal static IServidor CrearServidor(bool conFirebase, Func<InicioFirebase> crear)
        {
            if (conFirebase) return crear();
            Debug.LogWarning("PriceMap: sin Firebase en esta plataforma; la app sigue sin cuenta ni servidor.");
            return new ServidorNulo();
        }

        /// <summary>Empieza a preparar Firebase, sin esperarlo; sin él, nada.</summary>
        internal static void IniciarServidor(IServidor servidor) => (servidor as InicioFirebase)?.Iniciar();

        /// <summary>
        /// Las cuentas de Firebase o, sin él (PC y editor), las falsas, que no esperan a ningún servidor. El tipo de cuenta
        /// (historia 3.4) se lee de Firestore o, sin él, de un almacén en memoria.
        /// </summary>
        internal static ServicioCuentas CrearCuentas(IServidor servidor, IPreferencias preferencias) =>
            servidor is ServidorNulo
                ? new ServicioCuentas(new CuentasFalsas(), null, preferencias, Task.Delay, new AlmacenEnMemoria(), m => Debug.LogWarning(m))
                : new ServicioCuentas(new CuentasFirebase(servidor), servidor, preferencias, Task.Delay,
                    new AlmacenFirestore(servidor), m => Debug.LogWarning(m), new DescargaFotosWeb());

        /// <summary>Lo compartido con la app y aún no leído va al buscador de la pantalla. Sin nada, nada.</summary>
        internal static void PasarCompartido(IEntradaCompartida entrada, PantallaMapa pantalla)
        {
            if (entrada == null || pantalla == null) return;
            string texto = entrada.Tomar();
            if (texto != null) pantalla.RecibirCompartido(texto);
        }

        // GPS solo con la app delante (NFR-3): se apagan ubicación y brújula en segundo plano y se encienden al volver
        // Al volver delante (OnApplicationFocus, que llega también tras la pausa), la pantalla relee los ajustes de
        // accesibilidad que pudieron cambiar en Ajustes: una sola lectura por vuelta
        void OnApplicationPause(bool enPausa)
        {
            AlPausar(ubicacion, enPausa);
            AlVolverDePausa(voz, CamaraDelMapa(), enPausa);
            // Con pantalla partida puede llegar onNewIntent sin cambio de foco: también al salir de la pausa
            AlVolverDelante(compartida, pantallaMapa, delante: !enPausa, activo: enabled);
            RevisarVisitas(cuentasApp, delante: !enPausa, activo: enabled);
        }

        void OnApplicationFocus(bool conFoco)
        {
            AlCambiarFoco(ubicacion, conFoco);
            if (conFoco && enabled && pantallaMapa != null) pantallaMapa.LeerAccesibilidadSistema();
            AlVolverDelante(compartida, pantallaMapa, delante: conFoco, activo: enabled);
            RevisarVisitas(cuentasApp, delante: conFoco, activo: enabled);
        }

        /// <summary>
        /// Lo manda ActividadPrincipal (Android, UnitySendMessage) al ir a segundo plano navegando ("1": Unity sigue sin
        /// pausarse) y al volver o terminar la ruta ("0"). Historia 2.8, parte 2.
        /// </summary>
        public void AlSegundoPlano(string valor) => AplicarSegundoPlano(valor == "1", CamaraDelMapa());

        static Camera CamaraDelMapa()
        {
            var camara = FindFirstObjectByType<CamaraMapa>();
            return camara != null ? camara.GetComponent<Camera>() : null;
        }

        /// <summary>
        /// Lo que hace OnApplicationPause para la voz y el dibujo (historia 2.8, parte 2). Navegando Unity no se pausa
        /// (ActividadPrincipal): si llega aquí, el sistema lo pausó igualmente o no había ruta. Al salir de la pausa, el
        /// ritmo normal y la cámara (sin depender del aviso «0», que pudo quedarse en cola) y la voz calla 1 s mientras se
        /// procesan las posiciones guardadas. Al entrar en pausa, nada.
        /// </summary>
        internal static void AlVolverDePausa(ServicioVoz voz, Camera camara, bool enPausa)
        {
            if (enPausa) return;
            AplicarSegundoPlano(false, camara);
            voz?.Reanudar();
        }

        /// <summary>
        /// En segundo plano navegando: 5 fotogramas por segundo y la cámara del mapa sin dibujar (la navegación, la voz y
        /// la notificación siguen igual). Al volver: el ritmo normal y la cámara otra vez. Sin cámara, solo el ritmo.
        /// </summary>
        internal static void AplicarSegundoPlano(bool segundoPlano, Camera camara)
        {
            Application.targetFrameRate = segundoPlano ? FotogramasSegundoPlano : FotogramasDelante;
            if (camara != null) camara.enabled = !segundoPlano;
        }

        /// <summary>
        /// Con la app delante y el Arranque activo, lo compartido con la app ya abierta (onNewIntent) va al buscador.
        /// </summary>
        internal static void AlVolverDelante(IEntradaCompartida entrada, PantallaMapa pantalla, bool delante, bool activo)
        {
            if (!delante || !activo) return;
            PasarCompartido(entrada, pantalla);
        }

        /// <summary>Lo que hace OnApplicationPause: en pausa se detiene; al salir de ella se reanuda.</summary>
        internal static void AlPausar(ServicioUbicacion ubicacion, bool enPausa) => AplicarPrimerPlano(ubicacion, delante: !enPausa);

        /// <summary>Lo que hace OnApplicationFocus: sin foco se detiene; con foco se reanuda.</summary>
        internal static void AlCambiarFoco(ServicioUbicacion ubicacion, bool conFoco) => AplicarPrimerPlano(ubicacion, delante: conFoco);

        /// <summary>Con la app delante se reanudan ubicación y brújula; si no, se detienen. Sin servicio, nada.</summary>
        internal static void AplicarPrimerPlano(ServicioUbicacion ubicacion, bool delante)
        {
            if (ubicacion == null) return;
            if (delante) ubicacion.Reanudar(); else ubicacion.Pausar();
        }

        /// <summary>
        /// Conecta las piezas. Si falta alguna, lo registra y devuelve false sin lanzar excepciones.
        /// </summary>
        /// <param name="ubicacion">Posición del usuario; sin ella (null) no hay botón de ubicación ni círculo.</param>
        /// <param name="accesibilidadSistema">Ajustes de accesibilidad del sistema; sin él, animaciones normales.</param>
        /// <param name="busqueda">Buscador (historia 2.3); si no se da, se crea con los lugares, el mapa y "ahora".</param>
        /// <param name="direcciones">Direcciones (historia 2.3, parte 2); sin él (null), el buscador no busca direcciones.</param>
        /// <param name="cerca">"Encuentra cerca" (historia 2.4); si no se da, se crea con los lugares, el mapa y "ahora".</param>
        /// <param name="geocodificador">Dirección del punto libre (historia 2.5); sin él, la ficha del punto solo da coordenadas.</param>
        /// <param name="resolutorEnlaces">Enlaces cortos del buscador (historia 2.5, parte 2); sin él, no se reconocen.</param>
        /// <param name="rutas">Tiempos e Ir de la ficha (historia 2.6); sin él, la fila de acciones queda vacía.</param>
        /// <param name="navegacion">Seguir la ruta tras Ir (historia 2.7); sin él, la ruta se dibuja pero no se sigue.</param>
        /// <param name="pantallaSistema">Pantalla encendida mientras se navega (historia 2.7, parte 2b); sin él, se apaga sola.</param>
        /// <param name="voz">Indicaciones por voz (historia 2.8); sin él, no hay botón de voz.</param>
        /// <param name="calles">Calles guardadas del buscador (spec buscar-calles-guardadas); sin él, no se buscan.</param>
        /// <param name="inicio">Pantalla de inicio (spec pantalla-de-inicio); sin él, no hay.</param>
        /// <param name="bienvenida">Bienvenida del primer arranque (historia 3.1); sin él, no sale.</param>
        /// <param name="cuentas">Cuenta del usuario (historia 3.3); sin él, el avatar no hace nada.</param>
        /// <param name="ajustes">Ajustes de la app (historia 3.5, parte 2); sin él, el perfil no los tiene.</param>
        /// <param name="notificaciones">Permiso de notificaciones para Ajustes.</param>
        public static bool Componer(IMapa mapa, PantallaMapa pantallaMapa, ServicioTema tema, ServicioLugares lugares,
            ServicioFiltro filtro, DateTime ahora, ServicioUbicacion ubicacion = null, IAccesibilidadSistema accesibilidadSistema = null,
            ServicioBusqueda busqueda = null, BuscadorDirecciones direcciones = null, ServicioCerca cerca = null,
            IGeocodificador geocodificador = null, IResolutorEnlaces resolutorEnlaces = null, ServicioRutas rutas = null,
            ServicioNavegacion navegacion = null, IPantallaSistema pantallaSistema = null, ServicioVoz voz = null,
            BuscadorCalles calles = null, ServicioInicio inicio = null, ServicioBienvenida bienvenida = null, ServicioCuentas cuentas = null,
            ServicioAjustes ajustes = null, INotificaciones notificaciones = null, IPreferencias preferenciasVisitas = null, ISonidos sonidos = null, IRegistroEventos registroEventos = null)
        {
            if (mapa == null || pantallaMapa == null || tema == null || lugares == null || filtro == null)
            {
                var faltan = new System.Collections.Generic.List<string>();
                if (mapa == null) faltan.Add("el mapa (MapaVectorial)");
                if (pantallaMapa == null) faltan.Add("la PantallaMapa");
                if (tema == null) faltan.Add("el ServicioTema");
                if (lugares == null) faltan.Add("el ServicioLugares");
                if (filtro == null) faltan.Add("el ServicioFiltro");
                Debug.LogError("PriceMap: falta " + string.Join(" y ", faltan) + " en la escena; la app no puede arrancar.");
                return false;
            }

            tema.Cambiado += mapa.AplicarTema;   // el mapa y la interfaz cambian a la vez (FR-6)
            // Buscador de lugares y puntos de interés (historia 2.3): todo local, con el mismo "ahora" que los precios
            busqueda ??= new ServicioBusqueda(lugares, mapa, ahora);
            // "Encuentra cerca" (historia 2.4): también local, con las mismas fuentes que el buscador
            cerca ??= new ServicioCerca(lugares, mapa, ahora);
            // La pantalla no se apaga mientras se navega (historia 2.7, parte 2b; FR20)
            if (navegacion != null && pantallaSistema != null) _ = new PantallaEncendida(navegacion, pantallaSistema);
            if (cuentas?.Almacen != null && cuentas.Favoritos == null) new ServicioFavoritos(cuentas.Almacen, cuentas);
            // Plan de tarde (historia 9.1): solo clientes, dentro de usuarios/<uid>
            if (cuentas?.Almacen != null && cuentas.Plan == null) _ = new ServicioPlan(cuentas, new PlanFirestore(cuentas.Almacen), m => Debug.LogWarning(m));
            if (cuentas?.Almacen != null && navegacion != null && cuentas.Visitas == null && preferenciasVisitas != null)
                // Pregunta de llegada (historia 4.3): notificación +1 h con los textos de Localization
                _ = new ServicioVisitas(navegacion, cuentas, new VisitasAlmacen(cuentas.Almacen),
                    preferenciasVisitas, notificaciones: notificaciones,
                    titulo: lugar => Textos.T(ClavesTexto.PreguntaNotificacionTitulo, lugar),
                    texto: () => Textos.T(ClavesTexto.PreguntaNotificacionTexto), registrar: m => Debug.Log(m));
            var catalogo = new CatalogoConceptosJson();
            // Aportes de los clientes en tiempo real (historia 4.10, parte 2): solo se leen, con o sin sesión
            // Lo que declara el negocio (historia 8.3) se lee con los mismos lugares que los aportes y se mezcla antes
            var declaraciones = cuentas?.Almacen == null ? null : new ServicioDeclaraciones(new DeclaracionesFirestore(cuentas.Almacen), cuentas);
            // Ofertas del negocio (historia 8.4): mismas escuchas que los aportes; con los avisos públicos deciden su vigencia
            var ofertas = cuentas?.Almacen == null ? null
                : new ServicioOfertas(new OfertasFirestore(cuentas.Almacen), new AvisosPublicosAlmacen(cuentas.Almacen), cuentas);
            var aportesLugares = cuentas?.Almacen == null ? null
                : new ServicioAportesLugares(new AportesPublicosAlmacen(cuentas.Almacen), lugares, catalogo,
                    () => Textos.T(ClavesTexto.FichaGastoPersona), () => Textos.T(ClavesTexto.FichaGastoUnidad), declaraciones: declaraciones, ofertas: ofertas);
            // Precios en revisión (historia 7.2): avisos públicos del lugar de la ficha y de la pregunta, solo para leer
            var revision = aportesLugares == null ? null : new ServicioRevision(new AvisosPublicosAlmacen(cuentas.Almacen), aportesLugares);
            // 4.11: con los aportes que ve la app se decide al enviar si es pionero de verdad y si el tramo confirma
            if (cuentas?.Visitas != null && cuentas.Aportes == null)
                _ = new ServicioAportes(cuentas, cuentas.Visitas, new AportesFirestore(cuentas.Almacen), lugares.Buscar,
                    catalogo: catalogo, aportesPublicos: aportesLugares == null ? null
                        : (Func<string, System.Collections.Generic.IReadOnlyList<PriceMap.Dominio.AportePrecio>>)aportesLugares.De,
                    conAportes: lugares.BuscarConAportes,
                    revision: revision == null ? null : (Func<string, PriceMap.Dominio.Revision>)revision.De);
            // Monedas, XP y nivel de la sesión (historia 4.11)
            if (cuentas?.Almacen != null && cuentas.Progreso == null) _ = new ServicioProgreso(cuentas);
            // Avisos de que un precio está mal (historia 7.1): el peso sale de los aportes de ServicioProgreso
            if (cuentas?.Almacen != null && cuentas.Negocio == null) _ = new ServicioNegocio(cuentas, new NegocioFirestore(cuentas.Almacen));
            // Locales dados de alta por sus dueños (historia 8.2a): se suman a los lugares empaquetados
            if (cuentas?.Almacen != null && cuentas.Sitios == null) _ = new ServicioSitios(cuentas, new SitiosFirestore(cuentas.Almacen), lugares);
            if (cuentas?.Almacen != null && cuentas.Avisos == null) _ = new ServicioAvisos(cuentas, new AvisosFirestore(cuentas.Almacen));
            // «Avísame si cambia» (historia 7.3): huellas de los lugares vigilados; la comprobación va al abrir y al volver; antes
            // que «Tu actividad», que la lista
            if (cuentas?.Almacen != null && cuentas.Vigilancia == null && aportesLugares != null)
                _ = new ServicioVigilancia(cuentas, new VigiladosFirestore(cuentas.Almacen), lugares, aportesLugares, notificaciones,
                    tituloCambio: nombre => Textos.T(ClavesTexto.VigilanciaNotificacionCambio, nombre),
                    tituloNuevo: nombre => Textos.T(ClavesTexto.VigilanciaNotificacionNuevo, nombre),
                    cuerpo: () => Textos.T(ClavesTexto.VigilanciaNotificacionTexto));
            // «Tu actividad» del perfil (historia 6.1): pendientes, aportes y favoritos, solo para leer
            if (cuentas?.Almacen != null && cuentas.Actividad == null)
                _ = new ServicioActividad(cuentas, new AportesFirestore(cuentas.Almacen), lugares.Buscar, catalogo);
            pantallaMapa.PreferenciasPlan = preferenciasVisitas; // último total del plan (9.2), solo en el móvil
            if (preferenciasVisitas != null)
                pantallaMapa.Evaluacion = new ServicioEvaluacion(preferenciasVisitas, registroEventos,
                    cuentas?.Visitas, cuentas?.Aportes, cuentas?.Progreso, lugares.Buscar);
            pantallaMapa.Inicializar(mapa, tema, lugares, ahora, filtro, ubicacion, accesibilidadSistema, busqueda, direcciones, cerca, geocodificador,
                resolutorEnlaces, rutas, navegacion, voz, calles, inicio, bienvenida, cuentas, ajustes, notificaciones, aportesLugares, sonidos);
            tema.Iniciar();
            filtro.Iniciar(); // filtro "Precios" guardado; Ninguno la primera vez (FR-2)
            ubicacion?.Iniciar(); // GPS y brújula, si ya hay permiso
            // Ajustes en la nube (historia 3.6, parte 3): con el tema ya iniciado, lo que llegue de la cuenta manda
            if (cuentas?.Almacen != null && ajustes != null && !cuentas.ConAjustesNube)
                _ = new ServicioAjustesNube(cuentas, tema, voz, ajustes, m => Debug.LogWarning(m));
            Debug.Log($"PriceMap: app compuesta (mapa → pantalla del mapa), tema {tema.Actual}, filtro {filtro.Actual}" +
                      (ubicacion != null ? $", ubicación {ubicacion.Estado}." : "."));
            return true;
        }
    }
}
