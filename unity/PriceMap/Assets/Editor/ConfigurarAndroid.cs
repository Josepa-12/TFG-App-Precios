using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PriceMap.EditorTools
{
    /// <summary>
    /// Ajustes de la app para Android y compilación de la APK (sin Google Play).
    /// Menú: PriceMap ▸ Configurar Android / Compilar APK. Por lotes:
    /// Unity -batchmode -quit -buildTarget Android -projectPath unity/PriceMap -executeMethod PriceMap.EditorTools.ConfigurarAndroid.CompilarApk
    /// </summary>
    public static class ConfigurarAndroid
    {
        public const string NombreApp = "PriceMap";
        public const string Identificador = "com.pricemap.app";
        public const string RutaApk = "Builds/PriceMap.apk";

        [MenuItem("PriceMap/Configurar Android")]
        public static void Configurar()
        {
            PlayerSettings.productName = NombreApp;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, Identificador);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35; // API 35 (Android 15): el enum no tiene nombre para ella
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Activity y no GameActivity (historia 2.8, parte 2): con GameActivity la pausa la hace la parte nativa y no
            // se puede evitar; con Activity, ActividadPrincipal (ActividadAndroid) no pausa Unity navegando
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;

            // Solo vertical (UX-DR22)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            EditorUserBuildSettings.buildAppBundle = false; // APK instalable a mano
            PonerIconos();
            QuitarLogoUnity();
            ConfigurarNotificaciones();
            AssetDatabase.SaveAssets();
            Debug.Log($"PriceMap: Android configurado ({Identificador}, minSdk 26, targetSdk 35, IL2CPP ARM64, vertical, Activity).");
        }

        /// <summary>Sin el logo de Unity al abrir: en Android sale la pantalla de inicio propia (PuenteInicio); en PC, nada.</summary>
        public static void QuitarLogoUnity()
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
        }

        public const string IconoApp = "Assets/Iconos/IconoApp.png";       // logo redondeado (clásico y PC)
        public const string IconoFondo = "Assets/Iconos/IconoFondo.png";   // adaptativo: el dibujo entero en la zona visible
        public const string IconoFrente = "Assets/Iconos/IconoFrente.png"; // adaptativo: capa delantera vacía

        /// <summary>
        /// Icono de la app: el de siempre (PC y Android antiguo) y el adaptativo de Android 8+, que cada móvil
        /// recorta con su forma (círculo, squircle…). El dibujo va entero en el fondo, dentro de los 72 dp de 108 visibles.
        /// </summary>
        public static void PonerIconos()
        {
            var app = AssetDatabase.LoadAssetAtPath<Texture2D>(IconoApp);
            var fondo = AssetDatabase.LoadAssetAtPath<Texture2D>(IconoFondo);
            var frente = AssetDatabase.LoadAssetAtPath<Texture2D>(IconoFrente);
            if (app == null || fondo == null || frente == null)
            {
                Debug.LogError("PriceMap: faltan los iconos en Assets/Iconos.");
                return;
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { app }, IconKind.Any);
            Poner(UnityEditor.Android.AndroidPlatformIconKind.Legacy, app);
            Poner(UnityEditor.Android.AndroidPlatformIconKind.Round, app);
            Poner(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, fondo, frente); // capa 0 fondo, capa 1 frente
        }

        public const string IconoNotificacion = "Assets/Iconos/IconoNotificacion.png"; // silueta blanca del pin
        /// <summary>Nombre del icono pequeño de las notificaciones (drawable que genera el paquete).</summary>
        public const string IdIconoNotificacion = "icono_notificacion";

        /// <summary>
        /// Paquete Mobile Notifications (historia 4.3): icono pequeño blanco (sin él, Android pinta un cuadrado blanco) y
        /// notificaciones programadas que vuelven tras reiniciar el móvil. Lo guarda en ProjectSettings/NotificationsSettings.asset.
        /// </summary>
        public static void ConfigurarNotificaciones()
        {
            if (AssetImporter.GetAtPath(IconoNotificacion) is TextureImporter importador
                && (!importador.isReadable || importador.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importador.isReadable = true; // el paquete lo exige para generar los drawables
                importador.textureCompression = TextureImporterCompression.Uncompressed;
                importador.SaveAndReimport();
            }
            var icono = AssetDatabase.LoadAssetAtPath<Texture2D>(IconoNotificacion);
            if (icono == null) { Debug.LogError("PriceMap: falta " + IconoNotificacion + "."); return; }
            Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
            Unity.Notifications.NotificationSettings.AndroidSettings.ClearDrawableResources(); // solo este icono
            Unity.Notifications.NotificationSettings.AndroidSettings.AddDrawableResource(IdIconoNotificacion, icono,
                Unity.Notifications.NotificationIconType.Small);
        }

        static void Poner(PlatformIconKind tipo, params Texture2D[] capas)
        {
            var iconos = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, tipo);
            foreach (var icono in iconos) icono.SetTextures(capas);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, tipo, iconos);
        }

        [MenuItem("PriceMap/Compilar APK")]
        public static void CompilarApk()
        {
            // La APK se compila desde la escena guardada en disco: guardar antes lo que haya sin guardar
            if (!Application.isBatchMode && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Configurar();
            if (!File.Exists(PrepararEscenaPrincipal.RutaEscena)) PrepararEscenaPrincipal.Crear();
            Directory.CreateDirectory(Path.GetDirectoryName(RutaApk));
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            if (!ResolverDependencias())
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // Las tablas de Localization viajan como contenido de Addressables: se construye antes de la APK
            AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetSettings.BuildPlayerContent(out var contenido);
            if (!string.IsNullOrEmpty(contenido.Error))
            {
                Debug.LogError("PriceMap: falló el contenido de Addressables: " + contenido.Error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            var informe = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PrepararEscenaPrincipal.RutaEscena },
                locationPathName = RutaApk,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });

            // Sin sus bibliotecas la app iría igual, callada y sin servidor: mejor que falle aquí
            if (informe.summary.result == BuildResult.Succeeded && !LlevaFirestore(RutaApk))
            {
                Debug.LogError("PriceMap: la APK no lleva las bibliotecas de Firestore (plantillas Gradle de Assets/Plugins/Android).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Terminar(informe, RutaApk);
        }

        static bool LlevaFirestore(string apk)
        {
            using (var zip = System.IO.Compression.ZipFile.OpenRead(apk))
                return zip.GetEntry("lib/arm64-v8a/libFirebaseCppFirestore.so") != null;
        }

        /// <summary>
        /// Dependencias Android de Firebase (historia 3.2): EDM4U las pone en las plantillas Gradle de Assets/Plugins/Android
        /// y copia las bibliotecas del SDK a Assets/GeneratedLocalRepo. Por su nombre: EDM4U llega como .tgz (firebase/LEEME.md).
        /// </summary>
        static bool ResolverDependencias()
        {
            if (!File.Exists("Assets/google-services.json"))
                Debug.LogWarning("PriceMap: falta Assets/google-services.json (firebase/LEEME.md); la app irá sin cuenta ni servidor.");
            var resolver = System.Type.GetType("GooglePlayServices.PlayServicesResolver, Google.JarResolver")
                ?.GetMethod("ResolveSync", new[] { typeof(bool) });
            if (resolver == null)
            {
                Debug.LogError("PriceMap: no se encuentra EDM4U; descarga el SDK con firebase/descargar-sdk.ps1.");
                return false;
            }
            bool ok = (bool)resolver.Invoke(null, new object[] { true });
            if (!ok) Debug.LogError("PriceMap: EDM4U no pudo resolver las dependencias Android de Firebase.");
            return ok;
        }

        /// <summary>
        /// Ejecutable de Windows solo para comprobar la interfaz sin móvil: lanzado con
        /// "-captura &lt;carpeta&gt;" guarda una captura en cada tema y sale (CapturaPruebas).
        /// </summary>
        public static void CompilarPcPruebas()
        {
            const string ruta = "Builds/PC/PriceMap.exe";
            if (!File.Exists(PrepararEscenaPrincipal.RutaEscena)) PrepararEscenaPrincipal.Crear();
            // El contenido de Addressables se construye para la plataforma activa: tiene que ser Windows
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetSettings.BuildPlayerContent(out var contenido);
            if (!string.IsNullOrEmpty(contenido.Error))
            {
                Debug.LogError("PriceMap: falló el contenido de Addressables: " + contenido.Error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 412;  // ancho de referencia de EXPERIENCE.md (dp)
            PlayerSettings.defaultScreenHeight = 915;
            PlayerSettings.resizableWindow = false;
            PonerIconos();
            QuitarLogoUnity();
            var informe = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PrepararEscenaPrincipal.RutaEscena },
                locationPathName = ruta,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Terminar(informe, ruta);
        }

        static void Terminar(BuildReport informe, string ruta)
        {
            bool ok = informe.summary.result == BuildResult.Succeeded;
            Debug.Log(ok
                ? $"PriceMap: compilación creada en {ruta} ({informe.summary.totalSize / (1024 * 1024)} MB)."
                : $"PriceMap: la compilación ha fallado ({informe.summary.result}, {informe.summary.totalErrors} errores).");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
