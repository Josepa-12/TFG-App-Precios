using System;
using NUnit.Framework;
using PriceMap.Dominio;
namespace PriceMap.Tests.EditMode
{
    public class PruebasFlujoPregunta
    {
        public static readonly DateTime Ahora = new DateTime(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
        public static FuentesPrecio Fuente(ValorPrecio? valor) => new FuentesPrecio(default, new PrecioWeb(valor, "https://example.org", Ahora));
        public static Concepto Concepto(string id = "sesion", ValorPrecio? valor = null, bool variante = false) =>
            new Concepto(id, "", "Sesión", "sesión", Fuente(valor ?? ValorPrecio.Fijo(5000)), variante ? new[] {
                new Variante(id + "@con-bono", CondicionVariante.DeCliente("con-bono"), Fuente(ValorPrecio.Desde(4000))) } : null);
        public static Lugar Lugar(params Concepto[] conceptos) => new Lugar("clinica-areas", "Clínica Areas", "Clínica", default, default, conceptos: conceptos);
        [Test] public void Uno_SaltaQueUsaste_YAtrasVuelveAHasIdo()
        {
            var f = new FlujoPregunta(Lugar(Concepto()), Ahora); f.HasIdo(true);
            Assert.AreEqual(PasoPregunta.TeCosto, f.Paso); Assert.AreEqual(5000, f.ImporteCent);
            Assert.True(f.Atras()); Assert.AreEqual(PasoPregunta.HasIdo, f.Paso); Assert.False(f.Atras());
        }
        [Test] public void Varios_Elige_YAtrasRecorrePasosVisitados()
        {
            var f = new FlujoPregunta(Lugar(Concepto(), Concepto("consulta")), Ahora); f.HasIdo(true);
            Assert.AreEqual(PasoPregunta.QueUsaste, f.Paso); f.Elegir("consulta");
            Assert.AreEqual(PasoPregunta.TeCosto, f.Paso); f.OtroPrecio(); Assert.AreEqual(PasoPregunta.OtroPrecio, f.Paso);
            f.Atras(); Assert.AreEqual(PasoPregunta.TeCosto, f.Paso); f.Atras(); Assert.AreEqual(PasoPregunta.QueUsaste, f.Paso);
        }
        [Test] public void Variante_ConservaCondicionYPrecioPropio_DesdeConfirmaMinimo()
        {
            var f = new FlujoPregunta(Lugar(Concepto(variante: true)), Ahora); f.HasIdo(true);
            Assert.AreEqual("Sesi\u00f3n", f.Opciones[1].NombreConcepto);
            Assert.AreEqual(2, f.Opciones.Count); Assert.AreEqual("con-bono", f.Opciones[1].Condicion.TipoCliente);
            f.Elegir("sesion@con-bono"); Assert.AreEqual(4000, f.ImporteCent); f.Confirmar(); Assert.AreEqual(PasoPregunta.Gracias, f.Paso);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] public void SinNumero_VaAOtroPrecio(int tipo)
        {
            var fuentes = tipo == 2 ? new FuentesPrecio(default) : Fuente(tipo == 0 ? ValorPrecio.Rango(4000, 6000) : (ValorPrecio?)null);
            var c = new Concepto("consulta", "", "Consulta", "", fuentes);
            var f = new FlujoPregunta(Lugar(c, Concepto()), Ahora); f.HasIdo(true); f.Elegir("consulta");
            Assert.AreEqual(PasoPregunta.OtroPrecio, f.Paso); Assert.IsNull(f.ImporteCent);
        }
        [TestCase(true, PasoPregunta.Gracias)] [TestCase(false, PasoPregunta.GraciasNoFui)]
        public void SinConceptos(bool si, PasoPregunta esperado)
        { var f = new FlujoPregunta(Lugar(), Ahora); f.HasIdo(si); Assert.AreEqual(esperado, f.Paso); }
        [TestCase(0)] [TestCase(-1)] [TestCase(10000001)] public void AporteRechazaImporte(int cent)
        { Assert.Throws<ArgumentException>(() => new Aporte("clinica", "sesion", cent)); }
        [Test] public void AporteValidaIdVarianteYTope()
        {
            var a = new Aporte("clinica", "sesion@bono", 10000000); StringAssert.IsMatch("^[A-Za-z0-9]{20}$", a.Id);
            Assert.Throws<ArgumentException>(() => new Aporte("clinica", "sesion@bono@otro", 100));
        }
        [TestCase(true)] [TestCase(false)] public void Gracias_NoPermiteVolverNiConfirmarOtraVez(bool si)
        {
            var f = new FlujoPregunta(Lugar(Concepto()), Ahora); f.HasIdo(si);
            if (si) f.Confirmar();
            var paso = f.Paso;
            Assert.False(f.Atras()); Assert.AreEqual(paso, f.Paso);
            Assert.Throws<InvalidOperationException>(() => f.Confirmar());
        }
    }
}
