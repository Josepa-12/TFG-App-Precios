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
    public class PruebasSitios
    {
        static readonly Coordenada Centro = new Coordenada(36.78, -6.35);
        class Preferencias : IPreferencias { public string Leer(string c) => null; public void Guardar(string c, string v) {} public void Borrar(string c) {} }
        class Repo : IRepositorioLugares { public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(Array.Empty<Lugar>()); }
        AlmacenEnMemoria almacen; CuentasFalsas auth; ServicioCuentas cuentas; ServicioLugares lugares; ServicioSitios servicio;
        DateTime ahora;
        [SetUp] public void Preparar()
        {
            ahora = DateTime.UtcNow;
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            almacen.Escribir("usuarios/a", new Dictionary<string, object> { ["tipo"] = "cliente", ["aportes"] = 2 }).Wait();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), (t,c) => Task.Delay(t,c), almacen);
            auth.Poner(new UsuarioCuenta("a", null, "a@b.es"));
            lugares = new ServicioLugares(new Repo()); lugares.Cargar();
            servicio = new ServicioSitios(cuentas, new SitiosFirestore(almacen), lugares, () => ahora, ms => Task.CompletedTask);
            almacen.Escrituras.Clear();
        }
        [TearDown] public void Cerrar() => servicio.Dispose();
        [TestCase(false,0,0,EstadoSitio.SinConfirmar)]
        [TestCase(true,0,0,EstadoSitio.Confirmado)]
        [TestCase(false,2,0,EstadoSitio.Confirmado)]
        [TestCase(false,0,3,EstadoSitio.Oculto)]
        [TestCase(false,3,3,EstadoSitio.Confirmado)]
        [TestCase(true,2,3,EstadoSitio.Oculto)]
        [TestCase(true,0,3,EstadoSitio.Oculto)]
        [TestCase(true,3,3,EstadoSitio.Confirmado)]
        public void Estado(bool confirmado, int si, int no, EstadoSitio esperado) => Assert.AreEqual(esperado, ReglaSitio.Estado(confirmado,si,no));
        [Test] public void Parecidos_NormalizaDistanciaYErratas()
        {
            var lista = new[] { new Lugar("a", "BAR PEPE", "Bar", Plantilla.Hosteleria, Centro),
                new Lugar("b", "Bar Pepo", "Bar", Plantilla.Hosteleria, new Coordenada(36.7801,-6.35)),
                new Lugar("c", "Bar Pepe", "Bar", Plantilla.Hosteleria, new Coordenada(36.79,-6.35)),
                new Lugar("d", "Restaurante Manolo", "Bar", Plantilla.Hosteleria, Centro) };
            CollectionAssert.AreEqual(new[]{"a","b"},ReglaSitio.Parecidos("Bar Pépé",Centro,lista).Select(l=>l.Id));
            Assert.IsEmpty(ReglaSitio.Parecidos("",Centro,lista));
        }
        [Test] public async Task Nueva_CreaSinDuenoYConCuatroDocumentos()
        {
            var r = await servicio.Crear("Bar Pepe","Bar",Centro,"");
            Assert.AreEqual(ResultadoCrearSitio.Creado,r.Estado); Assert.AreEqual(4,almacen.Escrituras.Count);
            var d=(await almacen.Leer("lugares/"+r.Id)).Valor.Campos;
            Assert.AreEqual(10,d.Count); Assert.IsFalse(d.ContainsKey("dueno")); Assert.IsFalse(d.ContainsKey("email"));
            Assert.AreEqual(EstadoSitio.SinConfirmar,servicio.Estado(r.Id)); Assert.IsTrue(lugares.SinConfirmar(r.Id));
            Assert.AreEqual(4,servicio.RestantesHoy);
        }
        [Test] public async Task Fiable_ConfirmadoSinPremio()
        {
            await almacen.Escribir("usuarios/a",new Dictionary<string,object>{["aportes"]=5});
            var r=await servicio.Crear("Bar Pepe","Bar",Centro,"");
            Assert.AreEqual(EstadoSitio.Confirmado,servicio.Estado(r.Id));
            Assert.IsFalse((await almacen.Leer("usuarios/a")).Valor.Campos.ContainsKey("monedas"));
        }
        [Test] public async Task Topes_YCambioDeDiaUTC()
        {
            for(int i=0;i<5;i++) Assert.AreEqual(ResultadoCrearSitio.Creado,(await servicio.Crear("Bar Pepe","Bar",Centro,"")).Estado);
            Assert.AreEqual(ResultadoCrearSitio.TopeDiario,(await servicio.Crear("Bar Pepe","Bar",Centro,"")).Estado);
            ahora=ahora.AddDays(1); Assert.AreEqual(5,servicio.RestantesHoy);
            await almacen.Escribir("usuarios/a",new Dictionary<string,object>{["sitios"]=50});
            Assert.AreEqual(ResultadoCrearSitio.TopeTotal,(await servicio.Crear("Bar Pepe","Bar",Centro,"")).Estado);
        }
        [Test] public async Task FueraDeZonaNoEscribe()
        { Assert.AreEqual(ResultadoCrearSitio.FueraDeZona,(await servicio.Crear("Bar Pepe","Bar",new Coordenada(40,-3),"")).Estado); Assert.IsEmpty(almacen.Escrituras); }
        [Test] public async Task OcultoSaleDelMapaYBusqueda()
        {
            var r=await servicio.Crear("Bar Pepe","Bar",Centro,"");
            await almacen.Escribir("lugares/"+r.Id,new Dictionary<string,object>{["no"]=3});
            Assert.AreEqual(EstadoSitio.Oculto,servicio.Estado(r.Id)); Assert.IsNull(lugares.Buscar(r.Id)); Assert.IsEmpty(lugares.Lugares);
        }
        [Test] public async Task DosSi_PremioPioneroUnaVez()
        {
            var r=await servicio.Crear("Bar Pepe","Bar",Centro,"");
            await almacen.Escribir("lugares/"+r.Id,new Dictionary<string,object>{["si"]=2});
            var premio=ReglaRecompensa.Pionero();
            Assert.AreEqual(premio.Monedas,(await almacen.Leer("usuarios/a")).Valor.Campos["monedas"]);
            await almacen.Escribir("lugares/"+r.Id,new Dictionary<string,object>{["si"]=3});
            Assert.AreEqual(premio.Xp,(await almacen.Leer("usuarios/a")).Valor.Campos["xp"]);
        }
        [Test] public async Task NoVotaPropio_YPrivadosParaBorrar()
        {
            var r=await servicio.Crear("Bar Pepe","Bar",Centro,""); Assert.IsFalse((await servicio.Votar(r.Id,true)).Ok);
            var docs=ServicioCuentas.DocumentosDe("a",sitios:servicio.Documentos);
            Assert.IsFalse(docs.Any(d=>d.StartsWith("lugares/"))); Assert.AreEqual(3,docs.Count);
            Assert.AreEqual("usuarios/a",docs[0]);
        }
        [Test] public async Task Cola_RechazoTardio()
        {
            var pendiente=new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote=()=>pendiente.Task;
            string error=null; servicio.Rechazada+=e=>error=e;
            Assert.AreEqual(ResultadoCrearSitio.EnCola,(await servicio.Crear("Bar Pepe","Bar",Centro,"")).Estado);
            pendiente.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            Assert.AreEqual(ErroresServidor.SinPermiso,error);
        }
        [Test] public async Task VotoAjeno_LoteAnonimoYUnico()
        {
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            await almacen.Escribir("usuarios/b", new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(new UsuarioCuenta("b", null, "b@b.es"));
            almacen.Escrituras.Clear();
            Assert.IsTrue((await servicio.Votar(r.Id, true)).Ok);
            Assert.AreEqual(3, almacen.Escrituras.Count);
            Assert.AreEqual(2, almacen.Escrituras[0].campos.Count);
            Assert.IsTrue(almacen.Escrituras[0].campos.ContainsKey("voto"));
            Assert.IsFalse((await servicio.Votar(r.Id, false)).Ok);
        }
        [Test] public async Task RechazoDeOtraSesionNoAvisa()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => pendiente.Task;
            int rechazos = 0; servicio.Rechazada += _ => rechazos++;
            await servicio.Crear("Bar Pepe", "Bar", Centro, ""); auth.Poner(null);
            pendiente.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            Assert.AreEqual(0, rechazos); Assert.IsEmpty(servicio.Todos);
        }
        [Test] public async Task CambioDeEstadoAvisaAunqueLugarNoCambie()
        {
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            int avisos = 0; lugares.AltasCambiadas += () => avisos++;
            await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["si"] = 2 });
            Assert.Greater(avisos, 0); Assert.IsFalse(lugares.SinConfirmar(r.Id));
        }
        // ── Revisión del cambio 6 ──
        sealed class Nada : IDisposable { public void Dispose() {} }
        /// <summary>El adaptador real con fallos a demanda: la lectura de sitios y el premio.</summary>
        sealed class SitiosControlado : ISitios
        {
            readonly ISitios real;
            public int FallosEscuchar, FallosPremiar, Escuchas, Premios;
            public string ErrorPremiar = ErroresServidor.Desconocido;
            public Action<Resultado<IReadOnlyList<Sitio>>> Aviso;
            public SitiosControlado(ISitios real) { this.real = real; }
            public Task<Resultado<bool>> Crear(string uid, Sitio sitio, string dia) => real.Crear(uid, sitio, dia);
            public Task<Resultado<bool>> Votar(string uid, string lugarId, bool existe) => real.Votar(uid, lugarId, existe);
            public Task<Resultado<bool>> Premiar(string uid, string lugarId)
            {
                Premios++;
                if (FallosPremiar > 0) { FallosPremiar--; return Task.FromResult(Resultado<bool>.Fallo(ErrorPremiar)); }
                return real.Premiar(uid, lugarId);
            }
            public IDisposable Escuchar(Action<Resultado<IReadOnlyList<Sitio>>> alCambiar)
            {
                Escuchas++; Aviso = alCambiar;
                if (FallosEscuchar > 0) { FallosEscuchar--; alCambiar(Resultado<IReadOnlyList<Sitio>>.Fallo(ErroresServidor.SinConexion)); return new Nada(); }
                return real.Escuchar(alCambiar);
            }
        }
        readonly List<TaskCompletionSource<bool>> esperas = new List<TaskCompletionSource<bool>>();
        Task Esperar(int ms) { var t = new TaskCompletionSource<bool>(); esperas.Add(t); return t.Task; }
        /// <summary>Deja pasar la espera de reintento que haya puesta (una tanda).</summary>
        void Liberar() { var lista = esperas.ToArray(); esperas.Clear(); foreach (var t in lista) t.TrySetResult(true); }
        SitiosControlado Controlar()
        {
            servicio.Dispose(); esperas.Clear();
            var c = new SitiosControlado(new SitiosFirestore(almacen));
            c.FallosEscuchar = 0;
            return c;
        }
        ServicioSitios Abrir(ISitios s) { servicio = new ServicioSitios(cuentas, s, lugares, () => ahora, Esperar); return servicio; }

        [Test] public void Parecidos_NombreCortoSoloSiEsIgual()
        {
            var lista = new[] { new Lugar("a", "Bar Pepe", "Bar", Plantilla.Hosteleria, Centro), new Lugar("b", "Bar", "Bar", Plantilla.Hosteleria, Centro) };
            CollectionAssert.AreEqual(new[] { "b" }, ReglaSitio.Parecidos("Bar", Centro, lista).Select(l => l.Id));
            CollectionAssert.AreEqual(new[] { "a" }, ReglaSitio.Parecidos("Bar Pepe", Centro, lista).Select(l => l.Id));
        }
        [Test] public void Parecidos_DistanciaDeEdicionSoloDeCincoLetras()
        {
            var lista = new[] { new Lugar("a", "Pepe", "Bar", Plantilla.Hosteleria, Centro), new Lugar("b", "Manolo", "Bar", Plantilla.Hosteleria, Centro) };
            Assert.IsEmpty(ReglaSitio.Parecidos("Pepa", Centro, lista));    // 4 letras: una errata ya no vale
            Assert.IsEmpty(ReglaSitio.Parecidos("Man", Centro, lista));     // contenido en «manolo» pero de 3 letras: solo igualdad
            CollectionAssert.AreEqual(new[] { "b" }, ReglaSitio.Parecidos("Manola", Centro, lista).Select(l => l.Id));
        }
        [Test] public void PremioPionero_IgualQueLasReglas()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            var premio = ReglaRecompensa.Pionero();
            StringAssert.Contains($"despues.monedas == antes.get('monedas', 0) + {premio.Monedas} && despues.xp == antes.get('xp', 0) + {premio.Xp}", reglas);
        }
        [Test] public async Task Lectura_FallaUnaVez_ReintentaConLaEsperaInyectada()
        {
            var c = Controlar(); c.FallosEscuchar = 1; Abrir(c);
            Assert.IsFalse((await servicio.EsperarLectura()).Ok);
            Assert.AreEqual(1, c.Escuchas); Assert.AreEqual(1, esperas.Count, "El reintento usa la espera inyectada, no un retardo real.");
            Liberar();
            Assert.AreEqual(2, c.Escuchas);
            Assert.IsTrue((await servicio.EsperarLectura()).Ok); Assert.IsTrue(servicio.Puede);
        }
        [Test] public async Task Lectura_FallaDespuesDeEstarCompleta_SeReabre()
        {
            var c = Controlar(); Abrir(c);
            Assert.IsTrue((await servicio.EsperarLectura()).Ok);
            c.Aviso(Resultado<IReadOnlyList<Sitio>>.Fallo(ErroresServidor.SinConexion));
            var r = await servicio.EsperarLectura();
            Assert.IsFalse(r.Ok); Assert.AreEqual(ErroresServidor.SinConexion, r.Error);
        }
        [Test] public async Task Premio_FallaYSeReintentaSinDuplicarse()
        {
            var c = Controlar(); Abrir(c);
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            c.FallosPremiar = 2;
            await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["si"] = 2 });
            Assert.AreEqual(1, c.Premios); Assert.IsFalse((await almacen.Leer("usuarios/a")).Valor.Campos.ContainsKey("monedas"));
            Liberar(); Assert.AreEqual(2, c.Premios);
            Liberar(); Assert.AreEqual(3, c.Premios);
            var premio = ReglaRecompensa.Pionero();
            Assert.AreEqual(premio.Monedas, (await almacen.Leer("usuarios/a")).Valor.Campos["monedas"]);
            Liberar(); await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["si"] = 3 });
            Assert.AreEqual(3, c.Premios, "Con la marca puesta no se cobra otra vez.");
        }
        [Test] public async Task Premio_FalloPermanente_TresIntentosYSeDetiene()
        {
            var c = Controlar(); Abrir(c);
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            c.FallosPremiar = 100;
            await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["si"] = 2 });
            for (int i = 0; i < 6; i++) Liberar();
            Assert.AreEqual(3, c.Premios);
        }
        [Test] public async Task Premio_SinPermiso_NoSeReintenta()
        {
            var c = Controlar(); Abrir(c);
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            c.FallosPremiar = 100; c.ErrorPremiar = ErroresServidor.SinPermiso;
            await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["si"] = 2 });
            for (int i = 0; i < 3; i++) Liberar();
            Assert.AreEqual(1, c.Premios);
        }
        [Test] public async Task Votar_SitioOculto_NoEscribe()
        {
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            await almacen.Escribir("usuarios/b", new Dictionary<string, object> { ["tipo"] = "cliente" });
            auth.Poner(new UsuarioCuenta("b", null, "b@b.es"));
            await almacen.Escribir("lugares/" + r.Id, new Dictionary<string, object> { ["no"] = 3 });
            Assert.AreEqual(EstadoSitio.Oculto, servicio.Estado(r.Id));
            almacen.Escrituras.Clear();
            Assert.IsFalse((await servicio.Votar(r.Id, true)).Ok);
            Assert.IsEmpty(almacen.Escrituras);
        }
        [Test] public async Task BorrarCuenta_BorraSitiosDiaYVotosDespuesDelUsuario()
        {
            var r = await servicio.Crear("Bar Pepe", "Bar", Centro, "");
            var otro = "alta-" + new string('q', 20);
            almacen.Poner("usuarios/a/votos/" + otro, new Dictionary<string, object> { ["voto"] = "si", ["votoId"] = new string('v', 20) });
            var dia = ahora.ToUniversalTime().ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
            await cuentas.BorrarCuenta("clave");
            Assert.IsNull(cuentas.ErrorBorrado);
            var borrados = almacen.Borrados;
            int usuario = borrados.IndexOf("usuarios/a");
            Assert.GreaterOrEqual(usuario, 0);
            foreach (var ruta in new[] { "usuarios/a/sitios/" + r.Id, "usuarios/a/sitiosDia/" + dia, "usuarios/a/votos/" + otro })
            {
                int i = borrados.IndexOf(ruta);
                Assert.Greater(i, usuario, ruta + " se borra después de usuarios/a");
            }
            Assert.IsFalse(borrados.Any(b => b.StartsWith("lugares/")));
        }
        [Test] public async Task BorrarCuenta_LecturaDeSitiosFalla_NoBorraNada()
        {
            var c = Controlar(); c.FallosEscuchar = 1; Abrir(c);
            await cuentas.BorrarCuenta("clave");
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.IsFalse(cuentas.Borrando); Assert.IsEmpty(almacen.Borrados);
        }
        [Test] public void ConstantesDeSitios()
        {
            Assert.AreEqual(5, ParametrosNegocio.SitiosPorDia); Assert.AreEqual(50, ParametrosNegocio.SitiosTotal);
            Assert.AreEqual(2, ParametrosNegocio.SitiosSiConfirmar); Assert.AreEqual(3, ParametrosNegocio.SitiosNoOcultar);
            Assert.AreEqual(50, ParametrosNegocio.SitiosDistanciaDuplicado); Assert.AreEqual(2, ParametrosNegocio.SitiosDistanciaNombre);
        }
        [Test] public async Task CerrarSesionLimpiaSitios()
        { await servicio.Crear("Bar Pepe","Bar",Centro,""); auth.Poner(null); Assert.IsEmpty(lugares.Lugares); Assert.IsFalse(servicio.Puede); }
    }
}
