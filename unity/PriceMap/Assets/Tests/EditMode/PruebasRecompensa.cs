using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 4.11, parte 1: regla de la recompensa, nivel, incremento del almacén y servicio de progreso. Las filas de
    /// la matriz que pasan por ServicioAportes están en PruebasAportesRecompensa.cs (parcial de PruebasAportes).
    /// </summary>
    public class PruebasRecompensa
    {
        // ── Regla ──

        [TestCase(EstadoFrescura.AlDia, 10)]
        [TestCase(EstadoFrescura.PodriaHaberCambiado, 15)]
        [TestCase(EstadoFrescura.Antiguo, 20)]
        public void Confirmar_ExtraPorFrescura(EstadoFrescura frescura, int monedas)
        {
            var r = ReglaRecompensa.Confirmar(frescura);
            Assert.AreEqual(monedas, r.Monedas); Assert.AreEqual(15, r.Xp); Assert.False(r.Pionero);
        }

        [Test] public void Confirmar_SinFrescura_SinExtra()
        {
            var r = ReglaRecompensa.Confirmar(null);
            Assert.AreEqual(10, r.Monedas); Assert.AreEqual(15, r.Xp);
        }

        [Test] public void Distinto_Pionero_Valorar()
        {
            var d = ReglaRecompensa.Distinto(); Assert.AreEqual((15, 20, false), (d.Monedas, d.Xp, d.Pionero));
            var p = ReglaRecompensa.Pionero(); Assert.AreEqual((25, 30, true), (p.Monedas, p.Xp, p.Pionero));
            var v = ReglaRecompensa.Valorar(); Assert.AreEqual((5, 10, false), (v.Monedas, v.Xp, v.Pionero));
        }

        [Test] public void Pionero_SoloSinAportesPublicosDeEseId()
        {
            var ahora = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            var otros = new[] { AportePrecio.Fijo("corte-y-barba", 1500, ahora), AportePrecio.Fijo("corte-de-pelo@nino", 900, ahora) };
            Assert.True(ReglaRecompensa.DePionero(otros, "corte-de-pelo").Pionero);
            Assert.True(ReglaRecompensa.DePionero(null, "corte-de-pelo").Pionero);
            var tardio = ReglaRecompensa.DePionero(new[] { AportePrecio.Fijo("corte-de-pelo", 1200, ahora) }, "corte-de-pelo");
            Assert.AreEqual((15, 20, false), (tardio.Monedas, tardio.Xp, tardio.Pionero));
        }

        [TestCase(1, 1000, 2000, true)]   // fila 10–20, elige 10–20
        [TestCase(3, 1000, 2000, false)]  // fila 10–20, elige 30–50
        [TestCase(2, 1000, 2000, false)]  // solo el borde (20 €) no es solaparse
        [TestCase(0, 100, 1000, true)]    // «Menos de 10 €» con la fila que empieza en 1 €
        [TestCase(4, 3000, null, true)]   // fila abierta (más de 30) con «Más de 50 €»
        [TestCase(2, 1500, 2500, true)]
        public void Tramo_ConfirmaSiSeSolapaConLaFila(int indice, int min, int? max, bool confirma)
        {
            var r = ReglaRecompensa.DeTramo(TramoGasto.Todos[indice], ValorPrecio.Rango(min, max));
            Assert.AreEqual(confirma ? (10, 15) : (15, 20), (r.Monedas, r.Xp));
        }

        [Test] public void Tramo_SinFila_Distinto()
        {
            var r = ReglaRecompensa.DeTramo(TramoGasto.Todos[1], null);
            Assert.AreEqual((15, 20), (r.Monedas, r.Xp));
        }

        [Test] public void Tramo_FilaFijaODesde()
        {
            Assert.True(ReglaRecompensa.Solapa(TramoGasto.Todos[1], ValorPrecio.Fijo(1000)));
            Assert.False(ReglaRecompensa.Solapa(TramoGasto.Todos[1], ValorPrecio.Fijo(2000)));
            Assert.True(ReglaRecompensa.Solapa(TramoGasto.Todos[4], ValorPrecio.Desde(1500)));
            Assert.False(ReglaRecompensa.Solapa(TramoGasto.Todos[0], ValorPrecio.Desde(1500)));
        }

        [Test] public void Recompensa_Mas_SumaYGuardaPionero()
        {
            var r = ReglaRecompensa.Pionero().Mas(ReglaRecompensa.Valorar());
            Assert.AreEqual((30, 40, true), (r.Monedas, r.Xp, r.Pionero));
            Assert.Throws<ArgumentException>(() => new Recompensa(-1, 0));
        }

        [Test] public void Tabla_CabeEnElTopeDeLasReglas()
        {
            foreach (var r in new[] { ReglaRecompensa.Confirmar(EstadoFrescura.Antiguo), ReglaRecompensa.Distinto(),
                         ReglaRecompensa.Pionero(), ReglaRecompensa.Valorar() })
            {
                Assert.That(r.Monedas, Is.InRange(1, ParametrosNegocio.RecompensaTopeMonedas));
                Assert.That(r.Xp, Is.InRange(1, ParametrosNegocio.RecompensaTopeXp));
            }
        }

        // ── Nivel ──

        [TestCase(0, 1, 0)] [TestCase(149, 1, 149)] [TestCase(150, 2, 0)] [TestCase(155, 2, 5)] [TestCase(450, 4, 0)] [TestCase(-5, 1, 0)]
        public void Nivel_CadaCientoCincuenta(long xp, long nivel, int progreso)
        {
            var n = Nivel.De(xp);
            Assert.AreEqual(nivel, n.Numero); Assert.AreEqual(progreso, n.Progreso); Assert.AreEqual(150, n.Total);
        }

        [Test] public void Nivel_140Mas15_Nivel2Progreso5()
        {
            var n = Nivel.De(140 + ReglaRecompensa.Confirmar(EstadoFrescura.AlDia).Xp);
            Assert.AreEqual(2, n.Numero); Assert.AreEqual(5, n.Progreso);
        }

        // ── Incremento en el almacén de memoria ──

        [Test] public async Task Almacen_Incremento_SumaYAusenteValeCero()
        {
            var almacen = new AlmacenEnMemoria();
            await almacen.Escribir("usuarios/a", new Dictionary<string, object> { ["monedas"] = new Incremento(10) });
            Assert.AreEqual(10L, almacen.Leer("usuarios/a").Result.Valor.Campos["monedas"]);
            await almacen.Escribir("usuarios/a", new Dictionary<string, object> { ["monedas"] = new Incremento(5) });
            Assert.AreEqual(15L, almacen.Leer("usuarios/a").Result.Valor.Campos["monedas"]);
            almacen.Poner("usuarios/b", new Dictionary<string, object> { ["xp"] = "texto" });
            await almacen.Escribir("usuarios/b", new Dictionary<string, object> { ["xp"] = new Incremento(7) });
            Assert.AreEqual(7L, almacen.Leer("usuarios/b").Result.Valor.Campos["xp"]);
        }

        [Test] public async Task Almacen_IncrementoEnLote_SumaAlGuardado_YRechazoNoSuma()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner("usuarios/a", new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 100L, ["xp"] = 140L });
            var lote = new (string, IReadOnlyDictionary<string, object>)[] {
                ("usuarios/a/aportes/x", new Dictionary<string, object> { ["creado"] = HoraServidor.Ahora }),
                ("usuarios/a", new Dictionary<string, object> { ["monedas"] = new Incremento(10), ["xp"] = new Incremento(15) }) };
            Assert.True((await almacen.EscribirLote(lote)).Ok);
            var campos = almacen.Leer("usuarios/a").Result.Valor.Campos;
            Assert.AreEqual(110L, campos["monedas"]); Assert.AreEqual(155L, campos["xp"]); Assert.AreEqual("cliente", campos["tipo"]);

            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.False((await almacen.EscribirLote(lote)).Ok);
            Assert.AreEqual(110L, almacen.Leer("usuarios/a").Result.Valor.Campos["monedas"]);
        }

        // ── Servicio de progreso ──

        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        const string Usuario = "usuarios/falsa";
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioProgreso progreso;

        [SetUp] public void Preparar()
        {
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), Task.Delay, almacen);
        }
        [TearDown] public void Cerrar() => progreso?.Dispose();

        void Cliente(long monedas, long xp) => almacen.Poner(Usuario, new Dictionary<string, object>
            { ["tipo"] = "cliente", ["monedas"] = monedas, ["xp"] = xp });

        [Test] public void Progreso_Cliente_LeeMonedasXpYNivel_YAvisa()
        {
            Cliente(30, 140); auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas);
            Assert.AreSame(progreso, cuentas.Progreso);
            Assert.AreEqual(30, progreso.Monedas); Assert.AreEqual(140, progreso.Xp);
            Assert.AreEqual(1, progreso.Nivel.Numero); Assert.AreEqual(140, progreso.Progreso);
            int avisos = 0; progreso.Cambiado += () => avisos++;
            Cliente(40, 155);
            Assert.AreEqual(1, avisos); Assert.AreEqual(40, progreso.Monedas);
            Assert.AreEqual(2, progreso.Nivel.Numero); Assert.AreEqual(5, progreso.Progreso);
        }

        [Test] public void Progreso_SinSesion_TodoACero_SinEscucha()
        {
            Cliente(30, 140);
            int antes = almacen.Escuchando;
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(antes, almacen.Escuchando);
            Assert.AreEqual((0L, 0L, 1L), (progreso.Monedas, progreso.Xp, progreso.Nivel.Numero));
        }

        [Test] public void Progreso_Negocio_TodoACero_SinEscucha()
        {
            almacen.Poner(Usuario, new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(CuentasFalsas.Ana);
            int antes = almacen.Escuchando;
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(antes, almacen.Escuchando);
            Assert.AreEqual((0L, 0L), (progreso.Monedas, progreso.Xp));
        }

        [Test] public void Progreso_CerrarSesion_VuelveACero_YDejaDeEscuchar()
        {
            Cliente(30, 140); auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(30, progreso.Monedas);
            auth.Poner(null);
            Assert.AreEqual((0L, 0L), (progreso.Monedas, progreso.Xp));
            Cliente(99, 99);
            Assert.AreEqual(0, progreso.Monedas);
        }

        [Test] public void Progreso_LoteEnCola_NoSumaHastaQueLoConfirmaElServidor()
        {
            Cliente(10, 15); auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas);
            almacen.PonerPendiente(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 20L, ["xp"] = 30L });
            Assert.AreEqual((10L, 15L), (progreso.Monedas, progreso.Xp), "Saldo del servidor, sin el lote en cola.");
            almacen.Confirmar(Usuario);
            Assert.AreEqual((20L, 30L), (progreso.Monedas, progreso.Xp));
        }

        [Test] public void Progreso_AbrirConAlgoEnCola_EnsenaLoQueHay_YLuegoSoloElServidor()
        {
            auth.Poner(CuentasFalsas.Ana);
            almacen.PonerPendiente(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 40L, ["xp"] = 155L });
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual((40L, 155L, 2L), (progreso.Monedas, progreso.Xp, progreso.Nivel.Numero), "Sin foto del servidor aún: lo que hay.");
            almacen.Confirmar(Usuario);
            almacen.PonerPendiente(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 50L, ["xp"] = 170L });
            Assert.AreEqual((40L, 155L), (progreso.Monedas, progreso.Xp), "Ya vista una del servidor: la cola no cuenta.");
        }

        [Test] public void Tope_IgualQueEnLasReglasDeFirestore()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            int inicio = reglas.IndexOf("function recompensaValida", StringComparison.Ordinal);
            Assert.GreaterOrEqual(inicio, 0, "Falta recompensaValida en firestore.rules");
            int fin = reglas.IndexOf("function copiaNueva", inicio, StringComparison.Ordinal);
            var funcion = reglas.Substring(inicio, fin - inicio);
            StringAssert.Contains("d.get('monedas', 0) - antes.get('monedas', 0) <= " + ParametrosNegocio.RecompensaTopeMonedas, funcion);
            StringAssert.Contains("d.get('xp', 0) - antes.get('xp', 0) <= " + ParametrosNegocio.RecompensaTopeXp, funcion);
        }

        [Test] public void Progreso_SinCampos_Cero_YNumerosRaros()
        {
            almacen.Poner(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente" });
            auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual((0L, 0L), (progreso.Monedas, progreso.Xp));
            almacen.Poner(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 12.0, ["xp"] = "mucho" });
            Assert.AreEqual((12L, 0L), (progreso.Monedas, progreso.Xp));
        }

        [Test] public void Progreso_Dispose_DejaDeEscuchar()
        {
            Cliente(30, 140); auth.Poner(CuentasFalsas.Ana);
            int antes = almacen.Escuchando;
            progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(antes + 1, almacen.Escuchando);
            progreso.Dispose();
            Assert.AreEqual(antes, almacen.Escuchando); Assert.IsNull(cuentas.Progreso);
            progreso = null;
        }
    }
}
