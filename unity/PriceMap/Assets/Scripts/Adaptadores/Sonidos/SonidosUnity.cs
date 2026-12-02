using System;
using PriceMap.Aplicacion;
using UnityEngine;
namespace PriceMap.Adaptadores.Sonidos
{
    public sealed class SonidosUnity : ISonidos, IDisposable
    {
        readonly AudioSource fuente; readonly Func<bool> estaEnSilencio;
        readonly AudioClip llegada, pregunta, monedas;
        public SonidosUnity(AudioSource fuente, Func<bool> estaEnSilencio = null)
        { this.fuente = fuente; this.estaEnSilencio = estaEnSilencio ?? (() => false); llegada = SintesisSonidos.Llegada(); pregunta = SintesisSonidos.Pregunta(); monedas = SintesisSonidos.Monedas(); }
        void Reproducir(AudioClip clip) { if (fuente != null && !estaEnSilencio()) fuente.PlayOneShot(clip); }
        public void Llegada() => Reproducir(llegada); public void Pregunta() => Reproducir(pregunta); public void Monedas() => Reproducir(monedas);
        public void Dispose() { Quitar(llegada); Quitar(pregunta); Quitar(monedas); }
        static void Quitar(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
    }
}
