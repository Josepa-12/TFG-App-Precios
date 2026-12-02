#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
namespace PriceMap.Adaptadores.Sonidos
{
    public sealed class SilencioAndroid
    {
        public bool EstaEnSilencio()
        {
            try { using var puente = new AndroidJavaClass("com.pricemap.sonido.PuenteSilencio"); return puente.CallStatic<bool>("estaEnSilencio"); }
            catch (Exception e) { Debug.LogWarning("PriceMap: no se pudo leer el modo de sonido: " + e.Message); return true; }
        }
    }
}
#endif
