using System;
using System.Collections.Generic;
using System.Linq;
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
        [TestCase(0, 4000)] [TestCase(1, 4000)] [TestCase(2, 1500)] [TestCase(3, 1000)] [TestCase(4, 1000)]
        [TestCase(5, 1000)]
        public void Otro_ImporteInicialYSalida(int tipo, int esperado)
        {
            var fuente = tipo == 4 ? new FuentesPrecio(default) : Fuente(tipo == 0 ? ValorPrecio.Fijo(4000) :
                tipo == 1 ? ValorPrecio.Desde(4000) : tipo == 2 ? ValorPrecio.Rango(1500, 2500) : (ValorPrecio?)null);
            if (tipo == 5)
            {
                fuente = new FuentesPrecio(default, new PrecioWeb(null, "https://example.org/consultar", Ahora));
                Assert.True(CalculadoraPrecio.Calcular(fuente, Ahora).EsConsultar);
            }
            var f = new FlujoPregunta(Lugar(new Concepto("consulta", "", "Consulta", "", fuente), Concepto()), Ahora);
            Assert.Throws<InvalidOperationException>(() => f.Enviado());
            f.HasIdo(true); f.Elegir("consulta");
            if (tipo < 2) f.OtroPrecio();
            Assert.AreEqual(esperado, f.ImporteInicial);
            f.Atras(); Assert.AreEqual(tipo < 2 ? PasoPregunta.TeCosto : PasoPregunta.QueUsaste, f.Paso);
            if (tipo < 2) f.OtroPrecio(); else f.Elegir("consulta");
            f.Enviado(); Assert.AreEqual(PasoPregunta.Gracias, f.Paso); Assert.False(f.Atras());
            Assert.Throws<InvalidOperationException>(() => f.Enviado());
        }
        [TestCase("confirmacion")] [TestCase("distinto")]
        public void Aporte_TiposPermitidos(string tipo)
        { Assert.AreEqual(tipo, new Aporte("clinica", "sesion", 100, tipo: tipo).Tipo); }
        [TestCase(null)] [TestCase("")] [TestCase("otro")]
        public void Aporte_TipoInvalido(string tipo)
        { Assert.Throws<ArgumentException>(() => new Aporte("clinica", "sesion", 100, tipo: tipo)); }

        // Historia 4.6: tramos de gasto en hostelería.
        static Lugar Bar(params Concepto[] conceptos) => new Lugar("bar-cachon", "Bar Cachón", "Bar", Plantilla.Hosteleria, default, conceptos: conceptos);
        [Test] public void Tramos_CincoParesEnCentimos()
        {
            var pares = TramoGasto.Todos.Select(t => (t.MinCent, t.MaxCent)).ToArray();
            CollectionAssert.AreEqual(new (int, int?)[] { (0, 1000), (1000, 2000), (2000, 3000), (3000, 5000), (5000, null) }, pares);
            Assert.True(TramoGasto.Existe(0, 1000)); Assert.False(TramoGasto.Existe(1500, 2500)); Assert.False(TramoGasto.Existe(5000, 6000));
        }
        [Test] public void Hosteleria_SiVaATramo_AunqueTengaConceptos_YAtrasVuelve()
        {
            foreach (var f in new[] { new FlujoPregunta(Bar(), Ahora), new FlujoPregunta(Bar(Concepto(), Concepto("menu")), Ahora) })
            {
                Assert.True(f.EsHosteleria); f.HasIdo(true); Assert.AreEqual(PasoPregunta.Tramo, f.Paso);
                Assert.True(f.Atras()); Assert.AreEqual(PasoPregunta.HasIdo, f.Paso); Assert.False(f.Atras());
            }
        }
        [Test] public void Hosteleria_NoHeIdo_DaLasGracias()
        { var f = new FlujoPregunta(Bar(), Ahora); f.HasIdo(false); Assert.AreEqual(PasoPregunta.GraciasNoFui, f.Paso); }
        [Test] public void OtraPlantilla_NoPasaPorTramo()
        {
            var f = new FlujoPregunta(Lugar(Concepto(), Concepto("consulta")), Ahora); Assert.False(f.EsHosteleria);
            f.HasIdo(true); Assert.AreEqual(PasoPregunta.QueUsaste, f.Paso);
            Assert.Throws<InvalidOperationException>(() => f.ElegirTramo(0));
        }
        [Test] public void Tramo_ElegirYEnviadoVaAValorar()
        {
            var f = new FlujoPregunta(Bar(), Ahora);
            Assert.Throws<InvalidOperationException>(() => f.ElegirTramo(0));
            f.HasIdo(true);
            Assert.Throws<ArgumentException>(() => f.ElegirTramo(5)); Assert.Throws<ArgumentException>(() => f.ElegirTramo(-1));
            Assert.AreSame(TramoGasto.Todos[4], f.ElegirTramo(4)); Assert.AreEqual(PasoPregunta.Tramo, f.Paso);
            f.Enviado(); Assert.AreEqual(PasoPregunta.Valorar, f.Paso); f.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, f.Paso); Assert.False(f.Atras());
        }
        [Test] public void Aporte_DeTramo()
        {
            var a = Aporte.DeTramo("bar-cachon", TramoGasto.Todos[2]);
            Assert.AreEqual("tramo", a.Tipo); Assert.True(a.EsTramo); Assert.AreEqual("gasto-persona", a.ConceptoId);
            Assert.AreEqual(2000, a.MinCent); Assert.AreEqual(3000, a.MaxCent); Assert.AreEqual(0, a.ImporteCent);
            StringAssert.IsMatch("^[A-Za-z0-9]{20}$", a.Id);
            var abierto = Aporte.DeTramo("bar-cachon", TramoGasto.Todos[4]); Assert.AreEqual(5000, abierto.MinCent); Assert.IsNull(abierto.MaxCent);
            Assert.Throws<ArgumentException>(() => Aporte.DeTramo("bar-cachon", null));
            Assert.Throws<ArgumentException>(() => Aporte.DeTramo("Bar Malo", TramoGasto.Todos[0]));
            Assert.Throws<ArgumentException>(() => new Aporte("bar", "gasto-persona", 100, tipo: "tramo"));
            Assert.False(new Aporte("clinica", "sesion", 100).EsTramo);
        }
        // ── Historia 4.7, parte 1: ser el primero en dar un precio ──
        public static readonly ConceptoSugerido[] Barberia = {
            new ConceptoSugerido("corte-de-pelo", "Corte de pelo", "servicio"),
            new ConceptoSugerido("arreglo-de-barba", "Arreglo de barba", "servicio"),
            new ConceptoSugerido("corte-y-barba", "Corte y barba", "servicio") };
        static Lugar ChemaBarber(params Concepto[] conceptos) =>
            new Lugar("chemabarber", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default, conceptos: conceptos);
        [Test] public void Pionero_SinConceptos_VaAPionero_ElegirYAtras()
        {
            var f = new FlujoPregunta(ChemaBarber(), Ahora, Barberia);
            Assert.True(f.EsPionero); CollectionAssert.AreEqual(new[] { "corte-de-pelo", "arreglo-de-barba", "corte-y-barba" }, f.Sugeridos.Select(s => s.Id));
            Assert.Throws<InvalidOperationException>(() => f.ElegirSugerido("corte-de-pelo"));
            f.HasIdo(true); Assert.AreEqual(PasoPregunta.Pionero, f.Paso);
            Assert.Throws<ArgumentException>(() => f.ElegirSugerido("otro")); Assert.AreEqual(PasoPregunta.Pionero, f.Paso);
            f.ElegirSugerido("corte-de-pelo");
            Assert.AreEqual(PasoPregunta.OtroPrecio, f.Paso); Assert.AreEqual(1000, f.ImporteInicial); Assert.IsNull(f.ImporteCent);
            Assert.AreEqual("Corte de pelo", f.SugeridoElegido.Nombre); Assert.AreEqual("servicio", f.SugeridoElegido.Unidad);
            Assert.True(f.Atras()); Assert.AreEqual(PasoPregunta.Pionero, f.Paso);
            Assert.True(f.Atras()); Assert.AreEqual(PasoPregunta.HasIdo, f.Paso); Assert.False(f.Atras());
            f.HasIdo(true); f.ElegirSugerido("corte-y-barba"); f.Enviado();
            Assert.AreEqual(PasoPregunta.Gracias, f.Paso); Assert.AreEqual("corte-y-barba", f.SugeridoElegido.Id);
        }
        [Test] public void Pionero_UnoSolo_TambienPasaPorLaLista()
        {
            var f = new FlujoPregunta(ChemaBarber(), Ahora, new[] { new ConceptoSugerido("servicio", "Servicio", "servicio") });
            f.HasIdo(true); Assert.AreEqual(PasoPregunta.Pionero, f.Paso); Assert.AreEqual(1, f.Sugeridos.Count);
        }
        [Test] public void Pionero_NoFui_DaLasGraciasNoFui()
        { var f = new FlujoPregunta(ChemaBarber(), Ahora, Barberia); f.HasIdo(false); Assert.AreEqual(PasoPregunta.GraciasNoFui, f.Paso); }
        [Test] public void Pionero_HosteleriaYConConceptos_SinCambios()
        {
            var bar = new FlujoPregunta(Bar(), Ahora, Barberia); Assert.False(bar.EsPionero); Assert.IsEmpty(bar.Sugeridos);
            bar.HasIdo(true); Assert.AreEqual(PasoPregunta.Tramo, bar.Paso);
            var clinica = new FlujoPregunta(Lugar(Concepto(), Concepto("consulta")), Ahora, Barberia); Assert.False(clinica.EsPionero);
            clinica.HasIdo(true); Assert.AreEqual(PasoPregunta.QueUsaste, clinica.Paso);
            Assert.Throws<InvalidOperationException>(() => clinica.ElegirSugerido("corte-de-pelo"));
        }
        [Test] public void ConceptoSugerido_YAportePionero_Validan()
        {
            Assert.Throws<ArgumentException>(() => new ConceptoSugerido("Corte de pelo", "Corte", "servicio"));
            Assert.Throws<ArgumentException>(() => new ConceptoSugerido("corte", "", "servicio"));
            Assert.Throws<ArgumentException>(() => new ConceptoSugerido("corte", "Corte", null));
            var a = new Aporte("chemabarber", "corte-de-pelo", 1400, tipo: "pionero");
            Assert.AreEqual("pionero", a.Tipo); Assert.AreEqual(FormaPrecio.Fijo, a.Forma); Assert.False(a.EsTramo);
            Assert.Throws<ArgumentException>(() => new Aporte("chemabarber", "corte-de-pelo", 0, tipo: "pionero"));
        }
        [Test] public void Valoracion_CriteriosPorPlantilla_YOpcional()
        {
            var bar = new FlujoPregunta(Bar(), Ahora); CollectionAssert.AreEquivalent(new[] { "calidad", "servicio", "ambiente" }, bar.Criterios);
            bar.HasIdo(true); bar.ElegirTramo(0); bar.Enviado(); Assert.AreEqual(PasoPregunta.Valorar, bar.Paso); bar.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, bar.Paso);
            var ocio = new FlujoPregunta(new Lugar("ocio", "Ocio", "Ocio", Plantilla.Ocio, default, conceptos: Array.Empty<Concepto>()), Ahora, new[] { new ConceptoSugerido("pionero", "Pionero", "unidad") });
            CollectionAssert.AreEquivalent(new[] { "instalaciones", "atencion", "calidad-precio" }, ocio.Criterios);
            var local = new FlujoPregunta(new Lugar("local", "Local", "Local", Plantilla.ServicioLocal, default, conceptos: new[] { Concepto() }), Ahora);
            local.HasIdo(true); Assert.AreEqual(PasoPregunta.TeCosto, local.Paso); local.Confirmar(); Assert.AreEqual(PasoPregunta.Gracias, local.Paso);
        }
        [Test] public void Valoracion_ParcialYValoresInvalidos()
        {
            var v = new Valoracion("bar-cachon", new Dictionary<string, int> { ["calidad"] = 4 }); Assert.AreEqual(4, v.Criterios["calidad"]);
            Assert.Throws<ArgumentException>(() => new Valoracion("bar-cachon", new Dictionary<string, int>()));
            Assert.Throws<ArgumentException>(() => new Valoracion("bar-cachon", new Dictionary<string, int> { ["calidad"] = 0 }));
            Assert.Throws<ArgumentException>(() => new Valoracion("bar-cachon", new Dictionary<string, int> { ["calidad"] = 6 }));
        }
    }
}
