using System;
using NUnit.Framework;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Precio mostrado, origen, frescura y variantes (historia 1.3; AD-3, FR-8, FR-9, FR-33, FR-60).</summary>
    public class PruebasPrecio
    {
        const string UrlAreas = "https://clinicaareas.com/tarifas";
        static readonly DateTime Consulta = new DateTime(2026, 11, 13, 12, 0, 0);
        static readonly DateTime Ahora = new DateTime(2026, 11, 17, 12, 0, 0);

        // ── Precio y origen ──

        [Test]
        public void WebDesdeDaElPrecioConSuOrigenYAlDia()
        {
            var fisio = new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Desde(4000), UrlAreas, Consulta));
            var p = CalculadoraPrecio.Calcular(fisio, Ahora);

            Assert.AreEqual(ValorPrecio.Desde(4000), p.Valor);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
            Assert.AreEqual(UrlAreas, p.Origen.Url);
            Assert.AreEqual(Consulta, p.Origen.FechaWeb);
            Assert.AreEqual(EstadoFrescura.AlDia, p.Frescura.Value.Estado);
            Assert.AreEqual(Consulta, p.Frescura.Value.UltimaConfirmacion);
            Assert.IsFalse(p.EsConsultar);
        }

        [Test]
        public void WebSinImporteEsAConsultarSinFrescura()
        {
            var infiltraciones = new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(null, UrlAreas, Consulta));
            var p = CalculadoraPrecio.Calcular(infiltraciones, Ahora);

            Assert.IsTrue(p.EsConsultar);
            Assert.IsFalse(p.TienePrecio);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo, "Hasta 'A consultar' dice de dónde sale.");
            Assert.IsNull(p.Frescura);
        }

        [Test]
        public void WebConImporteImposibleSeTrataComoAConsultar()
        {
            var p = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(0), UrlAreas, Consulta)), Ahora);
            Assert.IsTrue(p.EsConsultar);
            Assert.IsFalse(p.TienePrecio, "Nunca se muestra un precio ≤ 0 (NFR-6).");
        }

        [Test]
        public void SinWebNiDeclaracionesNoHayPrecio()
        {
            var chemaBarber = new FuentesPrecio(Plantilla.ServicioLocal);
            var p = CalculadoraPrecio.Calcular(chemaBarber, Ahora);

            Assert.IsFalse(p.TienePrecio);
            Assert.IsFalse(p.EsConsultar);
            Assert.AreEqual(TipoOrigen.SinPrecio, p.Origen.Tipo);
            Assert.IsNull(p.Frescura);
        }

        [Test]
        public void MandaLaDeclaracionMasRecienteSobreLaWeb()
        {
            var mayo = new DateTime(2026, 5, 2);
            var septiembre = new DateTime(2026, 9, 1);
            var octubre = new DateTime(2026, 10, 20);
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal,
                new PrecioWeb(ValorPrecio.Fijo(3500), "https://ejemplo.es", mayo),
                new[] { new Declaracion(ValorPrecio.Fijo(3800), septiembre), new Declaracion(ValorPrecio.Fijo(4200), octubre) });

            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);

            Assert.AreEqual(ValorPrecio.Fijo(4200), p.Valor);
            Assert.AreEqual(TipoOrigen.Declarado, p.Origen.Tipo);
            Assert.AreEqual(octubre, p.Frescura.Value.UltimaConfirmacion);
        }

        [Test]
        public void LasDeclaracionesInvalidasSeIgnoran()
        {
            var web = new PrecioWeb(ValorPrecio.Fijo(3500), "https://ejemplo.es", Consulta);
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal, web, new[]
            {
                new Declaracion(ValorPrecio.Fijo(0), Ahora),
                new Declaracion(ValorPrecio.Fijo(-500), Ahora),
                new Declaracion(ValorPrecio.Rango(2000, 1000), Ahora),
            });
            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Fijo(3500), p.Valor);
        }

        [Test]
        public void RangoDeHosteleriaCerradoYAbierto()
        {
            var cerrado = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.Hosteleria, null,
                new[] { new Declaracion(ValorPrecio.Rango(1000, 2000), Ahora) }), Ahora);
            Assert.AreEqual(FormaPrecio.Rango, cerrado.Valor.Value.Forma);
            Assert.AreEqual(1000, cerrado.Valor.Value.MinCent);
            Assert.AreEqual(2000, cerrado.Valor.Value.MaxCent);

            var abierto = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.Hosteleria, null,
                new[] { new Declaracion(ValorPrecio.Rango(5000, null), Ahora) }), Ahora);
            Assert.IsNull(abierto.Valor.Value.MaxCent, "\"Más de 50 €\": rango abierto, sin inventar tope.");
        }

        [Test]
        public void SiempreHayOrigenYNuncaUnImporteNoPositivo()
        {
            var casos = new[]
            {
                new FuentesPrecio(Plantilla.Ocio),
                new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(null, "u", Consulta)),
                new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(ValorPrecio.Fijo(-1), "u", Consulta)),
                new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(ValorPrecio.Fijo(900), "u", Consulta)),
                new FuentesPrecio(Plantilla.Hosteleria, null, new[] { new Declaracion(ValorPrecio.Rango(0, 10), Ahora) }),
            };
            var esperados = new[] { TipoOrigen.SinPrecio, TipoOrigen.Web, TipoOrigen.Web, TipoOrigen.Web, TipoOrigen.SinPrecio };
            for (int i = 0; i < casos.Length; i++)
            {
                var p = CalculadoraPrecio.Calcular(casos[i], Ahora);
                Assert.AreEqual(esperados[i], p.Origen.Tipo, $"Caso {i}");
                if (p.TienePrecio) Assert.Greater(p.Valor.Value.ImporteCent, 0);
            }
            Assert.AreEqual(TipoOrigen.SinPrecio, default(Origen).Tipo, "Un origen sin rellenar nunca parece de la web.");
        }

        // ── Frescura (límites exactos) ──

        static readonly DateTime Base = new DateTime(2026, 1, 15, 10, 0, 0);

        [TestCase(29, EstadoFrescura.AlDia)]
        [TestCase(30, EstadoFrescura.PodriaHaberCambiado)]
        [TestCase(60, EstadoFrescura.PodriaHaberCambiado)]
        [TestCase(61, EstadoFrescura.Antiguo)]
        public void FrescuraDeHosteleriaEnDias(int dias, EstadoFrescura esperado)
        {
            Assert.AreEqual(esperado, CalculadoraPrecio.Estado(Plantilla.Hosteleria, Base, Base.AddDays(dias)));
        }

        [TestCase(Plantilla.ServicioLocal)]
        [TestCase(Plantilla.Ocio)]
        public void FrescuraDeServicioYOcioEnMeses(Plantilla plantilla)
        {
            Assert.AreEqual(EstadoFrescura.AlDia, CalculadoraPrecio.Estado(plantilla, Base, Base.AddMonths(3).AddDays(-1)));
            Assert.AreEqual(EstadoFrescura.PodriaHaberCambiado, CalculadoraPrecio.Estado(plantilla, Base, Base.AddMonths(3)));
            Assert.AreEqual(EstadoFrescura.PodriaHaberCambiado, CalculadoraPrecio.Estado(plantilla, Base, Base.AddMonths(6)));
            Assert.AreEqual(EstadoFrescura.Antiguo, CalculadoraPrecio.Estado(plantilla, Base, Base.AddMonths(6).AddDays(1)));
        }

        [Test]
        public void CalcularUsaLaFrescuraDeLaPlantillaYLaFechaDeLaDeclaracion()
        {
            // 45 días: en hostelería "podría haber cambiado"; con la regla de meses seguiría "al día"
            var hace45 = Ahora.AddDays(-45);
            var bar = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.Hosteleria, null,
                new[] { new Declaracion(ValorPrecio.Rango(1000, 2000), hace45) }), Ahora);
            Assert.AreEqual(EstadoFrescura.PodriaHaberCambiado, bar.Frescura.Value.Estado);

            var vieja = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.ServicioLocal, null,
                new[] { new Declaracion(ValorPrecio.Fijo(2000), Ahora.AddMonths(-7)) }), Ahora);
            Assert.AreEqual(EstadoFrescura.Antiguo, vieja.Frescura.Value.Estado);
        }

        [Test]
        public void UnaDeclaracionAntiguaMandaAunqueLaWebSeaMasReciente()
        {
            // Regla de la historia: lo que declara el negocio manda sobre su web (hasta que manden los clientes, 4.10)
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal,
                new PrecioWeb(ValorPrecio.Fijo(3500), "https://ejemplo.es", Ahora.AddDays(-1)),
                new[] { new Declaracion(ValorPrecio.Fijo(3000), Ahora.AddYears(-2)) });
            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Declarado, p.Origen.Tipo);
            Assert.AreEqual(EstadoFrescura.Antiguo, p.Frescura.Value.Estado);
        }

        [Test]
        public void ConLaMismaFechaGanaLaUltimaDeclaracion()
        {
            var p = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.ServicioLocal, null, new[]
            {
                new Declaracion(ValorPrecio.Fijo(1000), Consulta), new Declaracion(ValorPrecio.Fijo(1100), Consulta),
            }), Ahora);
            Assert.AreEqual(ValorPrecio.Fijo(1100), p.Valor);
        }

        [Test]
        public void UtcYHoraLocalSeComparanBien()
        {
            var confirmadoUtc = DateTime.SpecifyKind(new DateTime(2026, 10, 18, 10, 0, 0), DateTimeKind.Utc);
            var ahoraLocal = confirmadoUtc.AddDays(29).ToLocalTime();
            Assert.AreEqual(EstadoFrescura.AlDia, CalculadoraPrecio.Estado(Plantilla.Hosteleria, confirmadoUtc, ahoraLocal));
        }

        [Test]
        public void UnaFechaExtremaNoRompeElCalculo()
        {
            Assert.DoesNotThrow(() => CalculadoraPrecio.Estado(Plantilla.ServicioLocal, DateTime.MaxValue, Ahora));
        }

        [Test]
        public void UnaConfirmacionFuturaCuentaComoAlDia()
        {
            Assert.AreEqual(EstadoFrescura.AlDia, CalculadoraPrecio.Estado(Plantilla.Hosteleria, Ahora.AddDays(2), Ahora));
        }

        [Test]
        public void LosUmbralesVienenDeParametrosNegocio()
        {
            Assert.AreEqual(30, ParametrosNegocio.FrescuraHosteleriaDiasAlDia);
            Assert.AreEqual(60, ParametrosNegocio.FrescuraHosteleriaDiasAntiguo);
            Assert.AreEqual(3, ParametrosNegocio.FrescuraOtrosMesesAlDia);
            Assert.AreEqual(6, ParametrosNegocio.FrescuraOtrosMesesAntiguo);
        }

        // ── Variantes ──

        static readonly DateTime SabadoNoche = new DateTime(2026, 11, 21, 21, 0, 0); // sábado 21:00

        static Variante Var(string id, CondicionVariante c, int cent) =>
            new Variante(id, c, new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(ValorPrecio.Fijo(cent), "u", Consulta)));

        [Test]
        public void LaVarianteVigenteEsLaPrimeraQueCoincide()
        {
            var conLuz = Var("pista@con-luz", CondicionVariante.Horario(new TimeSpan(20, 0, 0), TimeSpan.Zero), 1600);
            var finde = Var("pista@fin-de-semana", CondicionVariante.EnDias(DayOfWeek.Saturday, DayOfWeek.Sunday), 1400);
            Assert.AreSame(conLuz, ReglaVariantes.Vigente(new[] { conLuz, finde }, SabadoNoche));
            Assert.AreSame(finde, ReglaVariantes.Vigente(new[] { conLuz, finde }, SabadoNoche.AddHours(-10)), "Sábado 11:00: sin luz, fin de semana.");
        }

        [Test]
        public void SinCoincidenciasNoHayVigente()
        {
            var finde = Var("pista@fin-de-semana", CondicionVariante.EnDias(DayOfWeek.Saturday, DayOfWeek.Sunday), 1400);
            Assert.IsNull(ReglaVariantes.Vigente(new[] { finde }, new DateTime(2026, 11, 18, 10, 0, 0))); // miércoles
            Assert.IsNull(ReglaVariantes.Vigente(null, SabadoNoche));
        }

        [TestCase(2, true)]
        [TestCase(23, true)]
        [TestCase(6, false, TestName = "La franja de noche termina a las 06:00 (sin incluir)")]
        [TestCase(12, false)]
        public void HorarioDeNocheCruzaLaMedianoche(int hora, bool vigente)
        {
            var noche = Var("parking@noche", CondicionVariante.Horario(new TimeSpan(22, 0, 0), new TimeSpan(6, 0, 0)), 300);
            var instante = new DateTime(2026, 11, 18, hora, 0, 0);
            Assert.AreEqual(vigente, ReglaVariantes.Vigente(new[] { noche }, instante) != null);
        }

        [TestCase(9, 0, true, TestName = "Franja de día: empieza a las 09:00 (incluida)")]
        [TestCase(13, 59, true)]
        [TestCase(14, 0, false, TestName = "Franja de día: termina a las 14:00 (sin incluir)")]
        [TestCase(20, 0, false)]
        public void HorarioDeDiaNoCruzaLaMedianoche(int hora, int minuto, bool vigente)
        {
            var manana = Var("pista@manana", CondicionVariante.Horario(new TimeSpan(9, 0, 0), new TimeSpan(14, 0, 0)), 1000);
            Assert.AreEqual(vigente, ReglaVariantes.Vigente(new[] { manana }, new DateTime(2026, 11, 18, hora, minuto, 0)) != null);
        }

        [Test]
        public void HastaMedianocheYTodoElDia()
        {
            var conLuz = Var("pista@con-luz", CondicionVariante.Horario(new TimeSpan(20, 0, 0), TimeSpan.Zero), 1600);
            Assert.IsNotNull(ReglaVariantes.Vigente(new[] { conLuz }, new DateTime(2026, 11, 18, 23, 59, 0)));
            Assert.IsNull(ReglaVariantes.Vigente(new[] { conLuz }, new DateTime(2026, 11, 18, 0, 0, 0)), "A las 00:00 ya no.");
            var siempre = Var("x@todo-el-dia", CondicionVariante.Horario(new TimeSpan(8, 0, 0), new TimeSpan(8, 0, 0)), 100);
            Assert.IsNotNull(ReglaVariantes.Vigente(new[] { siempre }, new DateTime(2026, 11, 18, 3, 0, 0)));
        }

        [Test]
        public void LasCondicionesInvalidasSeRechazan()
        {
            Assert.Throws<ArgumentException>(() => CondicionVariante.EnDias());
            Assert.Throws<ArgumentException>(() => CondicionVariante.EnDias(null));
            Assert.Throws<ArgumentException>(() => CondicionVariante.DeCliente(" "));
            Assert.Throws<ArgumentOutOfRangeException>(() => CondicionVariante.Horario(TimeSpan.FromHours(-1), TimeSpan.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => CondicionVariante.Horario(TimeSpan.Zero, TimeSpan.FromHours(25)));
            Assert.Throws<ArgumentException>(() => new PrecioWeb(ValorPrecio.Fijo(100), "", Consulta));
            Assert.Throws<ArgumentNullException>(() => CalculadoraPrecio.Calcular(null, Ahora));
        }

        [Test]
        public void LasVariantesDeTipoDeClienteNuncaEstanVigentes()
        {
            var bono = Var("superinductiva@con-bono", CondicionVariante.DeCliente("con-bono"), 1500);
            Assert.IsNull(ReglaVariantes.Vigente(new[] { bono }, SabadoNoche));
        }

        [Test]
        public void CadaVarianteTieneSuPrecioYSuFrescura()
        {
            var antigua = new DateTime(2026, 1, 1);
            var bono = new Variante("superinductiva@con-bono", CondicionVariante.DeCliente("con-bono"),
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Desde(1500), UrlAreas, Consulta)));
            var socios = new Variante("superinductiva@socios", CondicionVariante.DeCliente("socio"),
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(1200), UrlAreas, antigua)));

            var pBono = CalculadoraPrecio.Calcular(bono.Fuentes, Ahora);
            var pSocios = CalculadoraPrecio.Calcular(socios.Fuentes, Ahora);
            Assert.AreEqual(ValorPrecio.Desde(1500), pBono.Valor);
            Assert.AreEqual(EstadoFrescura.AlDia, pBono.Frescura.Value.Estado);
            Assert.AreEqual(ValorPrecio.Fijo(1200), pSocios.Valor);
            Assert.AreEqual(EstadoFrescura.Antiguo, pSocios.Frescura.Value.Estado, "Cada variante tiene su propia frescura.");
        }

        // ── Mandan los clientes (historia 4.10) ──

        static AportePrecio F(int cent, int diasAtras = 1, string id = "corte") => AportePrecio.Fijo(id, cent, Ahora.AddDays(-diasAtras));
        static AportePrecio T(int min, int? max, int diasAtras = 1) => AportePrecio.Tramo("gasto-persona", min, max, Ahora.AddDays(-diasAtras));
        static PrecioWeb Web(ValorPrecio v, DateTime? fecha = null) => new PrecioWeb(v, UrlAreas, fecha ?? Consulta);
        static PrecioMostrado Con(Plantilla plantilla, PrecioWeb web, params AportePrecio[] aportes) =>
            CalculadoraPrecio.Calcular(new FuentesPrecio(plantilla, web, null, aportes), Ahora);

        [Test]
        public void ConDosAportesMandaLaWeb()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500), F(5000));
            Assert.AreEqual(ValorPrecio.Fijo(4000), p.Valor);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
        }

        [Test]
        public void ConTresAportesFijosMandaLaMedianaDeLosClientes()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500, 20), F(5000, 3), F(6000, 9));
            Assert.AreEqual(ValorPrecio.Fijo(5000), p.Valor);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(3, p.Origen.NClientes);
            Assert.AreEqual(Ahora.AddDays(-3), p.Origen.FechaClientes, "Fecha del aporte más reciente.");
            Assert.IsFalse(p.EsConsultar);
        }

        [Test]
        public void ConCuatroAportesFijosLaMedianaEsLaMediaDeLosCentrales()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4000), F(4500), F(5000), F(6000));
            Assert.AreEqual(ValorPrecio.Fijo(4750), p.Valor);
            Assert.AreEqual(4, p.Origen.NClientes);
        }

        [Test]
        public void ElTramoMenosDeDiezEurosCuenta()
        {
            Assert.IsTrue(T(0, 1000).EsValido, "«Menos de 10 €» se guarda con mínimo 0.");
            Assert.IsFalse(T(-1, 1000).EsValido);
            Assert.IsFalse(F(0).EsValido, "Un fijo sigue exigiendo más de 0.");
            var p = Con(Plantilla.Hosteleria, null, T(0, 1000), T(1000, 2000), T(1000, 2000));
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(3, p.Origen.NClientes);
        }

        [Test]
        public void ConElMinimoEnCeroElRangoEmpiezaEnUnEuro()
        {
            var p = Con(Plantilla.Hosteleria, null, T(0, 1000), T(0, 1000), T(0, 1000), T(1000, 2000));
            Assert.AreEqual(ValorPrecio.Rango(100, 1250), p.Valor, "P25 de los mínimos = 0 → 1 €; P75 de los máximos = 12,50 €.");
            Assert.IsTrue(p.Valor.Value.EsValido);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
        }

        [Test]
        public void TramosDanElP25DeLosMinimosYElP75DeLosMaximos()
        {
            var p = Con(Plantilla.Hosteleria, null, T(1000, 2000), T(1000, 2000), T(1000, 2000), T(2000, 3000));
            Assert.AreEqual(ValorPrecio.Rango(1000, 2250), p.Valor);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
        }

        [Test]
        public void ConMasDeLaMitadDeTramosAbiertosElRangoQuedaAbierto()
        {
            var p = Con(Plantilla.Hosteleria, null, T(3000, 5000), T(5000, null), T(5000, null), T(5000, null));
            Assert.AreEqual(ValorPrecio.Rango(4500, null), p.Valor);
        }

        [Test]
        public void UnTramoAbiertoCuentaConSuMinimoParaElP75()
        {
            var p = Con(Plantilla.Hosteleria, null, T(2000, 3000), T(2000, 3000), T(2000, 3000), T(5000, null));
            Assert.AreEqual(ValorPrecio.Rango(2000, 3500), p.Valor);
        }

        [Test]
        public void ConWebDesdeLosClientesDanElP15()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Desde(1800)), F(2000), F(2500), F(3000), F(4000));
            Assert.AreEqual(ValorPrecio.Desde(2225), p.Valor);
        }

        [Test]
        public void ConRangoDeclaradoLosClientesDanElP25YElP75()
        {
            var fuentes = new FuentesPrecio(Plantilla.Ocio, null,
                new[] { new Declaracion(ValorPrecio.Rango(1000, 3000), Consulta) },
                new[] { F(1200), F(1500), F(2000), F(2500) });
            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);
            Assert.AreEqual(ValorPrecio.Rango(1425, 2125), p.Valor);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo, "Los clientes también sustituyen al declarado.");
        }

        [Test]
        public void SinFuenteOficialElPrecioDeLosClientesEsFijo()
        {
            var p = Con(Plantilla.ServicioLocal, null, F(1000), F(1200), F(1400));
            Assert.AreEqual(ValorPrecio.Fijo(1200), p.Valor);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(3, p.Origen.NClientes);
        }

        [Test]
        public void ConLaWebAConsultarElPrecioDeLosClientesEsFijo()
        {
            var p = Con(Plantilla.ServicioLocal, new PrecioWeb(null, UrlAreas, Consulta), F(1000), F(1200), F(1400));
            Assert.AreEqual(ValorPrecio.Fijo(1200), p.Valor);
            Assert.IsFalse(p.EsConsultar);
        }

        [Test]
        public void LosAportesAntiguosNoCuentan()
        {
            var hace7Meses = (int)(Ahora - Ahora.AddMonths(-7)).TotalDays;
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500, hace7Meses), F(5000, hace7Meses), F(6000, hace7Meses));
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Fijo(4000), p.Valor);
        }

        [Test]
        public void LaVentanaIncluyeElDia183YNoEl184()
        {
            int dias = ParametrosNegocio.VentanaAportesDias;
            var dentro = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500, dias), F(5000, 1), F(6000, 1));
            Assert.AreEqual(TipoOrigen.Clientes, dentro.Origen.Tipo);
            var fuera = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500, dias + 1), F(5000, 1), F(6000, 1));
            Assert.AreEqual(TipoOrigen.Web, fuera.Origen.Tipo);
        }

        [Test]
        public void SoloCuentanLosDeLaVentana()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(9000, 400), F(4500), F(5000), F(6000));
            Assert.AreEqual(3, p.Origen.NClientes);
            Assert.AreEqual(ValorPrecio.Fijo(5000), p.Valor, "El antiguo no entra en la mediana.");
        }

        [Test]
        public void LosAportesInvalidosNoCuentan()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(0), F(-100), F(5000), F(6000), null);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
            var t = Con(Plantilla.Hosteleria, null, T(3000, 2000), T(1000, 2000), T(1000, 2000));
            Assert.AreEqual(TipoOrigen.SinPrecio, t.Origen.Tipo, "Un tramo con mínimo > máximo no cuenta.");
        }

        [Test]
        public void CadaVarianteConSusPropiosAportes()
        {
            var todos = new[]
            {
                F(1200, 1, "superinductiva@con-bono"), F(1300, 2, "superinductiva@con-bono"), F(1400, 3, "superinductiva@con-bono"),
                F(9000, 1, "superinductiva"), F(9100, 2, "superinductiva"),
            };
            var concepto = new FuentesPrecio(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(2000)), null,
                AportePrecio.De(todos, "superinductiva"));
            var bono = new FuentesPrecio(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(1500)), null,
                AportePrecio.De(todos, "superinductiva@con-bono"));

            var pConcepto = CalculadoraPrecio.Calcular(concepto, Ahora);
            var pBono = CalculadoraPrecio.Calcular(bono, Ahora);
            Assert.AreEqual(TipoOrigen.Web, pConcepto.Origen.Tipo, "Los de la variante no cuentan para el concepto.");
            Assert.AreEqual(ValorPrecio.Fijo(2000), pConcepto.Valor);
            Assert.AreEqual(TipoOrigen.Clientes, pBono.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Fijo(1300), pBono.Valor);
        }

        [Test]
        public void ElAporteMasRecienteEsLaUltimaConfirmacion()
        {
            var p = Con(Plantilla.Hosteleria, Web(ValorPrecio.Rango(1000, 2000), Ahora.AddYears(-1)),
                T(1000, 2000, 40), T(1000, 2000, 10), T(1000, 2000, 25));
            Assert.AreEqual(EstadoFrescura.AlDia, p.Frescura.Value.Estado);
            Assert.AreEqual(Ahora.AddDays(-10), p.Frescura.Value.UltimaConfirmacion);
        }

        [Test]
        public void ConUnoODosAportesRecientesQuedaLaFrescuraDeLaWeb()
        {
            var webAntigua = Web(ValorPrecio.Fijo(4000), Ahora.AddYears(-1));
            var p = Con(Plantilla.ServicioLocal, webAntigua, F(4500), F(5000));
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
            Assert.AreEqual(EstadoFrescura.Antiguo, p.Frescura.Value.Estado);
            Assert.AreEqual(Ahora.AddYears(-1), p.Frescura.Value.UltimaConfirmacion);
        }

        [Test]
        public void SinAportesNadaCambia()
        {
            var sinLista = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000))), Ahora);
            Assert.AreEqual(0, new FuentesPrecio(Plantilla.Ocio).Aportes.Count);
            Assert.AreEqual(TipoOrigen.Web, sinLista.Origen.Tipo);
        }

        [Test]
        public void UnRangoConLosExtremosIgualesEsFijo()
        {
            var fuentes = new FuentesPrecio(Plantilla.Ocio, null,
                new[] { new Declaracion(ValorPrecio.Rango(1000, 3000), Consulta) }, new[] { F(2000), F(2000), F(2000) });
            Assert.AreEqual(ValorPrecio.Fijo(2000), CalculadoraPrecio.Calcular(fuentes, Ahora).Valor, "Nunca «20–20 €».");
            var tramos = Con(Plantilla.Hosteleria, null, T(2000, 2000), T(2000, 2000), T(2000, 2000));
            Assert.AreEqual(ValorPrecio.Fijo(2000), tramos.Valor);
        }

        [Test]
        public void UnAporteFuturoNoDejaLaConfirmacionEnElFuturo()
        {
            var p = Con(Plantilla.ServicioLocal, null, F(1000, 5), F(1200, -2), F(1400, 3));
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(Ahora, p.Origen.FechaClientes);
            Assert.AreEqual(Ahora, p.Frescura.Value.UltimaConfirmacion);
            Assert.AreEqual(EstadoFrescura.AlDia, p.Frescura.Value.Estado);

            var utc = DateTime.SpecifyKind(Ahora, DateTimeKind.Utc);
            var local = utc.ToLocalTime();
            var q = CalculadoraPrecio.Calcular(new FuentesPrecio(Plantilla.ServicioLocal, null, null, new[]
            {
                AportePrecio.Fijo("corte", 1000, utc.AddDays(-1)), AportePrecio.Fijo("corte", 1200, utc.AddDays(3)),
                AportePrecio.Fijo("corte", 1400, utc.AddDays(-2)),
            }), local);
            Assert.AreEqual(utc, q.Frescura.Value.UltimaConfirmacion, "En UTC y limitada a «ahora».");
            Assert.AreEqual(DateTimeKind.Utc, q.Frescura.Value.UltimaConfirmacion.Kind);
        }

        [Test]
        public void SinConceptoOPorEncimaDelTopeNoCuentan()
        {
            int tope = ParametrosNegocio.AporteMaximoCent;
            Assert.IsFalse(AportePrecio.Fijo("", 1000, Ahora).EsValido);
            Assert.IsFalse(AportePrecio.Fijo(null, 1000, Ahora).EsValido);
            Assert.IsFalse(AportePrecio.Fijo("corte", tope + 1, Ahora).EsValido);
            Assert.IsTrue(AportePrecio.Fijo("corte", tope, Ahora).EsValido);
            Assert.IsFalse(AportePrecio.Tramo("gasto-persona", 1000, tope + 1, Ahora).EsValido);
            Assert.IsFalse(AportePrecio.Tramo(" ", 1000, 2000, Ahora).EsValido);

            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)), F(4500), F(5000), F(tope + 1), F(6000, 1, ""));
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
        }

        [Test]
        public void FijosYTramosMandaElGrupoMayor()
        {
            var web = Web(ValorPrecio.Fijo(4000));
            var tresFijos = Con(Plantilla.ServicioLocal, web, F(4500), F(5000), F(6000), T(1000, 2000));
            Assert.AreEqual(ValorPrecio.Fijo(5000), tresFijos.Valor);
            Assert.AreEqual(3, tresFijos.Origen.NClientes, "El tramo suelto no cuenta.");

            // El umbral se cuenta en el grupo elegido: ninguno llega a 3
            var dosYDos = Con(Plantilla.ServicioLocal, web, F(4500), F(5000), T(1000, 2000), T(2000, 3000));
            Assert.AreEqual(TipoOrigen.Web, dosYDos.Origen.Tipo);

            var empate = Con(Plantilla.ServicioLocal, web, F(4500), F(5000), F(6000), T(1000, 2000), T(1000, 2000), T(2000, 3000));
            Assert.AreEqual(ValorPrecio.Rango(1000, 2500), empate.Valor, "Con empate, los tramos.");
            Assert.AreEqual(3, empate.Origen.NClientes);

            var dosYUno = Con(Plantilla.ServicioLocal, web, F(4500), F(5000), T(1000, 2000));
            Assert.AreEqual(TipoOrigen.Web, dosYUno.Origen.Tipo);
        }

        [Test]
        public void LaMitadDeTramosAbiertosAunDaRangoCerrado()
        {
            var p = Con(Plantilla.Hosteleria, null, T(2000, 3000), T(2000, 3000), T(5000, null), T(5000, null));
            Assert.AreEqual(ValorPrecio.Rango(2000, 5000), p.Valor, "Dos de cuatro no es más de la mitad.");
        }

        [Test]
        public void TramosConWebFijaDanRango()
        {
            var p = Con(Plantilla.Hosteleria, Web(ValorPrecio.Fijo(1500)), T(1000, 2000), T(2000, 3000), T(3000, 5000));
            Assert.AreEqual(ValorPrecio.Rango(1500, 4000), p.Valor);
            var desde = Con(Plantilla.Hosteleria, Web(ValorPrecio.Desde(1500)), T(1000, 2000), T(2000, 3000), T(3000, 5000));
            Assert.AreEqual(ValorPrecio.Rango(1500, 4000), desde.Valor);
        }

        // Decisión del usuario (01/12): un precio oficial posterior al último aporte gana
        [Test]
        public void UnaDeclaracionPosteriorAlUltimoAporteGana()
        {
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000)),
                new[] { new Declaracion(ValorPrecio.Fijo(5500), Ahora.AddDays(-1)) }, new[] { F(4500, 10), F(5000, 12), F(6000, 15) });
            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);
            Assert.AreEqual(ValorPrecio.Fijo(5500), p.Valor);
            Assert.AreEqual(TipoOrigen.Declarado, p.Origen.Tipo);
            Assert.AreEqual(Ahora.AddDays(-1), p.Frescura.Value.UltimaConfirmacion);
        }

        [Test]
        public void UnaDeclaracionFuturaNoGanaAUnAporteDeAhora()
        {
            // Reloj del servidor adelantado: las dos fechas se limitan a "ahora" y con la misma fecha mandan los clientes
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal, null,
                new[] { new Declaracion(ValorPrecio.Fijo(5500), Ahora.AddMinutes(2)) }, new[] { F(4500, 10), F(5000, 12), F(6000, 0) });
            Assert.AreEqual(TipoOrigen.Clientes, CalculadoraPrecio.Calcular(fuentes, Ahora).Origen.Tipo);
        }

        [Test]
        public void UnaWebConsultadaDespuesDelUltimoAporteGana()
        {
            var p = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000), Ahora.AddDays(-1)), F(4500, 10), F(5000, 12), F(6000, 15));
            Assert.AreEqual(ValorPrecio.Fijo(4000), p.Valor);
            Assert.AreEqual(TipoOrigen.Web, p.Origen.Tipo);
        }

        [Test]
        public void ConLaMismaFechaOUnAportePosteriorMandanLosClientes()
        {
            var mismaFecha = Con(Plantilla.ServicioLocal, Web(ValorPrecio.Fijo(4000), Ahora.AddDays(-10)), F(4500, 10), F(5000, 12), F(6000, 15));
            Assert.AreEqual(TipoOrigen.Clientes, mismaFecha.Origen.Tipo);
            var posterior = new FuentesPrecio(Plantilla.ServicioLocal, null,
                new[] { new Declaracion(ValorPrecio.Fijo(5500), Ahora.AddDays(-5)) }, new[] { F(4500, 10), F(5000, 12), F(6000, 2) });
            var p = CalculadoraPrecio.Calcular(posterior, Ahora);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Fijo(5000), p.Valor);
        }

        [Test]
        public void UnaWebAConsultarNoTieneFechaYMandanLosClientes()
        {
            var p = Con(Plantilla.ServicioLocal, new PrecioWeb(null, UrlAreas, Ahora.AddDays(-1)), F(1000, 10), F(1200, 12), F(1400, 15));
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Fijo(1200), p.Valor);
        }

        [Test]
        public void LosUmbralesDeLosClientesVienenDeParametrosNegocio()
        {
            Assert.AreEqual(183, ParametrosNegocio.VentanaAportesDias);
            Assert.AreEqual(3, ParametrosNegocio.MinAportesClientes);
        }
    }
}
