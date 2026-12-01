using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.10, parte 3: importes más repetidos para las pastillas de «otro precio» (regla pura).</summary>
    public class PruebasPreciosAportados
    {
        static readonly DateTime Ahora = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        static AportePrecio F(string concepto, int cent, double diasAtras) => AportePrecio.Fijo(concepto, cent, Ahora.AddDays(-diasAtras));

        static int[] Importes(IEnumerable<AportePrecio> aportes, string concepto) =>
            ReglaPreciosAportados.MasRepetidos(aportes, concepto, Ahora).Select(p => p.ImporteCent).ToArray();

        [Test]
        public void TresMasRepetidos_AIgualdadElMasReciente()
        {
            var aportes = new List<AportePrecio>();
            for (int i = 0; i < 4; i++) aportes.Add(F("menu", 1450, 10 + i));
            aportes.Add(F("menu", 1500, 2)); aportes.Add(F("menu", 1500, 20));
            aportes.Add(F("menu", 1300, 5)); aportes.Add(F("menu", 1300, 6));
            aportes.Add(F("menu", 1600, 1));
            var r = ReglaPreciosAportados.MasRepetidos(aportes, "menu", Ahora);
            CollectionAssert.AreEqual(new[] { 1450, 1500, 1300 }, r.Select(p => p.ImporteCent));
            CollectionAssert.AreEqual(new[] { 4, 2, 2 }, r.Select(p => p.Veces));
            Assert.AreEqual(ParametrosNegocio.PastillasMaximo, r.Count);
        }

        [Test]
        public void AIgualdadDeVecesYFechaElImporteMenor()
        {
            var aportes = new[] { F("menu", 1600, 3), F("menu", 1200, 3) };
            CollectionAssert.AreEqual(new[] { 1200, 1600 }, Importes(aportes, "menu"));
        }

        [Test]
        public void BastaUnAporte()
        {
            CollectionAssert.AreEqual(new[] { 990 }, Importes(new[] { F("menu", 990, 1) }, "menu"));
        }

        [Test]
        public void SoloLosDeEsaVariante()
        {
            var aportes = new[] { F("menu", 1200, 1), F("menu", 1200, 1), F("menu@noche", 1800, 1) };
            CollectionAssert.AreEqual(new[] { 1800 }, Importes(aportes, "menu@noche"));
            CollectionAssert.AreEqual(new[] { 1200 }, Importes(aportes, "menu"));
        }

        [Test]
        public void FueraDeLaVentanaNoCuenta()
        {
            var aportes = new[] { F("menu", 1200, 200), F("menu", 1300, ParametrosNegocio.VentanaAportesDias - 1) };
            CollectionAssert.AreEqual(new[] { 1300 }, Importes(aportes, "menu"));
        }

        [Test]
        public void LosTramosSeIgnoran()
        {
            var aportes = new[]
            {
                AportePrecio.Tramo(TramoGasto.ConceptoGasto, 1000, 2000, Ahora.AddDays(-1)),
                AportePrecio.Tramo("menu", 1000, 2000, Ahora.AddDays(-1)),
                F("menu", 1100, 1),
            };
            Assert.IsEmpty(Importes(aportes, TramoGasto.ConceptoGasto));
            CollectionAssert.AreEqual(new[] { 1100 }, Importes(aportes, "menu"));
        }

        [Test]
        public void LosInvalidosYLosNulosNoCuentan()
        {
            var aportes = new[] { F("menu", 0, 1), F("menu", -5, 1), F("menu", ParametrosNegocio.AporteMaximoCent + 1, 1), null, F("menu", 700, 1) };
            CollectionAssert.AreEqual(new[] { 700 }, Importes(aportes, "menu"));
            Assert.IsEmpty(ReglaPreciosAportados.MasRepetidos(null, "menu", Ahora));
            Assert.IsEmpty(ReglaPreciosAportados.MasRepetidos(aportes, null, Ahora));
        }

        [Test]
        public void UnaFechaFuturaCuentaComoAhora()
        {
            // 1500 «del futuro» (reloj desfasado) empata en fecha con 1400 de ahora mismo: decide el importe
            var aportes = new[] { F("menu", 1500, -3), AportePrecio.Fijo("menu", 1400, Ahora) };
            CollectionAssert.AreEqual(new[] { 1400, 1500 }, Importes(aportes, "menu"));
        }
    }
}
