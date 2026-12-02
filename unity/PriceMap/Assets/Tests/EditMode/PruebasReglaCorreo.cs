using NUnit.Framework;
using PriceMap.Dominio;
namespace PriceMap.Tests.EditMode
{
    public class PruebasReglaCorreo
    {
        [TestCase(" Info@X.es ", "info@x.es", true)]
        [TestCase("i nfo@x.es", "info@x.es", true)]
        [TestCase("otro@x.es", "info@x.es", false)]
        [TestCase(null, null, false)]
        [TestCase("", "", false)]
        public void Coincide(string cuenta, string contacto, bool coincide) => Assert.AreEqual(coincide, ReglaCorreo.Coincide(cuenta, contacto));
        [TestCase("info@clinicaareas.es", "i***@clinicaareas.es")]
        [TestCase(" C@X.es ", "c***@x.es")]
        [TestCase(null, "")]
        public void Mascara(string correo, string esperado) => Assert.AreEqual(esperado, ReglaCorreo.Enmascarar(correo));
    }
}
