using System;
using System.Threading;
using PriceMap.Aplicacion;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Android;
#endif

namespace PriceMap.Adaptadores.Sistema
{
    /// <summary>
    /// Permiso de notificaciones (historia 3.1): POST_NOTIFICATIONS desde Android 13 (ya en el manifiesto,
    /// PermisosUbicacionAndroid). En Android anterior, en el editor y en PC está concedido sin diálogo. La respuesta puede
    /// llegar desde otro hilo: se aplica en el que creó este objeto (el principal).
    /// </summary>
    public class NotificacionesAndroid : INotificaciones
    {
        /// <summary>Primera versión de Android (API) que pide permiso para las notificaciones.</summary>
        internal const int Android13 = 33;

        readonly IPermisoNotificaciones permiso;
        readonly SynchronizationContext hilo = SynchronizationContext.Current;
        readonly PreguntaPermiso pregunta = new PreguntaPermiso();
        bool denegado, explicaba;

        public NotificacionesAndroid() : this(PermisoReal()) { }

        internal NotificacionesAndroid(IPermisoNotificaciones permiso) =>
            this.permiso = permiso ?? throw new ArgumentNullException(nameof(permiso));

        public EstadoNotificaciones Estado =>
            Concedido ? EstadoNotificaciones.Concedido : denegado ? EstadoNotificaciones.Denegado : EstadoNotificaciones.SinPermiso;

        public bool PuedePedir => pregunta.PuedePedir;
        public event Action Cambiado;

        bool Concedido => permiso.Version < Android13 || permiso.Concedido;

        public void PedirPermiso()
        {
            if (Concedido) { Cambiado?.Invoke(); return; }
            explicaba = permiso.Explica;
            permiso.Pedir(respuesta =>
            {
                if (hilo != null) hilo.Post(_ => Responder(respuesta), null);
                else Responder(respuesta);
            });
        }

        /// <summary>La pantalla de PriceMap en los Ajustes del móvil (como UbicacionGps con el permiso bloqueado).</summary>
        public void AbrirAjustes()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var jugador = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var actividad = jugador.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS");
                using var claseUri = new AndroidJavaClass("android.net.Uri");
                using var uri = claseUri.CallStatic<AndroidJavaObject>("parse", "package:" + actividad.Call<string>("getPackageName"));
                intent.Call<AndroidJavaObject>("setData", uri)?.Dispose();
                intent.Call<AndroidJavaObject>("addFlags", 0x10000000)?.Dispose(); // FLAG_ACTIVITY_NEW_TASK
                actividad.Call("startActivity", intent);
            }
            catch (Exception e)
            {
                Debug.LogWarning("PriceMap: no se pudieron abrir los ajustes de la app: " + e.Message);
            }
#endif
        }

        /// <summary>Canal de las preguntas de llegada (historia 4.3): importancia por defecto, sin sonido propio.</summary>
        internal const string CanalPreguntas = "preguntas";
        /// <summary>Icono pequeño blanco (drawable del paquete; ConfigurarAndroid.IdIconoNotificacion).</summary>
        internal const string IconoPequeno = "icono_notificacion";

        /// <summary>
        /// Id numérico de la notificación: FNV-1a de 32 bits del id de texto, positivo. Estable entre ejecuciones (no como
        /// string.GetHashCode), para poder cancelarla tras reiniciar la app.
        /// </summary>
        public static int IdNumerico(string id)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in id ?? "") { h ^= c; h *= 16777619; }
                int n = (int)(h & 0x7FFFFFFF);
                return n == 0 ? 1 : n;
            }
        }

        /// <summary>Programa la notificación (historia 4.3) en el canal «Preguntas». En PC y el editor, nada.</summary>
        public void Programar(string id, string titulo, string texto, DateTime cuando, string datos)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AsegurarCanal();
                var notificacion = new Unity.Notifications.Android.AndroidNotification(titulo, texto, cuando.ToUniversalTime())
                {
                    IntentData = datos,
                    ShouldAutoCancel = true,
                    SmallIcon = IconoPequeno,
                };
                Unity.Notifications.Android.AndroidNotificationCenter.SendNotificationWithExplicitID(notificacion, CanalPreguntas, IdNumerico(id));
            }
            catch (Exception e)
            {
                Debug.LogWarning("PriceMap: no se pudo programar la notificación: " + e.Message);
            }
#endif
        }

        /// <summary>Canal de los avisos de cambio de precio (historia 7.3).</summary>
        internal const string CanalAvisosPrecio = "avisos_precio";

        /// <summary>Muestra ya la notificación (historia 7.3) en el canal «Avisos de precio». En PC y el editor, nada.</summary>
        public void Mostrar(string id, string titulo, string texto, string datos)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AsegurarCanalAvisosPrecio();
                var notificacion = new Unity.Notifications.Android.AndroidNotification(titulo, texto, DateTime.UtcNow)
                {
                    IntentData = datos,
                    ShouldAutoCancel = true,
                    SmallIcon = IconoPequeno,
                };
                Unity.Notifications.Android.AndroidNotificationCenter.SendNotificationWithExplicitID(notificacion, CanalAvisosPrecio, IdNumerico(id));
            }
            catch (Exception e)
            {
                Debug.LogWarning("PriceMap: no se pudo mostrar la notificación: " + e.Message);
            }
#endif
        }

        /// <summary>Quita la notificación, programada o mostrada. En PC y el editor, nada.</summary>
        public void Cancelar(string id)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Unity.Notifications.Android.AndroidNotificationCenter.CancelNotification(IdNumerico(id)); }
            catch (Exception e) { Debug.LogWarning("PriceMap: no se pudo cancelar la notificación: " + e.Message); }
#endif
        }

        /// <summary>
        /// Los datos de la notificación con la que se abrió la actividad (getIntent, que ActividadPrincipal pone al día en
        /// onNewIntent), y se quitan del intent para no tomarlos otra vez al volver delante. En PC y el editor, null.
        /// </summary>
        public string TomarAbierta()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var tocada = Unity.Notifications.Android.AndroidNotificationCenter.GetLastNotificationIntent();
                if (tocada == null) return null;
                using (var jugador = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var actividad = jugador.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = actividad.Call<AndroidJavaObject>("getIntent"))
                {
                    intent?.Call("removeExtra", "com.unity.NotificationID");
                    intent?.Call("removeExtra", "unityNotification");
                }
                string datos = tocada.Notification.IntentData;
                Debug.Log("PriceMap: notificación tocada (" + (datos != null ? "con datos" : "sin datos") + ").");
                return string.IsNullOrEmpty(datos) ? null : datos;
            }
            catch (Exception e)
            {
                Debug.LogWarning("PriceMap: no se pudo leer la notificación tocada: " + e.Message);
                return null;
            }
#else
            return null;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        bool canal, canalAvisosPrecio;

        void AsegurarCanalAvisosPrecio()
        {
            if (canalAvisosPrecio) return;
            Unity.Notifications.Android.AndroidNotificationCenter.RegisterNotificationChannel(
                new Unity.Notifications.Android.AndroidNotificationChannel(CanalAvisosPrecio, "Avisos de precio",
                    "Te avisa cuando cambia el precio de un lugar que vigilas", Unity.Notifications.Android.Importance.Default)
                {
                    LockScreenVisibility = Unity.Notifications.Android.LockScreenVisibility.Private,
                });
            canalAvisosPrecio = true;
        }

        void AsegurarCanal()
        {
            if (canal) return;
            // Privada: con el móvil bloqueado no se ve el lugar (puede ser un dato de salud)
            Unity.Notifications.Android.AndroidNotificationCenter.RegisterNotificationChannel(
                new Unity.Notifications.Android.AndroidNotificationChannel(CanalPreguntas, "Preguntas",
                    "Te pregunta qué tal en el sitio al que fuiste", Unity.Notifications.Android.Importance.Default)
                {
                    LockScreenVisibility = Unity.Notifications.Android.LockScreenVisibility.Private,
                });
            canal = true;
        }
#endif

        /// <summary>Quita todas las notificaciones de la app, programadas o mostradas (al salir de la cuenta). En PC, nada.</summary>
        public void CancelarTodas()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Unity.Notifications.Android.AndroidNotificationCenter.CancelAllNotifications(); }
            catch (Exception e) { Debug.LogWarning("PriceMap: no se pudieron cancelar las notificaciones: " + e.Message); }
#endif
        }

        // null: diálogo cerrado sin responder (queda como estaba)
        void Responder(bool? concedido)
        {
            if (concedido == true) denegado = false;
            else if (concedido == false)
            {
                denegado = true;
                pregunta.Denegar(explicaba, permiso.Explica);
            }
            Cambiado?.Invoke();
        }

        static IPermisoNotificaciones PermisoReal()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new PermisoAndroid();
#else
            return new PermisoConcedido();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        class PermisoAndroid : IPermisoNotificaciones
        {
            const string Permiso = "android.permission.POST_NOTIFICATIONS";
            int version;

            public int Version
            {
                get
                {
                    if (version != 0) return version;
                    using var clase = new AndroidJavaClass("android.os.Build$VERSION");
                    return version = clase.GetStatic<int>("SDK_INT");
                }
            }

            public bool Concedido => Permission.HasUserAuthorizedPermission(Permiso);
            public bool Explica => Permission.ShouldShowRequestPermissionRationale(Permiso);

            public void Pedir(Action<bool?> respuesta)
            {
                var respuestas = new PermissionCallbacks();
                respuestas.PermissionGranted += _ => respuesta(true);
                respuestas.PermissionDenied += _ => respuesta(false);
                respuestas.PermissionRequestDismissed += _ => respuesta(null);
                Permission.RequestUserPermission(Permiso, respuestas);
            }
        }
#else
        class PermisoConcedido : IPermisoNotificaciones
        {
            public int Version => Android13;
            public bool Concedido => true;
            public bool Explica => false;
            public void Pedir(Action<bool?> respuesta) => respuesta(true);
        }
#endif
    }

    /// <summary>Lo que NotificacionesAndroid necesita del móvil; las pruebas usan uno falso.</summary>
    internal interface IPermisoNotificaciones
    {
        /// <summary>Versión de Android (API).</summary>
        int Version { get; }
        bool Concedido { get; }
        /// <summary>Android aconseja explicar el permiso (shouldShowRequestPermissionRationale).</summary>
        bool Explica { get; }
        /// <summary>Lanza el diálogo; la respuesta (true, false o null si se cierra sin responder) puede llegar desde otro hilo.</summary>
        void Pedir(Action<bool?> respuesta);
    }
}
