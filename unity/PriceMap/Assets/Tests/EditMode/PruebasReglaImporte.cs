using System.Globalization;
using NUnit.Framework;
using PriceMap.Dominio;
namespace PriceMap.Tests.EditMode
{
    public class PruebasReglaImporte
    {
        [TestCase("14", 1400)] [TestCase("14,5", 1450)] [TestCase("14,50", 1450)]
        [TestCase("14.5", 1450)] [TestCase("14.50 \u20ac", 1450)] [TestCase(" 7 ", 700)]
        [TestCase(" \u20ac 14,50 \u20ac ", 1450)] [TestCase("0.01", 1)] [TestCase("100000", 10000000)]
        [TestCase("14,", 1400)] [TestCase("14.", 1400)] [TestCase(",5", 50)] [TestCase(".5", 50)]
        public void LeeSinDependerDeCultura(string texto, int esperado)
        {
            var anterior = CultureInfo.CurrentCulture;
            try {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                var r = ReglaImporte.Leer(texto); Assert.True(r.Ok); Assert.AreEqual(esperado, r.ImporteCent); Assert.IsNull(r.Motivo);
            } finally { CultureInfo.CurrentCulture = anterior; }
        }
        [TestCase("14,555", MotivoImporte.NoValido)] [TestCase("abc", MotivoImporte.NoValido)]
        [TestCase("", MotivoImporte.NoValido)] [TestCase(null, MotivoImporte.NoValido)]
        [TestCase("1,000.00", MotivoImporte.NoValido)] [TestCase("1e3", MotivoImporte.NoValido)]
        [TestCase("0", MotivoImporte.Cero)] [TestCase("-3", MotivoImporte.Cero)]
        [TestCase("200000", MotivoImporte.Alto)] [TestCase("100000.01", MotivoImporte.Alto)]
        [TestCase("999999999999999999999999999999999999999", MotivoImporte.Alto)]
        public void RechazaConMotivo(string texto, MotivoImporte esperado)
        { var r = ReglaImporte.Leer(texto); Assert.False(r.Ok); Assert.IsNull(r.ImporteCent); Assert.AreEqual(esperado, r.Motivo); }
        [TestCase(1450, 1500)] [TestCase(1449, 1400)] [TestCase(30, 100)]
        [TestCase(0, 100)] [TestCase(-300, 100)] [TestCase(100, 100)]
        [TestCase(ParametrosNegocio.AporteMaximoCent + 30, ParametrosNegocio.AporteMaximoCent)]
        [TestCase(int.MaxValue, ParametrosNegocio.AporteMaximoCent)]
        public void Redondea(int cent, int esperado) { Assert.AreEqual(esperado, ReglaImporte.RedondearEuro(cent)); }
    }
}
