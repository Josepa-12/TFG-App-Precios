using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 6.1: «Tu actividad». ServicioActividad sobre un almacén en memoria (aportes de la copia privada, páginas de 20,
    /// favoritos y sesión) y el tipo del aporte que ahora se guarda en la copia privada. La pantalla va en PruebasActividadEnPantalla.
    /// </summary>
    public class PruebasActividad
    {
        const string Uid = "falsa";
        static string Ruta(string id) => "usuarios/" + Uid + "/aportes/" + id;
        public static string Id(int i) => "a" + i.ToString("D19");

        class PreferenciasFalsas : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioActividad actividad;
        int cambios;

        [SetUp]
        public void Crear()
        {
            almacen = new AlmacenEnMemoria();
            auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new PreferenciasFalsas(), Task.Delay, almacen);
        }

        [TearDown]
        public void Limpiar() => actividad?.Dispose();

        static Lugar Bar() => new Lugar("bar-pepe", "Bar Pepe", "Bar", Plantilla.Hosteleria, default,
            conceptos: new[] { PruebasFlujoPregunta.Concepto("cafe", ValorPrecio.Fijo(250)) });

        ServicioActividad Abrir(string tipo = "cliente", Func<string, Lugar> buscar = null, bool sesion = true)
        {
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = tipo });
            if (sesion) auth.Poner(CuentasFalsas.Ana);
            actividad = new ServicioActividad(cuentas, new AportesFirestore(almacen), buscar ?? (id => id == "bar-pepe" ? Bar() : null));
            actividad.Cambiado += () => cambios++;
            return actividad;
        }

        public static Dictionary<string, object> Fijo(string lugar, string concepto, int cent, DateTime creado, string tipo = null)
        {
            var d = new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["creado"] = creado,
                ["visitaId"] = lugar + "_20261201",
            };
            if (tipo != null) d["tipo"] = tipo;
            return d;
        }

        void Poner(string id, Dictionary<string, object> campos) => almacen.Poner(Ruta(id), campos);

        [Test]
        public void Vacio_SinAportes_LeidoYSinNada()
        {
            var s = Abrir();
            Assert.IsTrue(s.Disponible);
            Assert.IsTrue(s.Leido);
            Assert.AreEqual(0, s.TotalAportes);
            Assert.AreEqual(0, s.Aportes.Count);
            Assert.IsFalse(s.HayMas);
            Assert.AreEqual(0, s.Pendientes.Count);
            Assert.AreEqual(0, s.Favoritos.Count);
        }

        [Test]
        public void Aportes_MasRecientesPrimero_ConLugarConceptoYTipo()
        {
            var ahora = DateTime.UtcNow;
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, ahora.AddDays(-3), "confirmacion"));
            Poner(Id(2), Fijo("bar-pepe", "cafe", 300, ahora.AddMinutes(-5), "distinto"));
            Poner(Id(3), Fijo("bar-pepe", "otro-id", 1200, ahora.AddDays(-1), "pionero"));
            var s = Abrir();
            CollectionAssert.AreEqual(new[] { Id(2), Id(3), Id(1) }, s.Aportes.Select(a => a.Id).ToArray());
            var primero = s.Aportes[0];
            Assert.AreEqual("Bar Pepe", primero.NombreLugar);
            Assert.AreEqual("Sesión", primero.NombreConcepto);
            Assert.AreEqual("sesión", primero.Unidad);
            Assert.AreEqual("distinto", primero.Aporte.Tipo);
            Assert.AreEqual(300, primero.Aporte.ImporteCent);
            Assert.IsFalse(primero.PorEnviar);
            Assert.IsNull(s.Aportes[1].NombreConcepto, "Un concepto que el lugar no conoce: sin nombre (la pantalla enseña su id).");
            Assert.AreEqual("pionero", s.Aportes[1].Aporte.Tipo);
        }

        [Test]
        public void Aportes_Antiguo_SinTipoYLugarDesconocidoConSuId()
        {
            Poner(Id(1), Fijo("sitio-raro", "cafe", 250, DateTime.UtcNow));
            var s = Abrir();
            var a = s.Aportes.Single();
            Assert.AreEqual("", a.Aporte.Tipo);
            Assert.AreEqual("sitio-raro", a.NombreLugar);
        }

        [Test]
        public void Aportes_TipoDesconocido_SeIgnora()
        {
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow, "inventado"));
            Assert.AreEqual("", Abrir().Aportes.Single().Aporte.Tipo);
        }

        [Test]
        public void Aportes_Tramo_ConLosCincoTramosYElAbierto()
        {
            var ahora = DateTime.UtcNow;
            Poner(Id(1), new Dictionary<string, object>
            {
                ["lugarId"] = "bar-pepe", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = 2000,
                ["creado"] = ahora, ["visitaId"] = "bar-pepe_20261201",
            });
            Poner(Id(2), new Dictionary<string, object>
            {
                ["lugarId"] = "bar-pepe", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 5000, ["maxCent"] = null,
                ["creado"] = ahora.AddMinutes(-1), ["visitaId"] = "bar-pepe_20261130",
            });
            var s = Abrir();
            Assert.IsTrue(s.Aportes[0].Aporte.EsTramo);
            Assert.AreEqual(1000, s.Aportes[0].Aporte.MinCent);
            Assert.AreEqual(2000, s.Aportes[0].Aporte.MaxCent);
            Assert.IsNull(s.Aportes[1].Aporte.MaxCent);
        }

        [Test]
        public void Aportes_ConPrecioQueNoSePuedeLeer_NoSale()
        {
            Poner(Id(1), Fijo("bar-pepe", "cafe", 0, DateTime.UtcNow));
            Poner(Id(2), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow));
            var s = Abrir();
            Assert.AreEqual(Id(2), s.Aportes.Single().Id);
        }

        [Test]
        public void Paginas_45Aportes_VeinteYVerMasDeVeinteEnVeinte()
        {
            var ahora = DateTime.UtcNow;
            for (int i = 0; i < 45; i++) Poner(Id(i), Fijo("bar-pepe", "cafe", 100 + i, ahora.AddMinutes(-i), "confirmacion"));
            var s = Abrir();
            Assert.AreEqual(45, s.TotalAportes);
            Assert.AreEqual(ServicioActividad.Pagina, s.Aportes.Count);
            Assert.AreEqual(Id(0), s.Aportes[0].Id, "El más reciente, primero.");
            Assert.IsTrue(s.HayMas);
            int antes = cambios;
            s.VerMas();
            Assert.AreEqual(40, s.Aportes.Count);
            Assert.AreEqual(Id(39), s.Aportes[39].Id);
            Assert.Greater(cambios, antes, "Avisa de que hay otros 20.");
            Assert.IsTrue(s.HayMas);
            s.VerMas();
            Assert.AreEqual(45, s.Aportes.Count);
            Assert.IsFalse(s.HayMas);
            s.VerMas();
            Assert.AreEqual(45, s.Aportes.Count, "Sin más, no cambia.");
        }

        [Test]
        public void Paginas_ExactamenteVeinte_SinVerMas()
        {
            for (int i = 0; i < 20; i++) Poner(Id(i), Fijo("bar-pepe", "cafe", 100 + i, DateTime.UtcNow.AddMinutes(-i)));
            Assert.IsFalse(Abrir().HayMas);
        }

        [Test]
        public void SinConexion_EnColaConFechaAntigua_QuedaSegundaYPorEnviar()
        {
            var ahora = DateTime.UtcNow;
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, ahora, "confirmacion"));
            almacen.PonerPendiente(Ruta(Id(2)), Fijo("bar-pepe", "cafe", 275, ahora.AddDays(-9), "distinto"));
            var s = Abrir();
            Assert.AreEqual(Id(1), s.Aportes[0].Id);
            Assert.IsTrue(s.Aportes[1].PorEnviar);
            almacen.Confirmar(Ruta(Id(2)));
            Assert.IsFalse(s.Aportes.Single(a => a.Id == Id(2)).PorEnviar, "Al confirmarse deja de estar por enviar.");
        }

        [Test]
        public void SinConexion_EnColaSinCreado_VaPrimeroYPorEnviar()
        {
            var ahora = DateTime.UtcNow;
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, ahora.AddDays(-1), "confirmacion"));
            Poner(Id(2), Fijo("bar-pepe", "cafe", 260, ahora.AddMinutes(-1), "confirmacion"));
            var enCola = Fijo("bar-pepe", "cafe", 275, ahora, "distinto");
            enCola.Remove("creado"); // el servidor aún no ha puesto su hora
            almacen.PonerPendiente(Ruta(Id(3)), enCola);
            var s = Abrir();
            Assert.AreEqual(Id(3), s.Aportes[0].Id);
            Assert.IsTrue(s.Aportes[0].PorEnviar);
            Assert.IsNull(s.Aportes[0].Creado);
            Assert.AreEqual(Id(2), s.Aportes[1].Id);
        }

        [Test]
        public void EnVivo_UnAporteNuevo_Avisa()
        {
            var s = Abrir();
            int antes = cambios;
            Poner(Id(7), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow, "confirmacion"));
            Assert.AreEqual(1, s.Aportes.Count);
            Assert.Greater(cambios, antes);
        }

        [TestCase("negocio")]
        [TestCase("")]
        public void NoCliente_NoDisponibleNiLee(string tipo)
        {
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow));
            var campos = new Dictionary<string, object>();
            if (tipo != "") campos["tipo"] = tipo;
            almacen.Poner("usuarios/" + Uid, campos);
            auth.Poner(CuentasFalsas.Ana);
            actividad = new ServicioActividad(cuentas, new AportesFirestore(almacen), _ => null);
            Assert.IsFalse(actividad.Disponible);
            Assert.AreEqual(0, actividad.Aportes.Count);
            Assert.AreEqual(0, actividad.Pendientes.Count);
            Assert.AreEqual(0, actividad.Favoritos.Count);
        }

        [Test]
        public void SinSesion_NoDisponible()
        {
            var s = Abrir(sesion: false);
            Assert.IsFalse(s.Disponible);
            Assert.IsFalse(s.Leido);
        }

        [Test]
        public void CerrarSesion_VaciaYAvisa()
        {
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow));
            var s = Abrir();
            Assert.AreEqual(1, s.Aportes.Count);
            int antes = cambios;
            auth.Poner(null);
            Assert.AreEqual(0, s.Aportes.Count);
            Assert.AreEqual(0, s.TotalAportes);
            Assert.IsFalse(s.Leido);
            Assert.Greater(cambios, antes);
        }

        [Test]
        public void Dispose_DejaDeEscucharYSeQuitaDeLaCuenta()
        {
            var s = Abrir();
            Assert.AreSame(s, cuentas.Actividad);
            int escuchando = almacen.Escuchando;
            s.Dispose();
            Assert.IsNull(cuentas.Actividad);
            Assert.Less(almacen.Escuchando, escuchando);
            int antes = cambios;
            Poner(Id(1), Fijo("bar-pepe", "cafe", 250, DateTime.UtcNow));
            Assert.AreEqual(antes, cambios);
        }

        [Test]
        public void Favoritos_LosDeLaCuenta_YAvisaAlCambiar()
        {
            almacen.Poner("usuarios/" + Uid + "/favoritos/bar-pepe", new Dictionary<string, object>
                { ["tipo"] = "lugar", ["lugarId"] = "bar-pepe", ["creado"] = DateTime.UtcNow });
            using (var favoritos = new ServicioFavoritos(almacen, cuentas))
            {
                var s = Abrir();
                Assert.AreEqual("bar-pepe", s.Favoritos.Single().Id);
                int antes = cambios;
                almacen.Poner("usuarios/" + Uid + "/favoritos/otro", new Dictionary<string, object>
                    { ["tipo"] = "lugar", ["lugarId"] = "otro", ["creado"] = DateTime.UtcNow });
                Assert.AreEqual(2, s.Favoritos.Count);
                Assert.Greater(cambios, antes);
            }
        }

        // ── El tipo se guarda en la copia privada (decidido el 02/12) ──

        [TestCase("confirmacion")]
        [TestCase("distinto")]
        [TestCase("pionero")]
        public async Task Crear_GuardaElTipoSoloEnLaCopiaPrivada(string tipo)
        {
            var aporte = new Aporte("bar-pepe", "cafe", 250, tipo: tipo);
            var visita = new Visita("bar-pepe", DateTime.UtcNow, EstadoVisita.Pendiente);
            var r = await new AportesFirestore(almacen).Crear(Uid, visita, aporte);
            Assert.IsTrue(r.Ok);
            var publico = almacen.Escrituras.Single(e => e.ruta.StartsWith("lugares/")).campos;
            var privado = almacen.Escrituras.Single(e => e.ruta.StartsWith("usuarios/" + Uid + "/aportes/")).campos;
            Assert.AreEqual(tipo, privado["tipo"]);
            Assert.IsFalse(publico.ContainsKey("tipo"), "El aporte público sigue sin autor ni tipo.");
        }

        [Test]
        public async Task Crear_UnTramoNoLlevaTipo()
        {
            var aporte = Aporte.DeTramo("bar-pepe", TramoGasto.Todos[1]);
            var visita = new Visita("bar-pepe", DateTime.UtcNow, EstadoVisita.Pendiente);
            await new AportesFirestore(almacen).Crear(Uid, visita, aporte);
            var privado = almacen.Escrituras.Single(e => e.ruta.StartsWith("usuarios/" + Uid + "/aportes/")).campos;
            Assert.IsFalse(privado.ContainsKey("tipo"));
            Assert.AreEqual("tramo", privado["forma"]);
        }

        [Test]
        public async Task Crear_LuegoSeLee_ConElTipoYLaFechaDeLaCopia()
        {
            var aporte = new Aporte("bar-pepe", "cafe", 250, tipo: "pionero");
            var visita = new Visita("bar-pepe", DateTime.UtcNow, EstadoVisita.Pendiente);
            await new AportesFirestore(almacen).Crear(Uid, visita, aporte);
            CopiaAporte copia = null;
            using (new AportesFirestore(almacen).EscucharPendientes(Uid, r => copia = r.Valor.Single(c => c.Id == aporte.Id)))
            {
                Assert.IsNotNull(copia);
                Assert.AreEqual("pionero", copia.Aporte.Tipo);
            }
        }

        [Test]
        public void DeCopia_TipoConocidoSeConserva_DesconocidoYNuloQuedanVacios()
        {
            Assert.AreEqual("distinto", Aporte.DeCopia(Id(1), "bar-pepe", "cafe", 250, "distinto").Tipo);
            Assert.AreEqual("", Aporte.DeCopia(Id(1), "bar-pepe", "cafe", 250, "tramo").Tipo);
            Assert.AreEqual("", Aporte.DeCopia(Id(1), "bar-pepe", "cafe", 250).Tipo);
        }
    }
}
