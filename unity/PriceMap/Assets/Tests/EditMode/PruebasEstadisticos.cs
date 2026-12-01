using System;
using NUnit.Framework;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Mediana y percentiles «R-7» en céntimos (historia 4.10).</summary>
    public class PruebasEstadisticos
    {
        [Test]
        public void MedianaImparEsElCentral()
        {
            Assert.AreEqual(5000, Estadisticos.Mediana(new[] { 6000, 4500, 5000 }));
        }

        [Test]
        public void MedianaParEsLaMediaDeLosCentrales()
        {
            Assert.AreEqual(4750, Estadisticos.Mediana(new[] { 4000, 4500, 5000, 6000 }));
        }

        [Test]
        public void ElMedioCentimoSubeAlRedondear()
        {
            Assert.AreEqual(2, Estadisticos.Mediana(new[] { 1, 2 }), "1,5 céntimos → 2");
            Assert.AreEqual(101, Estadisticos.Mediana(new[] { 100, 101 }));
            Assert.AreEqual(100, Estadisticos.Percentil(new[] { 100, 101 }, 49), "0,49 → abajo");
        }

        [Test]
        public void PercentilesConInterpolacionLineal()
        {
            var v = new[] { 2500, 1200, 2000, 1500 };
            Assert.AreEqual(1425, Estadisticos.Percentil(v, 25));
            Assert.AreEqual(2125, Estadisticos.Percentil(v, 75));
            Assert.AreEqual(2225, Estadisticos.Percentil(new[] { 2000, 2500, 3000, 4000 }, 15));
        }

        [Test]
        public void ExtremosYUnSoloValor()
        {
            var v = new[] { 300, 100, 200 };
            Assert.AreEqual(100, Estadisticos.Percentil(v, 0));
            Assert.AreEqual(300, Estadisticos.Percentil(v, 100));
            Assert.AreEqual(700, Estadisticos.Percentil(new[] { 700 }, 25));
        }

        [Test]
        public void NoCambiaLaListaQueRecibe()
        {
            var v = new[] { 3, 1, 2 };
            Estadisticos.Mediana(v);
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, v);
        }

        [Test]
        public void ImportesGrandesNoDesbordan()
        {
            Assert.AreEqual(9999999, Estadisticos.Mediana(new[] { 9999998, 10000000 }));
            Assert.AreEqual(int.MaxValue - 1, Estadisticos.Mediana(new[] { int.MaxValue - 2, int.MaxValue - 1, int.MaxValue }));
        }

        [Test]
        public void EntradasInvalidasSeRechazan()
        {
            Assert.Throws<ArgumentException>(() => Estadisticos.Mediana(new int[0]));
            Assert.Throws<ArgumentException>(() => Estadisticos.Mediana(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => Estadisticos.Percentil(new[] { 1 }, 101));
            Assert.Throws<ArgumentOutOfRangeException>(() => Estadisticos.Percentil(new[] { 1 }, -1));
        }
    }
}
