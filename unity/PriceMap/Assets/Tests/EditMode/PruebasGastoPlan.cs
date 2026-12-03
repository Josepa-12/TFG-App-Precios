using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 9.2: gasto estimado del plan. Cada fila de la matriz de la spec, en céntimos exactos, y el formato.</summary>
    public class PruebasGastoPlan
    {
        static readonly DateTime Ahora = new DateTime(2026, 12, 3, 20, 0, 0, DateTimeKind.Unspecified);
        static readonly DateTime Consulta = new DateTime(2026, 12, 1);
        static readonly Coordenada Sitio = new Coordenada(36.7780, -6.3520);

        static FuentesPrecio Web(Plantilla plantilla, ValorPrecio? valor) =>
            new FuentesPrecio(plantilla, new PrecioWeb(valor, "https://ejemplo.es", Consulta));

        static Concepto Concepto(Plantilla plantilla, string id, string unidad, ValorPrecio? valor, IReadOnlyList<Variante> variantes = null) =>
            new Concepto(id, "Area", id, unidad, Web(plantilla, valor), variantes);

        static Lugar Lugar(string id, Plantilla plantilla, params Concepto[] conceptos) =>
            new Lugar(id, id, "Tipo", plantilla, Sitio, conceptos: conceptos);

        static Lugar Bar(int min = 1000, int? max = 2000) =>
            Lugar("bar", Plantilla.Hosteleria, Concepto(Plantilla.Hosteleria, "bar/gasto-persona", "persona", ValorPrecio.Rango(min, max)));
        static Lugar Cueva() => Lugar("cueva", Plantilla.Ocio,
            Concepto(Plantilla.Ocio, "cueva/entrada", "persona", ValorPrecio.Fijo(800)),
            Concepto(Plantilla.Ocio, "cueva/guiada", "visita", ValorPrecio.Fijo(1200)));
        static Lugar Pistas() => Lugar("pistas", Plantilla.Ocio, Concepto(Plantilla.Ocio, "pistas/pista", "hora de pista", ValorPrecio.Fijo(2000)));

        static GastoPlan Calcular(int personas, IEnumerable<Parada> paradas, params Lugar[] lugares)
        {
            var plan = new Plan(personas, paradas.ToList());
            return CalculadoraPlan.Calcular(plan, id => lugares.FirstOrDefault(l => l.Id == id), Ahora, Ahora);
        }

        static GastoPlan Calcular(int personas, params Lugar[] lugares) =>
            Calcular(personas, lugares.Select(l => Parada.DeLugar(l.Id)), lugares);

        // ── Matriz ──

        [Test]
        public void Hosteleria_RangoPorPersona_40a80()
        {
            var g = Calcular(4, Bar());
            Assert.AreEqual(4000, g.MinCent); Assert.AreEqual(8000, g.MaxCent);
            Assert.AreEqual(4000, g.Paradas[0].MinCent); Assert.IsTrue(g.Paradas[0].PorPersona);
        }

        [Test]
        public void Entradas_PorPersona_32()
        {
            var plan = new Plan(4, new[] { Parada.DeLugar("cueva", new[] { "cueva/entrada" }) });
            var g = CalculadoraPlan.Calcular(plan, _ => Cueva(), Ahora, Ahora);
            Assert.AreEqual(3200, g.MinCent); Assert.AreEqual(3200, g.MaxCent);
        }

        [Test]
        public void Pista_PorGrupo_UnaVez_20()
        {
            var g = Calcular(4, Pistas());
            Assert.AreEqual(2000, g.MinCent); Assert.AreEqual(2000, g.MaxCent);
            Assert.IsTrue(g.Paradas[0].PorGrupo); Assert.IsFalse(g.Paradas[0].PorPersona);
        }

        [Test]
        public void Mezcla_92a132()
        {
            var plan = new Plan(4, new[] { Parada.DeLugar("bar"), Parada.DeLugar("cueva", new[] { "cueva/entrada" }), Parada.DeLugar("pistas") });
            var lugares = new[] { Bar(), Cueva(), Pistas() };
            var g = CalculadoraPlan.Calcular(plan, id => lugares.First(l => l.Id == id), Ahora, Ahora);
            Assert.AreEqual(9200, g.MinCent); Assert.AreEqual(13200, g.MaxCent);
            Assert.AreEqual(0, g.SinPrecio); Assert.IsFalse(g.Desde);
        }

        [Test]
        public void SinPrecio_NoSumaYSeCuenta()
        {
            var vacio = Lugar("vacio", Plantilla.Hosteleria);
            var g = Calcular(4, Bar(), vacio);
            Assert.AreEqual(4000, g.MinCent); Assert.AreEqual(8000, g.MaxCent);
            Assert.AreEqual(1, g.SinPrecio);
            Assert.AreEqual(EstadoGasto.SinPrecio, g.Paradas[1].Estado);
        }

        [Test]
        public void Desde_SumaElMinimoYMarcaDesde()
        {
            var gim = Lugar("gim", Plantilla.ServicioLocal, Concepto(Plantilla.ServicioLocal, "gim/cuota", "persona", ValorPrecio.Desde(1500)));
            var g = Calcular(2, gim);
            Assert.AreEqual(3000, g.MinCent); Assert.AreEqual(3000, g.MaxCent);
            Assert.IsTrue(g.Desde); Assert.IsTrue(g.Paradas[0].Desde);
        }

        [Test]
        public void TramoAbierto_100OMas()
        {
            var marisqueria = Lugar("m", Plantilla.Hosteleria, Concepto(Plantilla.Hosteleria, "m/gasto-persona", "persona", ValorPrecio.Rango(5000, null)));
            var g = Calcular(2, marisqueria);
            Assert.AreEqual(10000, g.MinCent); Assert.IsNull(g.MaxCent);
            Assert.IsTrue(g.EsAbierto); Assert.IsTrue(g.Paradas[0].EsAbierto);
        }

        [Test]
        public void TramoAbierto_ConOtraParada_SigueAbierto()
        {
            var marisqueria = Lugar("m", Plantilla.Hosteleria, Concepto(Plantilla.Hosteleria, "m/gasto-persona", "persona", ValorPrecio.Rango(5000, null)));
            var g = Calcular(2, marisqueria, Pistas());
            Assert.AreEqual(12000, g.MinCent); Assert.IsNull(g.MaxCent);
        }

        [Test]
        public void Consultar_NoSumaYCuentaSinPrecio()
        {
            var l = Lugar("c", Plantilla.ServicioLocal, Concepto(Plantilla.ServicioLocal, "c/s", "sesión", null));
            var g = Calcular(3, l);
            Assert.AreEqual(0, g.MinCent); Assert.AreEqual(1, g.SinPrecio); Assert.IsFalse(g.HayPrecio);
        }

        [Test]
        public void Variante_Vigente_Usa24()
        {
            var luz = new Variante("pistas/pista@luz", CondicionVariante.Horario(new TimeSpan(18, 0, 0), new TimeSpan(23, 0, 0)),
                Web(Plantilla.Ocio, ValorPrecio.Fijo(2400)));
            var l = Lugar("pistas", Plantilla.Ocio, Concepto(Plantilla.Ocio, "pistas/pista", "hora de pista", ValorPrecio.Fijo(2000), new[] { luz }));
            var g = Calcular(4, l); // Ahora = 20:00
            Assert.AreEqual(2400, g.MinCent); Assert.AreEqual(2400, g.MaxCent);
            var manana = CalculadoraPlan.Calcular(new Plan(4, new[] { Parada.DeLugar("pistas") }), _ => l, Ahora, new DateTime(2026, 12, 3, 10, 0, 0));
            Assert.AreEqual(2000, manana.MinCent, "Fuera de la franja, el precio normal.");
        }

        // ── Reglas aclaradas ──

        [Test]
        public void ImporteCercanoAlMaximo_SeSaturaEnVezDeDesbordar()
        {
            var l = Lugar("g", Plantilla.ServicioLocal, Concepto(Plantilla.ServicioLocal, "g/c", "persona", ValorPrecio.Fijo(int.MaxValue - 5)));
            var g = Calcular(20, l, l); // dos paradas del mismo lugar: la suma también satura
            Assert.AreEqual(int.MaxValue, g.Paradas[0].MinCent);
            Assert.AreEqual(int.MaxValue, g.MinCent);
            Assert.AreEqual(int.MaxValue, g.MaxCent);
            Assert.Greater(g.MinCent, 0);
        }

        [Test]
        public void VarianteVigenteConsultar_UsaElPrecioBase()
        {
            var consultar = new Variante("p/c@luz", CondicionVariante.Horario(new TimeSpan(18, 0, 0), new TimeSpan(23, 0, 0)), Web(Plantilla.Ocio, null));
            var l = Lugar("p", Plantilla.Ocio, Concepto(Plantilla.Ocio, "p/c", "hora de pista", ValorPrecio.Fijo(2000), new[] { consultar }));
            var g = Calcular(4, l); // Ahora = 20:00: la variante está vigente pero no tiene importe
            Assert.AreEqual(2000, g.MinCent);
        }


        [Test]
        public void ParadaDePunto_SinPrecio_YHuerfana_NoCuenta()
        {
            var punto = Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador", Sitio);
            var g = Calcular(2, new[] { punto, Parada.DeLugar("no-existe"), Parada.DeLugar("bar") }, Bar());
            Assert.AreEqual(1, g.SinPrecio, "Solo el punto; la huérfana no cuenta.");
            Assert.AreEqual(EstadoGasto.Huerfana, g.Paradas[1].Estado);
            Assert.AreEqual(2000, g.MinCent); Assert.AreEqual(4000, g.MaxCent);
        }

        [Test]
        public void ConceptosMarcados_Suman_YSinMarcar_ElPrimeroConPrecio()
        {
            var plan = new Plan(2, new[] { Parada.DeLugar("cueva", new[] { "cueva/entrada", "cueva/guiada" }) });
            var g = CalculadoraPlan.Calcular(plan, _ => Cueva(), Ahora, Ahora);
            Assert.AreEqual(2 * 800 + 2 * 1200, g.MinCent);
            Assert.AreEqual(2, g.Paradas[0].Lineas.Count);
            var sin = Calcular(2, Cueva());
            Assert.AreEqual(1600, sin.MinCent);
        }

        [Test]
        public void Hosteleria_SinMarcar_PrefiereElRango()
        {
            var l = Lugar("h", Plantilla.Hosteleria,
                Concepto(Plantilla.Hosteleria, "h/menu", "menú", ValorPrecio.Fijo(1200)),
                Concepto(Plantilla.Hosteleria, "h/gasto-persona", "persona", ValorPrecio.Rango(1500, 2500)));
            var g = Calcular(2, l);
            Assert.AreEqual(3000, g.MinCent); Assert.AreEqual(5000, g.MaxCent);
        }

        [Test]
        public void ConceptoMarcadoQueYaNoExiste_VuelveAlPorDefecto()
        {
            var plan = new Plan(2, new[] { Parada.DeLugar("bar", new[] { "bar/borrado" }) });
            var g = CalculadoraPlan.Calcular(plan, _ => Bar(), Ahora, Ahora);
            Assert.AreEqual(2000, g.MinCent);
        }

        [Test]
        public void PrecioDeClientes_EsElDeLaFicha()
        {
            var aportes = Enumerable.Range(0, 3).Select(i => AportePrecio.Fijo("c/e", 900, Ahora.AddDays(-i - 1))).ToList();
            var fuentes = new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(ValorPrecio.Fijo(2000), "https://x.es", Consulta.AddDays(-40)), null, aportes);
            var l = Lugar("c", Plantilla.Ocio, new Concepto("c/e", "A", "Entrada", "persona", fuentes));
            var g = Calcular(2, l);
            Assert.AreEqual(1800, g.MinCent, "Con tres aportes recientes mandan los clientes (9 €), no la web.");
        }

        [Test]
        public void PorGrupo_SeDecidePorLaUnidad_SinMayusculasNiTildes()
        {
            Assert.IsTrue(CalculadoraPlan.EsPorGrupo("Pista"));
            Assert.IsTrue(CalculadoraPlan.EsPorGrupo("HORA DE PISTA"));
            Assert.IsTrue(CalculadoraPlan.EsPorGrupo("Aparcamiento"));
            Assert.IsTrue(CalculadoraPlan.EsPorGrupo("reserva"));
            Assert.IsFalse(CalculadoraPlan.EsPorGrupo("persona"));
            Assert.IsFalse(CalculadoraPlan.EsPorGrupo(""));
        }

        [Test]
        public void TotalPlan_SeGuardaYSeLeeSinPerder()
        {
            var t = new TotalPlan(9200, null, true, 2, 4);
            Assert.AreEqual(t, TotalPlan.DeCadena(t.ACadena()));
            var c = new TotalPlan(9200, 13200, false, 0, 4);
            Assert.AreEqual(c, TotalPlan.DeCadena(c.ACadena()));
            Assert.IsNull(TotalPlan.DeCadena("basura"));
            Assert.IsNull(TotalPlan.DeCadena(null));
        }

        // ── Formato (es-ES) ──

        // € va tras un espacio de no separación (FormatoPrecio)
        static string Eur(string s) => s.Replace(" €", " €");

        static string Es(string clave) => PrepararInterfaz.TextosEs[clave];

        [Test]
        public void Formato_Total()
        {
            Assert.AreEqual(Eur("Entre 92 y 132 €"), FormatoGasto.Total(new TotalPlan(9200, 13200, false, 0, 4), Es));
            Assert.AreEqual(Eur("45 €"), FormatoGasto.Total(new TotalPlan(4500, 4500, false, 0, 4), Es));
            Assert.AreEqual(Eur("120 € o más"), FormatoGasto.Total(new TotalPlan(12000, null, false, 0, 2), Es));
            Assert.AreEqual(Eur("desde 100 €"), FormatoGasto.Total(new TotalPlan(10000, 10000, true, 0, 2), Es));
            Assert.AreEqual(Eur("Entre 22,50 y 30 €"), FormatoGasto.Total(new TotalPlan(2250, 3000, false, 0, 1), Es));
        }

        [Test]
        public void Formato_Avisos()
        {
            CollectionAssert.IsEmpty(FormatoGasto.Avisos(new TotalPlan(100, 100, false, 0, 1), Es));
            CollectionAssert.AreEqual(new[] { "No incluye 1 parada sin precio" }, FormatoGasto.Avisos(new TotalPlan(100, 100, false, 1, 1), Es));
            CollectionAssert.AreEqual(new[] { "No incluye 2 paradas sin precio", "Algunos precios son «desde»: el gasto real puede ser mayor." },
                FormatoGasto.Avisos(new TotalPlan(100, 200, true, 2, 1), Es));
            CollectionAssert.AreEqual(new[] { "Un precio es «más de»: el gasto real puede ser mayor." }, FormatoGasto.Avisos(new TotalPlan(100, null, false, 0, 1), Es));
        }

        [Test]
        public void Formato_CosteDeParada_Y_Desglose()
        {
            var g = Calcular(4, Bar(), Cueva(), Pistas());
            Assert.AreEqual(Eur("40–80 €"), FormatoGasto.Coste(g.Paradas[0], Es).importe);
            Assert.AreEqual("×4", FormatoGasto.Coste(g.Paradas[0], Es).nota);
                        Assert.AreEqual(Eur("20 €"), FormatoGasto.Coste(g.Paradas[2], Es).importe);
            Assert.AreEqual("por grupo", FormatoGasto.Coste(g.Paradas[2], Es).nota);
            Assert.AreEqual(Eur("20 € · una vez para el grupo"), FormatoGasto.Desglose(g.Paradas[2].Lineas[0], Es));
            Assert.AreEqual(Eur("10–20 € × 4 personas · 40–80 €"), FormatoGasto.Desglose(g.Paradas[0].Lineas[0], Es));
            var plan = new Plan(4, new[] { Parada.DeLugar("cueva", new[] { "cueva/entrada" }) });
            var una = CalculadoraPlan.Calcular(plan, _ => Cueva(), Ahora, Ahora);
            Assert.AreEqual(Eur("8 € × 4 personas · 32 €"), FormatoGasto.Desglose(una.Paradas[0].Lineas[0], Es));
            Assert.AreEqual("Sin precio", FormatoGasto.Coste(GastoParada.SinPrecio, Es).importe);
        }

        [Test]
        public void Formato_Hablado()
        {
            Textos.Forzados = Es; // FormatoPrecio.Hablado lee los textos de Localization
            var g = Calcular(4, Bar(), Pistas());
            Assert.AreEqual("40 a 80 euros", FormatoGasto.Hablado(g.Paradas[0], Es));
            Assert.AreEqual("20 euros, por grupo", FormatoGasto.Hablado(g.Paradas[1], Es));
            Assert.AreEqual("sin precio", FormatoGasto.Hablado(GastoParada.SinPrecio, Es));
            Assert.AreEqual("Gasto estimado entre 60 y 100 euros, para 4 personas", FormatoGasto.TotalHablado(new TotalPlan(6000, 10000, false, 0, 4), Es));
        }
    }
}
