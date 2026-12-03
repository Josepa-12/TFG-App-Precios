using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 8.5, lógica: los puntos de revisión, el estado de cada precio, los avisos agrupados sin autor, el «hace…» y el
    /// servicio del panel (locales con su estado, el último abierto, precios, avisos y ofertas).
    /// </summary>
    public class PruebasPanelNegocio
    {
        static readonly DateTime Ahora = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        static Aviso A(string concepto, TipoAviso tipo, double dias, double peso = 1, string lugar = "bar-la-plaza") =>
            new Aviso(lugar, concepto, tipo, peso, Ahora.AddDays(-dias));

        // ---- ReglaRevision.Puntos

        [Test] public void Puntos_SumaLosPesosPorConcepto_YElCierreAparte()
        {
            var p = ReglaRevision.Puntos(new[]
            {
                A("cafe", TipoAviso.PrecioCambiado, 2, 1), A("cafe", TipoAviso.NoSeOfrece, 3, 1.5), A("tostada", TipoAviso.PrecioCambiado, 1, 2),
                A("*", TipoAviso.Cerrado, 4, 2),
            }, null, Ahora);
            Assert.AreEqual(2.5, p["cafe"], 1e-9);
            Assert.AreEqual(2, p["tostada"], 1e-9);
            Assert.AreEqual(2, p["*"], 1e-9);
        }

        [Test] public void Puntos_Ignora_ElAntiguo_ElDeOferta_YLoAnteriorAlUltimoAporte()
        {
            var aportes = new[] { AportePrecio.Fijo("cafe", 150, Ahora.AddDays(-2.5)) };
            var p = ReglaRevision.Puntos(new[]
            {
                A("cafe", TipoAviso.PrecioCambiado, 3),            // anterior al aporte
                A("cafe", TipoAviso.PrecioCambiado, 1),            // posterior: cuenta
                A("tostada", TipoAviso.PrecioCambiado, 200),       // fuera de los 6 meses
                A("oferta-abcdefghij0123456789", TipoAviso.OfertaCaducada, 1),
            }, aportes, Ahora);
            Assert.AreEqual(1, p["cafe"], 1e-9);
            Assert.IsFalse(p.ContainsKey("tostada"));
            Assert.IsFalse(p.ContainsKey("oferta-abcdefghij0123456789"));
        }

        [Test] public void Puntos_CoincideConCalcular_EnLoQueEstaEnRevision()
        {
            var avisos = new[] { A("cafe", TipoAviso.PrecioCambiado, 1, 2), A("cafe", TipoAviso.PrecioCambiado, 2, 1), A("tostada", TipoAviso.PrecioCambiado, 1, 2) };
            var puntos = ReglaRevision.Puntos(avisos, null, Ahora);
            var revision = ReglaRevision.Calcular(avisos, null, Ahora);
            foreach (var par in puntos) Assert.AreEqual(par.Value >= ParametrosNegocio.RevisionPuntos, revision.EnRevision(par.Key), par.Key);
        }

        [Test] public void Puntos_CoincideConCalcular_ConAportes_CierreYAvisosFueraDeVentana()
        {
            var aportes = new[] { AportePrecio.Fijo("cafe", 150, Ahora.AddDays(-2.5)), AportePrecio.Fijo("tapa", 250, Ahora.AddDays(-10)) };
            var avisos = new[]
            {
                A("cafe", TipoAviso.PrecioCambiado, 3, 2),                 // antes del aporte del café: no cuenta
                A("cafe", TipoAviso.PrecioCambiado, 1, 1),                 // después: 1 punto
                A("tapa", TipoAviso.PrecioCambiado, 1, 2), A("tapa", TipoAviso.NoSeOfrece, 2, 1.5), // 3,5: en revisión
                A("tostada", TipoAviso.PrecioCambiado, 200, 2),            // fuera de los 6 meses
                A("*", TipoAviso.Cerrado, 1, 2), A("*", TipoAviso.Cerrado, 2, 1.5), // cierre: 3,5
                A("*", TipoAviso.Cerrado, 220, 2),                         // fuera de la ventana
            };
            var puntos = ReglaRevision.Puntos(avisos, aportes, Ahora);
            var revision = ReglaRevision.Calcular(avisos, aportes, Ahora);
            Assert.IsFalse(puntos.ContainsKey("tostada"));
            Assert.IsTrue(revision.PosibleCierre, "El cierre suma 3,5 puntos: todo el local en revisión.");
            foreach (var id in new[] { "cafe", "tapa", "tostada", "otro" })
                Assert.AreEqual(revision.EnRevision(id), puntos.TryGetValue(id, out var v) && v >= ParametrosNegocio.RevisionPuntos
                    || (puntos.TryGetValue("*", out var c) && c >= ParametrosNegocio.RevisionPuntos), id);
        }

        // ---- ReglaPanelNegocio

        static Concepto Con(string id, string nombre, FuentesPrecio fuentes) => new Concepto(id, "", nombre, "unidad", fuentes);

        static Lugar Local() => new Lugar("bar-la-plaza", "Bar La Plaza", "Bar", Plantilla.Hosteleria, default, "Calle Ancha 10", conceptos: new[]
        {
            Con("cana", "Caña", new FuentesPrecio(Plantilla.Hosteleria, null, new[] { new Declaracion(ValorPrecio.Fijo(180), Ahora.AddDays(-1)) })),
            Con("tapa", "Tapa", new FuentesPrecio(Plantilla.Hosteleria, null, null, new[]
            {
                AportePrecio.Fijo("tapa", 250, Ahora.AddDays(-1)), AportePrecio.Fijo("tapa", 250, Ahora.AddDays(-2)),
                AportePrecio.Fijo("tapa", 250, Ahora.AddDays(-3)), AportePrecio.Fijo("tapa", 250, Ahora.AddDays(-4)),
            })),
            Con("menu", "Menú del día", new FuentesPrecio(Plantilla.Hosteleria, new PrecioWeb(ValorPrecio.Fijo(1100), "https://example.org", Ahora.AddDays(-5)))),
            Con("cafe", "Café", new FuentesPrecio(Plantilla.Hosteleria)),
        });

        [Test] public void Precios_CadaEstado_SegunSuOrigen_YEnRevisionManda()
        {
            var avisos = new[] { A("menu", TipoAviso.PrecioCambiado, 1, 2), A("menu", TipoAviso.NoSeOfrece, 2, 1) };
            var filas = ReglaPanelNegocio.Precios(Local(), ReglaRevision.Calcular(avisos, null, Ahora), ReglaRevision.Puntos(avisos, null, Ahora), Ahora);
            Assert.AreEqual(EstadoPrecioPanel.Declarado, filas.Single(f => f.ConceptoId == "cana").Estado);
            var tapa = filas.Single(f => f.ConceptoId == "tapa");
            Assert.AreEqual(EstadoPrecioPanel.Clientes, tapa.Estado);
            Assert.AreEqual(4, tapa.Precio.Origen.NClientes);
            var menu = filas.Single(f => f.ConceptoId == "menu");
            Assert.AreEqual(EstadoPrecioPanel.EnRevision, menu.Estado);
            Assert.AreEqual(3, menu.Puntos, 1e-9);
            Assert.IsTrue(menu.Precio.TienePrecio, "El precio se sigue mostrando.");
            Assert.AreEqual(EstadoPrecioPanel.SinPrecio, filas.Single(f => f.ConceptoId == "cafe").Estado);
            Assert.AreEqual(4, filas.Count);
        }

        [Test] public void Precios_ConPosibleCierre_TodosEnRevision_ConlosPuntosDelCierre()
        {
            var avisos = new[] { A("*", TipoAviso.Cerrado, 1, 2), A("*", TipoAviso.Cerrado, 2, 1.5) };
            var filas = ReglaPanelNegocio.Precios(Local(), ReglaRevision.Calcular(avisos, null, Ahora), ReglaRevision.Puntos(avisos, null, Ahora), Ahora);
            Assert.AreEqual(3, filas.Count(f => f.Estado == EstadoPrecioPanel.EnRevision), "Salvo el que no tiene precio.");
            Assert.AreEqual(3.5, filas.First(f => f.Estado == EstadoPrecioPanel.EnRevision).Puntos, 1e-9);
            Assert.AreEqual(EstadoPrecioPanel.SinPrecio, filas.Single(f => f.ConceptoId == "cafe").Estado);
        }

        [Test] public void Avisos_AgrupadosPorConcepto_SinAutor_SoloSeisMeses_ElRecienteAntes()
        {
            var grupos = ReglaPanelNegocio.Avisos(new[]
            {
                A("menu", TipoAviso.PrecioCambiado, 2), A("menu", TipoAviso.NoSeOfrece, 5), A("tapa@con-vino", TipoAviso.PrecioCambiado, 8),
                A("*", TipoAviso.Cerrado, 90), A("cafe", TipoAviso.PrecioCambiado, 400), A("oferta-abcdefghij0123456789", TipoAviso.OfertaCaducada, 1),
            }, id => id == "menu" ? "Menú del día" : id == "tapa" ? "Tapa" : null, Ahora);
            CollectionAssert.AreEqual(new[] { "oferta-abcdefghij0123456789", "menu", "tapa", "*" }, grupos.Select(g => g.ConceptoId).ToArray());
            var menu = grupos.Single(g => g.ConceptoId == "menu");
            Assert.AreEqual("Menú del día", menu.Nombre);
            CollectionAssert.AreEqual(new[] { TipoAviso.PrecioCambiado, TipoAviso.NoSeOfrece }, menu.Avisos.Select(a => a.Tipo).ToArray());
            Assert.AreEqual("Tapa", grupos.Single(g => g.ConceptoId == "tapa").Nombre, "Una variante cuenta en su concepto.");
            Assert.IsTrue(grupos.Single(g => g.ConceptoId == "*").EsDelNegocio);
            Assert.IsTrue(grupos.First().EsDeOferta);
            Assert.IsFalse(grupos.Any(g => g.ConceptoId == "cafe"));
        }

        [TestCase(0, UnidadAntiguedad.Hoy, 0)]
        [TestCase(1, UnidadAntiguedad.Ayer, 1)]
        [TestCase(2, UnidadAntiguedad.Dias, 2)]
        [TestCase(29, UnidadAntiguedad.Dias, 29)]
        [TestCase(30, UnidadAntiguedad.Meses, 1)]
        [TestCase(95, UnidadAntiguedad.Meses, 3)]
        [TestCase(-1, UnidadAntiguedad.Hoy, 0)]
        public void Antiguedad_HoyAyerDiasMeses(int dias, UnidadAntiguedad unidad, int n)
        {
            var ahora = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Local);
            var r = ReglaPanelNegocio.Antiguedad(ahora.AddDays(-dias), ahora);
            Assert.AreEqual(unidad, r.unidad); Assert.AreEqual(n, r.n);
        }

        [TestCase(3.0, "3")] [TestCase(3.5, "3,5")] [TestCase(2.25, "2,3")] [TestCase(1.0, "1")]
        public void TextoPuntos_ConComa_UnDecimalComoMucho(double puntos, string texto) =>
            Assert.AreEqual(texto, ReglaPanelNegocio.TextoPuntos(puntos));

        // ---- ServicioPanelNegocio

        sealed class Prefs : IPreferencias
        {
            readonly Dictionary<string, string> d = new Dictionary<string, string>();
            public string Leer(string clave) => d.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => d[clave] = valor;
            public void Borrar(string clave) => d.Remove(clave);
        }

        sealed class Repo : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                Local(),
                new Lugar("bar-sol", "Bar Sol", "Bar", Plantilla.Hosteleria, default, "Plaza del Cabildo 3"),
            });
        }

        AlmacenEnMemoria almacen; CuentasFalsas auth; ServicioCuentas cuentas; Prefs prefs; ServicioNegocio negocio; ServicioLugares lugares;
        ServicioAportesLugares aportes; SynchronizationContext anterior;
        readonly List<IDisposable> abiertos = new List<IDisposable>();

        [SetUp] public void Crear()
        {
            anterior = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            abiertos.Clear();
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); prefs = new Prefs();
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            lugares = new ServicioLugares(new Repo()); lugares.Cargar();
        }

        [TearDown] public void Limpiar()
        {
            foreach (var a in abiertos) a.Dispose();
            negocio?.Dispose(); negocio = null;
            SynchronizationContext.SetSynchronizationContext(anterior);
        }

        sealed class NegocioFalso : INegocio
        {
            readonly INegocio real;
            public bool FallaEscucha, NoResponde;
            public readonly HashSet<string> FallaDe = new HashSet<string>();
            public NegocioFalso(INegocio real) { this.real = real; }
            public Task<Resultado<Propiedad>> De(string id) =>
                FallaDe.Contains(id) ? Task.FromResult(Resultado<Propiedad>.Fallo(ErroresServidor.SinConexion)) : real.De(id);
            public Task<Resultado<string>> Contacto(string id) => real.Contacto(id);
            public Task<Resultado<bool>> Crear(string uid, string id, EstadoPropiedad e) => real.Crear(uid, id, e);
            public Task<Resultado<bool>> Promover(string id) => real.Promover(id);
            public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<string>>> alCambiar)
            {
                if (NoResponde) return new Nada();
                if (FallaEscucha) { alCambiar(Resultado<IReadOnlyList<string>>.Fallo(ErroresServidor.SinConexion)); return new Nada(); }
                return real.Escuchar(uid, alCambiar);
            }
            sealed class Nada : IDisposable { public void Dispose() { } }
        }

        NegocioFalso falso;

        void Montar(string tipo = "negocio", params (string id, string estado)[] locales) => MontarCon(null, tipo, locales);

        void MontarCon(Action<NegocioFalso> ajustar, string tipo = "negocio", params (string id, string estado)[] locales)
        {
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = tipo });
            foreach (var (id, estado) in locales)
            {
                almacen.Poner("usuarios/falsa/locales/" + id, new Dictionary<string, object> { ["creado"] = DateTime.UtcNow });
                almacen.Poner("propiedad/" + id, new Dictionary<string, object> { ["uid"] = "falsa", ["estado"] = estado });
            }
            auth.Poner(CuentasFalsas.Ana);
            falso = new NegocioFalso(new NegocioFirestore(almacen)); ajustar?.Invoke(falso);
            negocio = new ServicioNegocio(cuentas, falso);
            var declaraciones = new ServicioDeclaraciones(new DeclaracionesFirestore(almacen), cuentas);
            var ofertas = new ServicioOfertas(new OfertasFirestore(almacen), new AvisosPublicosAlmacen(almacen), cuentas);
            aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen), lugares, declaraciones: declaraciones, ofertas: ofertas);
            new ServicioRevision(new AvisosPublicosAlmacen(almacen), aportes);
        }

        ServicioPanelNegocio Panel(int? esperaMs = null)
        {
            var s = new ServicioPanelNegocio(cuentas, lugares, aportes, () => DateTime.UtcNow, esperaMs);
            abiertos.Add(s);
            return s;
        }

        [Test] public async Task Locales_ConSuEstado_ElPrimeroPorDefecto()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"), ("bar-sol", "pendiente"));
            var s = Panel();
            Assert.IsFalse(s.Leido);
            await s.Leer();
            Assert.IsTrue(s.Leido);
            Assert.AreEqual(2, s.Locales.Count);
            Assert.AreEqual(EstadoPropiedad.Verificada, s.Locales.Single(l => l.Id == "bar-la-plaza").Estado);
            Assert.AreEqual(EstadoPropiedad.Pendiente, s.Locales.Single(l => l.Id == "bar-sol").Estado);
            Assert.AreEqual("Bar Sol", s.Locales.Single(l => l.Id == "bar-sol").Nombre);
            Assert.IsNotNull(s.Elegido);
        }

        [Test] public async Task Leer_SiLaListaDeLocalesFalla_FalloLocales_SinLeyendoNiLeido_YReintentaBien()
        {
            MontarCon(f => f.FallaEscucha = true, "negocio", ("bar-la-plaza", "verificada"));
            var s = Panel();
            await s.Leer();
            Assert.IsTrue(s.FalloLocales); Assert.IsFalse(s.Leyendo); Assert.IsFalse(s.Leido);
        }

        [Test] public async Task Leer_SiLaListaNoResponde_FalloTrasLaEspera()
        {
            MontarCon(f => f.NoResponde = true, "negocio", ("bar-la-plaza", "verificada"));
            var s = Panel(50);
            await s.Leer();
            Assert.IsTrue(s.FalloLocales); Assert.IsFalse(s.Leyendo); Assert.IsFalse(s.Leido);
        }

        [Test] public async Task Leer_UnLocalQueFalla_QuedaEnFallo_ConSuEstadoViejoQuitado_YReintentarLoRecupera()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"), ("bar-sol", "pendiente"));
            var s = Panel(); await s.Leer();
            Assert.AreEqual(EstadoPropiedad.Verificada, s.Estado("bar-la-plaza"));
            falso.FallaDe.Add("bar-la-plaza");
            await s.Leer();
            Assert.IsTrue(s.Fallo("bar-la-plaza"));
            Assert.IsNull(s.Estado("bar-la-plaza"), "Sin el estado viejo.");
            Assert.IsFalse(s.Fallo("bar-sol")); Assert.IsTrue(s.Leido); Assert.IsFalse(s.Leyendo);
            falso.FallaDe.Clear();
            await s.Leer();
            Assert.IsFalse(s.Fallo("bar-la-plaza")); Assert.AreEqual(EstadoPropiedad.Verificada, s.Estado("bar-la-plaza"));
        }

        [Test] public async Task Elegir_SeRecuerda_ParaLaProximaVez()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"), ("bar-sol", "pendiente"));
            var s = Panel(); await s.Leer();
            string otro = s.Locales.First(l => l.Id != s.Elegido).Id;
            s.Elegir(otro);
            Assert.AreEqual(otro, s.Elegido);
            var nuevo = Panel(); await nuevo.Leer();
            Assert.AreEqual(otro, nuevo.Elegido, "El último abierto.");
            s.Elegir("no-es-mio");
            Assert.AreEqual(otro, s.Elegido);
        }

        [Test] public async Task SinLocal_LeidoYVacio()
        {
            Montar("negocio");
            var s = Panel(); await s.Leer();
            Assert.IsTrue(s.Leido); Assert.IsFalse(s.FalloLocales);
            Assert.AreEqual(0, s.Locales.Count); Assert.IsNull(s.Elegido);
        }

        [Test] public void Cliente_NoEstaDisponible()
        {
            Montar("cliente");
            Assert.IsFalse(Panel().Disponible);
        }

        [Test] public async Task Precios_YEnRevision_ConLosAvisosEscuchados()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"));
            foreach (var (id, peso) in new[] { ("abcdefghij0123456789", 2L), ("klmnopqrst0123456789", 1L) })
                almacen.Poner("lugares/bar-la-plaza/avisos/" + id, new Dictionary<string, object>
                {
                    ["lugarId"] = "bar-la-plaza", ["conceptoId"] = "menu", ["tipo"] = "precio_cambiado", ["peso"] = peso, ["creado"] = DateTime.UtcNow.AddHours(-3),
                });
            var s = Panel(); await s.Leer();
            Assert.AreEqual(0, s.NumeroAvisos("bar-la-plaza"), "Sin escuchar el lugar no hay avisos.");
            aportes.Revisiones.Actualizar("bar-la-plaza", null, 0);
            Assert.AreEqual(2, s.NumeroAvisos("bar-la-plaza"));
            var menu = s.Precios("bar-la-plaza").Single(f => f.ConceptoId == "menu");
            Assert.AreEqual(EstadoPrecioPanel.EnRevision, menu.Estado);
            Assert.AreEqual(3, menu.Puntos, 1e-9);
            Assert.AreEqual(1, s.Avisos("bar-la-plaza").Count);
        }

        [Test] public async Task Ofertas_VigentesPrimero_YLasCaducadasTambien()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"));
            string Doc(string id) => "lugares/bar-la-plaza/ofertas/" + id;
            almacen.Poner(Doc("abcdefghij0123456789"), new Dictionary<string, object>
                { ["texto"] = "2x1 en cañas", ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(5)), ["creado"] = DateTime.UtcNow.AddDays(-1), ["precioCent"] = 990L });
            almacen.Poner(Doc("klmnopqrst0123456789"), new Dictionary<string, object>
                { ["texto"] = "Tapa gratis", ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(-3)), ["creado"] = DateTime.UtcNow.AddDays(-10) });
            var s = Panel(); await s.Leer();
            cuentas.Ofertas.Retener("bar-la-plaza");
            var lista = s.Ofertas("bar-la-plaza");
            Assert.AreEqual(2, lista.Count);
            Assert.IsTrue(lista[0].Vigente); Assert.AreEqual("2x1 en cañas", lista[0].Oferta.Texto);
            Assert.IsFalse(lista[1].Vigente); Assert.IsTrue(lista[1].Caducada);
            Assert.AreEqual(1, s.NumeroOfertas("bar-la-plaza"));
        }

        [Test] public async Task Cambiado_SaltaAlLlegarOfertas()
        {
            Montar("negocio", ("bar-la-plaza", "verificada"));
            var s = Panel(); await s.Leer();
            int saltos = 0; s.Cambiado += () => saltos++;
            cuentas.Ofertas.Retener("bar-la-plaza");
            almacen.Poner("lugares/bar-la-plaza/ofertas/abcdefghij0123456789", new Dictionary<string, object>
                { ["texto"] = "2x1 en cañas", ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(5)), ["creado"] = DateTime.UtcNow });
            Assert.Greater(saltos, 0);
        }
    }
}
