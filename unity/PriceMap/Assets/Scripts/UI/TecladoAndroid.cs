using UnityEngine;

namespace PriceMap.UI
{
    /// <summary>El teclado de Android de un campo enfocado.</summary>
    internal static class TecladoAndroid
    {
        /// <summary>
        /// Android, por defecto, se queda el primer toque fuera del teclado (solo lo cierra) y, mientras está abierto,
        /// Unity da la app por perdida de foco: deja de dibujar y apaga el GPS (UnityPlayer.handleFocus). Pasando los
        /// toques, el toque llega a la app y esta sigue a la vista y en marcha. Se llama antes de que salga el teclado.
        /// </summary>
        public static void PasarToques(bool pasar)
        {
            Pasados = pasar;
#if UNITY_ANDROID && !UNITY_EDITOR
            TouchScreenKeyboard.Android.consumesOutsideTouches = !pasar;
#endif
        }

        /// <summary>Altura cubierta por el teclado en pixeles, incluso cuando Keyboard.area no la publica.</summary>
        public static float Alto
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!TouchScreenKeyboard.visible) return 0f;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var window = activity.Call<AndroidJavaObject>("getWindow");
                using var view = window.Call<AndroidJavaObject>("getDecorView");
                using var rect = new AndroidJavaObject("android.graphics.Rect");
                view.Call("getWindowVisibleDisplayFrame", rect);
                // Si Android ya ha reducido la superficie de Unity, no se resta por segunda vez.
                return Mathf.Max(0f, Screen.height - rect.Get<int>("bottom"));
#else
                return TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0f;
#endif
            }
        }

        /// <summary>Lo último pedido (para las pruebas).</summary>
        internal static bool Pasados { get; private set; }
    }
}
