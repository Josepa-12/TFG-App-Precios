using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 7.1 (primera fase): avisar de que un precio está mal. Dominio, servicio, adaptador y reglas; sin pantalla.</summary>
    public class PruebasAvisos
    {
        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        const string Uid = "falsa";
        DateTime ahora;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioAvisos servicio;
        string Hoy => ahora.ToString("yyyyMMdd");

        [SetUp] public void Preparar()
        {
            ahora = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), Task.Delay, almacen);
        }
        [TearDown] public void Cerrar() { servicio?.Dispose(); servicio = null; }

        void Iniciar(string tipo = "cliente", long? aportes = null, Func<int, Task> esperar = null)
        {
            var campos = new Dictionary<string, object> { ["tipo"] = tipo };
            if (aportes != null) campos["aportes"] = aportes.Value;
            almacen.Poner("usuarios/" + Uid, campos);
            auth.Poner(CuentasFalsas.Ana);
            servicio = new ServicioAvisos(cuentas, new AvisosFirestore(almacen), () => ahora, esperar,
                () => aportes ?? 0);
        }

        // ── Dominio ──

        [TestCase(0, 1.0)] [TestCase(4, 1.0)] [TestCase(5, 1.5)] [TestCase(19, 1.5)] [TestCase(20, 2.0)] [TestCase(300, 2.0)] [TestCase(-1, 1.0)]
        public void Peso_PorAportes(long aportes, double peso) => Assert.AreEqual(peso, ReglaPeso.De(aportes));

        [TestCase(1.0, true)] [TestCase(1.5, true)] [TestCase(2.0, true)] [TestCase(0.0, false)] [TestCase(3.0, false)] [TestCase(1.2, false)]
        public void Peso_Valido(double peso, bool valido) => Assert.AreEqual(valido, ReglaPeso.Valido(peso));

        [Test] public void Tipo_TextosGuardados_ViajanDeIdaYVuelta()
        {
            var esperados = new Dictionary<TipoAviso, string> { [TipoAviso.PrecioCambiado] = "precio_cambiado",
                [TipoAviso.NoSeOfrece] = "no_se_ofrece", [TipoAviso.Cerrado] = "cerrado", [TipoAviso.OfertaCaducada] = "oferta_caducada" };
            foreach (var par in esperados) { Assert.AreEqual(par.Value, TiposAviso.Texto(par.Key)); Assert.AreEqual(par.Key, TiposAviso.Leer(par.Value)); }
            Assert.IsNull(TiposAviso.Leer("otro")); Assert.IsNull(TiposAviso.Leer(null));
        }

        [Test] public void Aviso_Valido_ClavesYCopiaId()
        {
            var a = new Aviso("bar", "sesion@con-bono", TipoAviso.PrecioCambiado, 1.5, ahora);
            Assert.AreEqual(20, a.Id.Length); Assert.AreEqual("20261202", a.Fecha);
            Assert.AreEqual("bar_sesion@con-bono_20261202", a.CopiaId); Assert.False(a.EsDelNegocio);
            var c = new Aviso("bar", "*", TipoAviso.Cerrado, 1, ahora);
            Assert.AreEqual("bar_*_20261202", c.CopiaId); Assert.True(c.EsDelNegocio);
        }

        [Test] public void Aviso_DiaEsUtc()
        {
            var local = new DateTime(2026, 12, 2, 23, 30, 0, DateTimeKind.Utc).ToLocalTime();
            Assert.AreEqual("20261202", new Aviso("bar", "cafe", TipoAviso.NoSeOfrece, 1, local).Fecha);
        }

        [TestCase("bar", "*", TipoAviso.PrecioCambiado)] [TestCase("bar", "cafe", TipoAviso.Cerrado)]
        [TestCase("Bar", "cafe", TipoAviso.NoSeOfrece)] [TestCase(null, "cafe", TipoAviso.NoSeOfrece)]
        [TestCase("bar", "Cafe Solo", TipoAviso.NoSeOfrece)] [TestCase("bar", null, TipoAviso.NoSeOfrece)]
        public void Aviso_NoValido(string lugar, string concepto, TipoAviso tipo) =>
            Assert.Throws<ArgumentException>(() => new Aviso(lugar, concepto, tipo, 1, ahora));

        [TestCase(0.0)] [TestCase(1.2)] [TestCase(3.0)]
        public void Aviso_PesoNoValido(double peso) =>
            Assert.Throws<ArgumentException>(() => new Aviso("bar", "cafe", TipoAviso.NoSeOfrece, peso, ahora));

        [Test] public void Aviso_IdMalFormado() =>
            Assert.Throws<ArgumentException>(() => new Aviso("bar", "cafe", TipoAviso.NoSeOfrece, 1, ahora, "corto"));

        // ── Servicio y adaptador ──

        [Test] public async Task Avisar_Fiable_LoteAnonimoConPeso15()
        {
            Iniciar(aportes: 7);
            int dados = 0; servicio.AvisoDado += _ => dados++;
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado);
            Assert.AreEqual(EstadoAviso.Enviado, r.Estado); Assert.True(r.Dado); Assert.AreEqual(1, dados);
            Assert.AreEqual(2, almacen.Escrituras.Count);
            var publico = almacen.Escrituras.Single(e => e.ruta.StartsWith("lugares/bar/avisos/"));
            var privado = almacen.Escrituras.Single(e => e.ruta.StartsWith("usuarios/" + Uid + "/avisos/"));
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "tipo", "peso", "creado" }, publico.campos.Keys);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "tipo", "peso", "creado", "avisoId" }, privado.campos.Keys);
            Assert.AreEqual(1.5, publico.campos["peso"]); Assert.AreEqual("precio_cambiado", publico.campos["tipo"]);
            Assert.AreSame(HoraServidor.Ahora, publico.campos["creado"]);
            Assert.AreEqual("usuarios/" + Uid + "/avisos/bar_cafe_" + Hoy, privado.ruta);
            Assert.AreEqual("lugares/bar/avisos/" + privado.campos["avisoId"], publico.ruta);
            StringAssert.DoesNotContain(Uid, publico.ruta); // sin autor en el público
            Assert.False(publico.campos.Values.Any(v => v as string == Uid));
        }

        [TestCase(0, 1.0)] [TestCase(5, 1.5)] [TestCase(20, 2.0)]
        public async Task Avisar_PesoSegunReputacion(long aportes, double peso)
        {
            Iniciar(aportes: aportes);
            await servicio.Avisar("bar", "cafe", TipoAviso.NoSeOfrece);
            Assert.AreEqual(peso, almacen.Escrituras.First().campos["peso"]);
        }

        [Test] public async Task Avisar_Cerrado_ConceptoEsterisco_AunqueLleguePorOtro()
        {
            Iniciar();
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.Cerrado);
            Assert.AreEqual(EstadoAviso.Enviado, r.Estado);
            Assert.AreEqual("*", almacen.Escrituras.First().campos["conceptoId"]);
            Assert.True(almacen.Escrituras.Any(e => e.ruta == "usuarios/" + Uid + "/avisos/bar_*_" + Hoy));
        }

        [Test] public async Task Avisar_SegundoAvisoElMismoDia_YaAvisado_SinEscribirMas()
        {
            Iniciar();
            await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado);
            int antes = almacen.Escrituras.Count; int dados = 0; servicio.AvisoDado += _ => dados++;
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.NoSeOfrece);
            Assert.AreEqual(EstadoAviso.YaAvisado, r.Estado); Assert.False(r.Dado);
            Assert.AreEqual(antes, almacen.Escrituras.Count); Assert.AreEqual(0, dados);
        }

        [Test] public async Task Avisar_OtroConceptoOOtroDia_Permitido()
        {
            Iniciar();
            Assert.AreEqual(EstadoAviso.Enviado, (await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado)).Estado);
            Assert.AreEqual(EstadoAviso.Enviado, (await servicio.Avisar("bar", "te", TipoAviso.PrecioCambiado)).Estado);
            ahora = ahora.AddDays(1);
            Assert.AreEqual(EstadoAviso.Enviado, (await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado)).Estado);
        }

        [Test] public async Task Avisar_Negocio_NoPermitido_SinEscribir()
        {
            Iniciar("negocio");
            Assert.False(servicio.Puede);
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado);
            Assert.AreEqual(EstadoAviso.NoPermitido, r.Estado); Assert.AreEqual(0, almacen.Escrituras.Count);
        }

        [Test] public async Task Avisar_SinSesion_NoPermitido()
        {
            servicio = new ServicioAvisos(cuentas, new AvisosFirestore(almacen), () => ahora);
            Assert.AreEqual(EstadoAviso.NoPermitido, (await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado)).Estado);
            Assert.AreEqual(0, almacen.Escrituras.Count);
        }

        [TestCase("bar", "*")] [TestCase("Bar", "cafe")] [TestCase("bar", null)]
        public async Task Avisar_DatosNoValidos(string lugar, string concepto)
        {
            Iniciar();
            Assert.AreEqual(EstadoAviso.NoValido, (await servicio.Avisar(lugar, concepto, TipoAviso.PrecioCambiado)).Estado);
            Assert.AreEqual(0, almacen.Escrituras.Count);
        }

        [Test] public async Task Avisar_SinConexion_VenceLaEspera_QuedaEnCola()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            Iniciar(esperar: _ => Task.CompletedTask);
            almacen.ResponderLote = () => respuesta.Task;
            int dados = 0; servicio.AvisoDado += _ => dados++;
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado);
            Assert.AreEqual(EstadoAviso.EnCola, r.Estado); Assert.True(r.Dado); Assert.AreEqual(1, dados);
            respuesta.SetResult(Resultado<bool>.Exito(true));
        }

        [Test] public async Task Avisar_SinPermisoDelServidor_Fallo()
        {
            Iniciar();
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            var r = await servicio.Avisar("bar", "cafe", TipoAviso.PrecioCambiado);
            Assert.AreEqual(EstadoAviso.Fallo, r.Estado); Assert.AreEqual(ErroresServidor.SinPermiso, r.Error);
        }

        [Test] public void Servicio_SeEnganchaEnLaCuenta_YSeSuelta()
        {
            Iniciar(); Assert.AreSame(servicio, cuentas.Avisos);
            servicio.Dispose(); Assert.IsNull(cuentas.Avisos);
        }

        // ── Reglas de Firestore: los umbrales y pesos coinciden con ParametrosNegocio ──

        [Test] public void Reglas_UmbralesYPesos_CoincidenConParametrosNegocio()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            var m = Regex.Match(reglas, @"function pesoDeAportes\(aportes\)\s*\{\s*return aportes >= (\d+) \? ([\d.]+) : \(aportes >= (\d+) \? ([\d.]+) : ([\d.]+)\);");
            Assert.True(m.Success, "No se encuentra pesoDeAportes en las reglas.");
            var g = m.Groups;
            Assert.AreEqual(ParametrosNegocio.ReputacionExpertaAportes, int.Parse(g[1].Value));
            Assert.AreEqual(ParametrosNegocio.ReputacionFiableAportes, int.Parse(g[3].Value));
            var cultura = System.Globalization.CultureInfo.InvariantCulture;
            Assert.AreEqual(ParametrosNegocio.ReputacionPesoExperta, double.Parse(g[2].Value, cultura));
            Assert.AreEqual(ParametrosNegocio.ReputacionPesoFiable, double.Parse(g[4].Value, cultura));
            Assert.AreEqual(ParametrosNegocio.ReputacionPesoNueva, double.Parse(g[5].Value, cultura));
            // Y los motivos de las reglas son los del dominio
            foreach (TipoAviso t in Enum.GetValues(typeof(TipoAviso))) StringAssert.Contains("'" + TiposAviso.Texto(t) + "'", reglas);
        }
    }
}
