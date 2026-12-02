using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.11, parte 1: lo que gana cada envío, sumado en el mismo lote (filas de la matriz).</summary>
    public partial class PruebasAportes
    {
        IReadOnlyList<AportePrecio> publicosRecompensa = Array.Empty<AportePrecio>();
        Func<string, Lugar> conAportesRecompensa;

        ServicioAportes AbrirConRecompensa(Lugar lugar, Func<int, Task> esperar = null, ICatalogoConceptos catalogo = null)
        {
            aportes = new ServicioAportes(cuentas, servicio, new AportesFirestore(almacen), _ => lugar, () => ahora, esperar, catalogo,
                aportesPublicos: _ => publicosRecompensa, conAportes: id => conAportesRecompensa?.Invoke(id) ?? lugar);
            Poner(IdHoy, ahora.AddHours(-2), "pendiente");
            Assert.True(servicio.AbrirPregunta(IdHoy));
            return aportes;
        }

        // Precio de la web consultado hace esos días (servicio local: al día < 3 meses, antiguo > 6)
        Lugar ConFrescura(int dias, Plantilla plantilla = Plantilla.ServicioLocal) =>
            new Lugar("clinica-areas", "Clínica Areas", "Clínica", plantilla, default, conceptos: new[] {
                new Concepto("sesion", "", "Sesión", "sesión", new FuentesPrecio(Plantilla.ServicioLocal,
                    new PrecioWeb(ValorPrecio.Fijo(4000), "https://example.org", ahora.AddDays(-dias)))) });

        (long monedas, long xp) Saldo()
        {
            var c = almacen.Leer("usuarios/" + Uid).Result.Valor.Campos;
            return (c.TryGetValue("monedas", out var m) ? (long)m : 0, c.TryGetValue("xp", out var x) ? (long)x : 0);
        }

        static void Igual(int monedas, int xp, bool pionero, Recompensa r)
        {
            Assert.IsNotNull(r);
            Assert.AreEqual((monedas, xp, pionero), (r.Monedas, r.Xp, r.Pionero));
        }

        [TestCase(1, EstadoFrescura.AlDia, 10)]
        [TestCase(120, EstadoFrescura.PodriaHaberCambiado, 15)]
        [TestCase(240, EstadoFrescura.Antiguo, 20)]
        public async Task Recompensa_Confirmar_SegunFrescura_EnElMismoLote(int dias, EstadoFrescura estado, int monedas)
        {
            var s = AbrirConRecompensa(ConFrescura(dias)); s.HasIdo(true);
            Assert.AreEqual(estado, s.Flujo.Elegida.Precio.Frescura?.Estado);
            await s.Confirmar();
            Igual(monedas, 15, false, s.Recompensa);
            Assert.AreEqual(((long)monedas, 15L), Saldo());
            var lote = almacen.Escrituras.Where(e => e.ruta == "usuarios/" + Uid).ToList();
            Assert.AreEqual(1, lote.Count);
            Assert.AreEqual("aportes", lote[0].campos[AportesFirestore.CampoRecompensaColeccion]);
            var aporteId = almacen.Escrituras.First(e => e.ruta.Contains("/aportes/")).ruta.Split('/').Last();
            Assert.AreEqual(aporteId, lote[0].campos[AportesFirestore.CampoRecompensaId]);
            Assert.IsInstanceOf<Incremento>(lote[0].campos["monedas"]);
        }

        [Test] public async Task Recompensa_OtroPrecioIgualAlMostrado_Antiguo_ComoConfirmar()
        {
            var s = AbrirConRecompensa(ConFrescura(240)); s.HasIdo(true); s.OtroPrecio();
            await s.EnviarOtro(4000);
            Igual(20, 15, false, s.Recompensa); Assert.AreEqual((20L, 15L), Saldo());
        }

        [Test] public async Task Recompensa_Distinto()
        {
            var s = AbrirConRecompensa(ConFrescura(240)); s.HasIdo(true); s.OtroPrecio();
            await s.EnviarOtro(4500);
            Igual(15, 20, false, s.Recompensa); Assert.AreEqual((15L, 20L), Saldo());
        }

        static Lugar Barberia() => new Lugar("clinica-areas", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, default);

        [Test] public async Task Recompensa_Pionero_SinAportesDeEseId()
        {
            publicosRecompensa = new[] { AportePrecio.Fijo("corte-y-barba", 1500, ahora) };
            var s = AbrirConRecompensa(Barberia(), catalogo: new CatalogoConceptosJson());
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo"); await s.EnviarOtro(1400);
            Igual(25, 30, true, s.Recompensa); Assert.AreEqual((25L, 30L), Saldo());
        }

        [Test] public async Task Recompensa_PioneroTardio_UnAporteDeEseId_CuentaComoDistinto()
        {
            publicosRecompensa = new[] { AportePrecio.Fijo("corte-de-pelo", 1200, ahora.AddMinutes(-5)) };
            var s = AbrirConRecompensa(Barberia(), catalogo: new CatalogoConceptosJson());
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo"); await s.EnviarOtro(1400);
            Igual(15, 20, false, s.Recompensa); Assert.AreEqual((15L, 20L), Saldo());
        }

        [Test] public async Task Recompensa_ValorarTrasConfirmarAlDia_LoteDeLaValoracionYSuma()
        {
            var s = AbrirConRecompensa(ConFrescura(1, Plantilla.Ocio)); s.HasIdo(true);
            await s.Confirmar(); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
            Igual(10, 15, false, s.Recompensa);
            int desde = almacen.Escrituras.Count;
            await s.Valorar(new Dictionary<string, int> { ["instalaciones"] = 4 });
            var usuario = almacen.Escrituras.Skip(desde).Single(e => e.ruta == "usuarios/" + Uid);
            Assert.AreEqual("valoraciones", usuario.campos[AportesFirestore.CampoRecompensaColeccion]);
            Assert.AreEqual(5L, ((Incremento)usuario.campos["monedas"]).Cantidad);
            Assert.AreEqual(10L, ((Incremento)usuario.campos["xp"]).Cantidad);
            Igual(15, 25, false, s.Recompensa); Assert.AreEqual((15L, 25L), Saldo());
        }

        [Test] public async Task Recompensa_SaltarLaValoracion_SoloLaDelPrecio()
        {
            var s = AbrirConRecompensa(ConFrescura(1, Plantilla.Ocio)); s.HasIdo(true);
            await s.Confirmar(); s.Saltar();
            Igual(10, 15, false, s.Recompensa); Assert.AreEqual((10L, 15L), Saldo());
        }

        static Lugar BarDePepe() => new Lugar("clinica-areas", "Bar Pepe", "Bar", Plantilla.Hosteleria, default,
            conceptos: new[] { PruebasFlujoPregunta.Concepto() });

        // Tres tramos de 10–20 € de otros clientes: la fila «Gasto por persona» (4.10b) dice 10–20 €
        void ConFilaGasto()
        {
            var tramos = Enumerable.Range(0, 3).Select(i => AportePrecio.Tramo(TramoGasto.ConceptoGasto, 1000, 2000, ahora.AddDays(-i - 1))).ToArray();
            conAportesRecompensa = _ => ReglaAportesLugar.Mezclar(BarDePepe(), tramos, null, "Gasto por persona", "persona", ahora);
        }

        [Test] public async Task Recompensa_TramoSolapado_Confirmar()
        {
            ConFilaGasto();
            var s = AbrirConRecompensa(BarDePepe()); s.HasIdo(true); await s.ElegirTramo(1);
            Igual(10, 15, false, s.Recompensa); Assert.AreEqual((10L, 15L), Saldo());
        }

        [TestCase(true)] [TestCase(false)]
        public async Task Recompensa_TramoDistinto_OSinFila(bool conFila)
        {
            if (conFila) ConFilaGasto();
            var s = AbrirConRecompensa(BarDePepe()); s.HasIdo(true); await s.ElegirTramo(3);
            Igual(15, 20, false, s.Recompensa); Assert.AreEqual((15L, 20L), Saldo());
        }

        [Test] public async Task Recompensa_SinConexion_SeVeAlMomento_SaldoSinSumarHastaEnviarse()
        {
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = AbrirConRecompensa(ConFrescura(1), _ => plazo.Task);
            using var progreso = new ServicioProgreso(cuentas);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); var confirmar = s.Confirmar();
            plazo.SetResult(true); await confirmar;
            Igual(10, 15, false, s.Recompensa);
            Assert.AreEqual((0L, 0L), (progreso.Monedas, progreso.Xp));
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual((10L, 15L), (progreso.Monedas, progreso.Xp));
            Assert.AreEqual(1, progreso.Nivel.Numero);
        }

        [TestCase(ErroresServidor.SinPermiso)] [TestCase(ErroresServidor.CuotaAgotada)]
        public async Task Recompensa_Rechazo_NadaSumado(string error)
        {
            var s = AbrirConRecompensa(ConFrescura(1));
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(error));
            s.HasIdo(true); await s.Confirmar();
            Assert.IsNull(s.Recompensa); Assert.AreEqual((0L, 0L), Saldo());
        }

        [TestCase(ErroresServidor.SinPermiso)] [TestCase(ErroresServidor.CuotaAgotada)]
        public async Task Recompensa_RechazoTrasLaEspera_SeQuita(string error)
        {
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = AbrirConRecompensa(ConFrescura(1, Plantilla.Ocio), _ => plazo.Task);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); var confirmar = s.Confirmar();
            plazo.SetResult(true); await confirmar;
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); Igual(10, 15, false, s.Recompensa);
            respuesta.SetResult(Resultado<bool>.Fallo(error)); await Task.Yield();
            Assert.IsNull(s.Recompensa); Assert.AreEqual((0L, 0L), Saldo());
        }

        [Test] public async Task Recompensa_SeOlvidaAlCerrarLaPregunta()
        {
            var s = AbrirConRecompensa(ConFrescura(1)); s.HasIdo(true); await s.Confirmar();
            Assert.IsNotNull(s.Recompensa); s.MasTarde();
            Assert.IsNull(s.Recompensa);
        }

        [Test] public async Task Recompensa_Nivel_140Mas15_Nivel2Progreso5()
        {
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 0L, ["xp"] = 140L });
            var s = AbrirConRecompensa(ConFrescura(1));
            using var progreso = new ServicioProgreso(cuentas);
            s.HasIdo(true); await s.Confirmar();
            Assert.AreEqual(155, progreso.Xp); Assert.AreEqual(2, progreso.Nivel.Numero); Assert.AreEqual(5, progreso.Progreso);
        }
    }
}
