using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Sonidos;
using PriceMap.Aplicacion;
using UnityEngine;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Sonido que anota lo que debería sonar (historia 5.5).</summary>
    public sealed class SonidosFalsos : ISonidos
    {
        public readonly List<string> Sonados = new List<string>();
        public void Llegada() => Sonados.Add("llegada");
        public void Pregunta() => Sonados.Add("pregunta");
        public void Monedas() => Sonados.Add("monedas");
    }

    /// <summary>Sonidos de recompensa (5.5): síntesis de los tres clips, silencio del móvil y capas.</summary>
    public class PruebasSonidos
    {
        static float Duracion(SintesisSonidos.Nota[] n, float cola = 0) => SintesisSonidos.Muestras(n, cola).Length / (float)SintesisSonidos.Frecuencia;

        [Test] public void Clips_DuranLoEsperado()
        {
            Assert.AreEqual(.64f, Duracion(SintesisSonidos.NotasLlegada), .01f);
            Assert.AreEqual(.45f, Duracion(SintesisSonidos.NotasPregunta), .01f);
            Assert.AreEqual(.76f, Duracion(SintesisSonidos.NotasMonedas, SintesisSonidos.ColaMonedas), .01f);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void Clips_MuestrasEnRangoYBordesCasiCero(int cual)
        {
            var notas = new[] { SintesisSonidos.NotasLlegada, SintesisSonidos.NotasPregunta, SintesisSonidos.NotasMonedas }[cual];
            var m = SintesisSonidos.Muestras(notas, cual == 2 ? SintesisSonidos.ColaMonedas : 0f);
            Assert.IsTrue(m.All(x => x >= -1f && x <= 1f));
            Assert.Less(Mathf.Abs(m[0]), .001f);
            Assert.Less(Mathf.Abs(m[m.Length - 1]), .01f, "Acaba casi en 0, sin chasquido.");
            Assert.Greater(m.Max(), .05f, "No es silencio.");
        }

        [Test] public void Clips_ParcialesYNotasDelSpec()
        {
            Assert.AreEqual(3, SintesisSonidos.NotasLlegada.Length);
            Assert.AreEqual(2, SintesisSonidos.NotasPregunta.Length);
            Assert.AreEqual(4, SintesisSonidos.NotasMonedas.Length);
            Assert.AreEqual(2, SintesisSonidos.NotasPregunta[1].Parciales.Length);
            Assert.AreEqual(2.76f, SintesisSonidos.NotasMonedas[0].Parciales[0].Multiplo, 1e-4f);
        }

        [Test] public void Unity_Silencio_NoSuena_YTrasVolverANormalSuena()
        {
            var o = new GameObject("fuente"); var fuente = o.AddComponent<AudioSource>(); bool silencio = true; int mirado = 0;
            try
            {
                var s = new SonidosUnity(fuente, () => { mirado++; return silencio; });
                Assert.DoesNotThrow(() => { s.Llegada(); s.Pregunta(); s.Monedas(); });
                Assert.AreEqual(3, mirado, "Se mira al sonar, cada vez.");
                silencio = false;
                Assert.DoesNotThrow(() => s.Llegada());
                Assert.AreEqual(4, mirado);
                s.Dispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(o); }
        }

        [Test] public void Nulos_NoFallan() => Assert.DoesNotThrow(() => { var s = new SonidosNulos(); s.Llegada(); s.Pregunta(); s.Monedas(); });

        [Test] public void Capas_SonidosSoloVeAplicacion_YJavaLeeElModoDelTimbre()
        {
            var raiz = Path.Combine(Application.dataPath, "Scripts/Adaptadores/Sonidos");
            var asmdef = File.ReadAllText(Path.Combine(raiz, "PriceMap.Adaptadores.Sonidos.asmdef"));
            StringAssert.Contains("PriceMap.Aplicacion", asmdef); StringAssert.DoesNotContain("PriceMap.UI", asmdef);
            var java = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins/Android/PuenteSilencio.java"));
            StringAssert.Contains("package com.pricemap.sonido;", java);
            StringAssert.Contains("getRingerMode() != AudioManager.RINGER_MODE_NORMAL", java);
            var android = File.ReadAllText(Path.Combine(raiz, "SilencioAndroid.cs"));
            StringAssert.Contains("com.pricemap.sonido.PuenteSilencio", android);
        }
    }
}
