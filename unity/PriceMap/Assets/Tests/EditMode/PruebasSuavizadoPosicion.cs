using System;
using NUnit.Framework;
using PriceMap.Dominio;
using PriceMap.UI;

namespace PriceMap.Tests.EditMode
{
    public class PruebasSuavizadoPosicion
    {
        static Coordenada M(double metros) => new Coordenada(
            metros / Coordenada.RadioTierraMetros * 180 / Math.PI, 0);

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void LecturasCadaSegundo_A14MetrosPorSegundo_NoFrenaEntreLecturas(int fps)
        {
            var suave = new SuavizadoPosicion();
            var anterior = suave.Actualizar(M(0), 0, false);
            double minimo = double.MaxValue, maximo = 0, suma = 0;
            for (int lectura = 1; lectura <= 20; lectura++)
            {
                var objetivo = M(14 * lectura);
                // Los avisos de posición no consumen tiempo ni teletransportan.
                Assert.Less(anterior.DistanciaMetros(suave.Actualizar(objetivo, 0, false)), 1e-6);
                for (int frame = 0; frame < fps; frame++)
                {
                    var actual = suave.Actualizar(objetivo, 1.0 / fps, false);
                    double paso = anterior.DistanciaMetros(actual);
                    minimo = Math.Min(minimo, paso);
                    maximo = Math.Max(maximo, paso);
                    suma += paso;
                    anterior = actual;
                }
            }
            double media = suma / (20 * fps);
            Assert.AreEqual(14.0 / fps, media, 1e-6);
            Assert.LessOrEqual(maximo, 2 * media);
            Assert.Greater(minimo, 0.99 * media, "Incluye los fotogramas a ambos lados de cada lectura.");
        }

        [Test]
        public void MedioSegundo_Mitad_YTrasDiezSegundosSinDatos_ExactamenteElUltimo()
        {
            var suave = new SuavizadoPosicion();
            suave.Actualizar(M(0), 0, false);
            Assert.Less(M(7).DistanciaMetros(suave.Actualizar(M(14), 0.5, false)), 1e-6);
            for (int i = 0; i < 600; i++)
            {
                var actual = suave.Actualizar(M(14), 1.0 / 60, false);
                Assert.LessOrEqual(M(0).DistanciaMetros(actual), 14 + 1e-6, "Cero extrapolación: cumple el límite de 1,5 s.");
            }
            Assert.AreEqual(M(14), suave.Posicion.Value);
        }

        [Test]
        public void SaltoGps150Metros_YRecuperacionOAccesibilidad_SonInmediatos()
        {
            var suave = new SuavizadoPosicion();
            suave.Actualizar(M(0), 0, false);
            Assert.AreEqual(M(150), suave.Actualizar(M(150), 0, false));
            Assert.AreEqual(M(164), suave.Actualizar(M(164), 0, true));
            Assert.AreEqual(M(178), suave.Actualizar(M(178), 0.1, true));
            Assert.Less(M(185).DistanciaMetros(suave.Actualizar(M(192), 0.5, false)), 1e-6);
        }

        [TestCase(99.9, false)]
        [TestCase(100.1, true)]
        public void UmbralSeMideDesdeElPuntoVisible(double distancia, bool salta)
        {
            var suave = new SuavizadoPosicion();
            suave.Actualizar(M(0), 0, false);
            suave.Actualizar(M(14), 0.5, false);
            var actual = suave.Actualizar(M(7 + distancia), 0, false);
            Assert.Less(actual.DistanciaMetros(M(salta ? 7 + distancia : 7)), 1e-6);
        }

        [Test]
        public void ObjetivoNuevoAMitad_NoSaltaNiReiniciaDesdeLaLecturaAnterior()
        {
            var suave = new SuavizadoPosicion();
            suave.Actualizar(M(0), 0, false);
            suave.Actualizar(M(14), 0.5, false);
            Assert.Less(M(7).DistanciaMetros(suave.Actualizar(M(21), 0, false)), 1e-6);
            Assert.Less(M(14).DistanciaMetros(suave.Actualizar(M(21), 0.5, false)), 1e-6);
        }

        [Test]
        public void DtInvalidoNoAvanza_YAntimeridianoUsaElCaminoCorto()
        {
            var suave = new SuavizadoPosicion();
            var a = new Coordenada(0, 179.9998);
            var b = new Coordenada(0, -179.9998);
            suave.Actualizar(a, 0, false);
            foreach (double dt in new[] { -1.0, double.NaN, double.PositiveInfinity })
                Assert.Less(a.DistanciaMetros(suave.Actualizar(b, dt, false)), 1e-6);
            Assert.Less(new Coordenada(0, -180).DistanciaMetros(suave.Actualizar(b, 0.5, false)), 1e-6);
            Assert.AreEqual(b, suave.Actualizar(b, 0.5, false));
        }
    }
}
