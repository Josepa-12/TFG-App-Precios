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
    /// <summary>Historia 8.2a: alta de un local nuevo (regla, servicio, lectura de lugares y mezcla en ServicioLugares).</summary>
    public class PruebasAlta
    {
        static readonly Coordenada Sanlucar = new Coordenada(36.78, -6.35);

        class Preferencias : IPreferencias
        {
            public string Leer(string clave) => null;
            public void Guardar(string clave, string valor) { }
            public void Borrar(string clave) { }
        }
        class RepoFalso : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] {
                new Lugar("bar-cachon", "Bar Cachón", "Bar", Plantilla.Hosteleria, Sanlucar) });
        }

        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioLugares lugares;
        ServicioAltas altas;
        Func<int, Task> esperar;

        [SetUp] public void Preparar()
        {
            esperar = Task.Delay;
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            almacen.Escribir("usuarios/a", new Dictionary<string, object> { ["tipo"] = "negocio" }).Wait();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), (t, c) => Task.Delay(t, c), almacen);
            auth.Poner(new UsuarioCuenta("a", null, "pepe@bar.es", correoVerificado: true));
            lugares = new ServicioLugares(new RepoFalso()); lugares.Cargar();
            altas = new ServicioAltas(cuentas, new LugaresFirestore(almacen), lugares, ms => esperar(ms));
            almacen.Escrituras.Clear();
        }
        [TearDown] public void Cerrar() => altas.Dispose();

        // ── ReglaAlta ──
        [Test] public void Regla_ValeUnAltaCorrecto() =>
            Assert.IsEmpty(ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, "Calle Ancha 1", "pepe@bar.es"));

        [TestCase("Ba", ErrorAlta.NombreCorto)]
        [TestCase("  ab  ", ErrorAlta.NombreCorto)]
        public void Regla_NombreCorto(string nombre, ErrorAlta error) =>
            CollectionAssert.AreEqual(new[] { error }, ReglaAlta.Validar(nombre, "Bar", Sanlucar, "", "pepe@bar.es"));

        [Test] public void Regla_NombreLargo() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.NombreLargo }, ReglaAlta.Validar(new string('x', 61), "Bar", Sanlucar, "", "a@b.es"));

        [Test] public void Regla_TipoDesconocido() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.TipoNoValido }, ReglaAlta.Validar("Bar Pepe", "Gasolinera", Sanlucar, "", "a@b.es"));

        [Test] public void Regla_FueraDeZona() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.FueraDeZona }, ReglaAlta.Validar("Bar Pepe", "Bar", new Coordenada(40.41, -3.70), "", "a@b.es"));

        [TestCase("pepe@")] [TestCase("pepe")] [TestCase("pe pe@bar.es")] [TestCase("pepe@bar")] [TestCase("")] [TestCase(null)]
        public void Regla_CorreoMal(string correo) =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.CorreoNoValido }, ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, "", correo));

        [Test] public void Regla_DireccionLarga() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.DireccionLarga }, ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, new string('x', 201), "a@b.es"));

        [Test] public void Regla_TodosLosErroresJuntos() =>
            Assert.AreEqual(4, ReglaAlta.Validar("", "?", new Coordenada(0, 0), "", "x").Count);

        [Test] public void Regla_TiposSon29_YCoincidenConLosDatos()
        {
            Assert.AreEqual(29, Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>().Sum(p => ReglaAlta.Tipos(p).Count));
            var datos = new RepositorioLugaresJson().Cargar();
            Assert.IsTrue(datos.Ok);
            foreach (var l in datos.Valor) Assert.AreEqual(l.Plantilla, ReglaAlta.PlantillaDe(l.Tipo), $"{l.Id} ({l.Tipo})");
            foreach (var p in Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>())
                foreach (var tipo in ReglaAlta.Tipos(p)) Assert.IsTrue(PriceMap.UI.IconosLugar.TieneGlifoPropio(tipo), tipo);
        }

        [Test] public void Regla_Id()
        {
            var id = ReglaAlta.NuevoId();
            Assert.IsTrue(ReglaAlta.EsIdAlta(id), id);
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9-]{1,60}$"));
            Assert.IsFalse(ReglaAlta.EsIdAlta("alta:abc")); Assert.IsFalse(ReglaAlta.EsIdAlta("bar-cachon")); Assert.IsFalse(ReglaAlta.EsIdAlta(null));
            Assert.AreNotEqual(id, ReglaAlta.NuevoId());
        }

        [Test] public void Reglas_IgualQueReglaAlta()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            int inicio = reglas.IndexOf("function plantillaDeTipo", StringComparison.Ordinal);
            int fin = reglas.IndexOf("match /lugares/{lugarId} {", inicio, StringComparison.Ordinal);
            Assert.Greater(inicio, 0); Assert.Greater(fin, inicio);
            var f = reglas.Substring(inicio, fin - inicio);
            foreach (var p in Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>())
                StringAssert.Contains($"plantilla == '{ReglaAlta.Clave(p)}' && tipo in [{string.Join(", ", ReglaAlta.Tipos(p).Select(t => "'" + t + "'"))}]", f);
            var c = System.Globalization.CultureInfo.InvariantCulture;
            StringAssert.Contains($"d.lat >= {ReglaAlta.LatitudMinima.ToString("0.00", c)} && d.lat <= {ReglaAlta.LatitudMaxima.ToString("0.00", c)}", f);
            StringAssert.Contains($"d.lon >= {ReglaAlta.LongitudMinima.ToString("0.00", c)} && d.lon <= {ReglaAlta.LongitudMaxima.ToString("0.00", c)}", f);
            StringAssert.Contains($"d.nombre.trim().size() >= {ReglaAlta.NombreMinimo} && d.nombre.size() <= {ReglaAlta.NombreMaximo}", f);
            StringAssert.Contains($"d.direccion.size() <= {ReglaAlta.DireccionMaxima}", f);
            StringAssert.Contains($"e.size() <= {ReglaAlta.CorreoMaximo}", reglas);
        }

        // ── ServicioAltas ──
        [Test] public async Task Alta_EscribeElLoteYSeVeEnElMapa()
        {
            var r = await altas.Crear("  Bar Pepe ", "Bar", Sanlucar, "Calle Ancha 1", " pepe@bar.es ");
            Assert.AreEqual(EstadoAlta.Creada, r.Estado);
            Assert.IsTrue(ReglaAlta.EsIdAlta(r.Id));
            var l = (await almacen.Leer("lugares/" + r.Id)).Valor.Campos;
            Assert.AreEqual("Bar Pepe", l["nombre"]); Assert.AreEqual("hosteleria", l["plantilla"]); Assert.AreEqual("a", l["dueno"]);
            Assert.IsFalse(l.ContainsKey("email"), "el correo no va en el lugar, que lee cualquier sesión");
            Assert.AreEqual("Calle Ancha 1", l["direccion"]);
            Assert.AreEqual("pepe@bar.es", (await almacen.Leer("usuarios/a/locales/" + r.Id)).Valor.Campos["email"]);
            Assert.AreEqual(r.Id, (await almacen.Leer("usuarios/a")).Valor.Campos["altaId"]);
            Assert.AreEqual("pendiente", (await almacen.Leer("propiedad/" + r.Id)).Valor.Campos["estado"]);
            Assert.IsTrue((await almacen.Leer("usuarios/a/locales/" + r.Id)).Valor.Existe);
            Assert.AreEqual(1L, (await almacen.Leer("usuarios/a")).Valor.Campos["altas"]);
            Assert.AreEqual("a", (await almacen.Leer("propiedad/" + r.Id)).Valor.Campos["uid"]);
            // El mapa: mezclado con el empaquetado, con su tipo y sin precio
            var lugar = lugares.Buscar(r.Id);
            Assert.NotNull(lugar); Assert.AreEqual("Bar", lugar.Tipo); Assert.AreEqual(Plantilla.Hosteleria, lugar.Plantilla); Assert.IsEmpty(lugar.Conceptos);
            Assert.AreEqual(2, lugares.Lugares.Count); Assert.AreEqual(1, lugares.Altas.Count);
            Assert.NotNull(lugares.Buscar("bar-cachon"));
            Assert.IsFalse(lugares.Resumen(r.Id, DateTime.UtcNow).Valor.TienePrecio);
            Assert.AreEqual(r.Id, altas.Mia.Lugar.Id);
        }

        [Test] public async Task Alta_LoteEsUnaSolaLlamadaConCuatroEscrituras()
        {
            await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            Assert.AreEqual(4, almacen.Escrituras.Count);
        }

        [Test] public async Task Invalida_NoEscribe()
        {
            var r = await altas.Crear("Ba", "Bar", Sanlucar, "", "pepe@");
            Assert.AreEqual(EstadoAlta.Invalida, r.Estado);
            CollectionAssert.AreEquivalent(new[] { ErrorAlta.NombreCorto, ErrorAlta.CorreoNoValido }, r.Errores);
            Assert.IsEmpty(almacen.Escrituras);
            r = await altas.Crear("Bar Pepe", "Bar", new Coordenada(40.41, -3.70), "", "pepe@bar.es");
            CollectionAssert.AreEqual(new[] { ErrorAlta.FueraDeZona }, r.Errores);
            Assert.IsEmpty(almacen.Escrituras); Assert.AreEqual(1, lugares.Lugares.Count);
        }

        [Test] public async Task Tope_UnoPorCuenta()
        {
            Assert.AreEqual(EstadoAlta.Creada, (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Estado);
            almacen.Escrituras.Clear();
            Assert.AreEqual(EstadoAlta.TopeAlcanzado, (await altas.Crear("Otro bar", "Bar", Sanlucar, "", "otro@bar.es")).Estado);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test] public async Task Tope_DosLlamadasASeguidasSoloEscribeUna()
        {
            almacen.ResponderLote = async () => { await Task.Delay(30); return Resultado<bool>.Exito(true); };
            var a = altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            var b = altas.Crear("Otro bar", "Bar", Sanlucar, "", "otro@bar.es");
            Assert.AreEqual(EstadoAlta.TopeAlcanzado, (await b).Estado); Assert.AreEqual(EstadoAlta.Creada, (await a).Estado);
        }

        [Test] public async Task LasReglasNiegan_SePareceAlTope()
        {
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(EstadoAlta.TopeAlcanzado, (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Estado);
            Assert.AreEqual(1, lugares.Lugares.Count);
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.CuotaAgotada));
            var r = await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            Assert.AreEqual(EstadoAlta.Fallo, r.Estado); Assert.AreEqual(ErroresServidor.CuotaAgotada, r.Error);
        }

        [TestCase(true)] [TestCase(false)] public async Task NoPermitido(bool cliente)
        {
            if (cliente)
            {
                await almacen.Escribir("usuarios/c", new Dictionary<string, object> { ["tipo"] = "cliente" });
                auth.Poner(new UsuarioCuenta("c", null, "c@x.es"));
            }
            else auth.Salir();
            almacen.Escrituras.Clear();
            Assert.AreEqual(EstadoAlta.NoPermitido, (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Estado);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test] public async Task SinConexion_QuedaEnColaYAvisaSiLaRechazanDespues()
        {
            var lote = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderLote = () => lote.Task;
            esperar = _ => Task.CompletedTask; // sin esperar 8 s de verdad
            string rechazo = null; altas.Rechazada += e => rechazo = e;
            var r = await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            Assert.AreEqual(EstadoAlta.EnCola, r.Estado); Assert.IsTrue(ReglaAlta.EsIdAlta(r.Id));
            // Mientras está en cola cuenta como alta hecha (no se puede duplicar)
            Assert.IsTrue(altas.YaDioDeAlta);
            Assert.AreEqual(EstadoAlta.TopeAlcanzado, (await altas.Crear("Otro bar", "Bar", Sanlucar, "", "otro@bar.es")).Estado);
            lote.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            await Task.Delay(50);
            Assert.AreEqual(ErroresServidor.SinPermiso, rechazo);
            Assert.IsFalse(altas.YaDioDeAlta);
        }

        [Test] public async Task OtrosLosVen_YSoloSeLeenDocumentosBuenos()
        {
            await almacen.Escribir("lugares/" + ReglaAlta.NuevoId(), Doc("Bar de otro", "Bar", "hosteleria", 36.77, -6.34, "b"));
            await almacen.Escribir("lugares/" + ReglaAlta.NuevoId(), Doc("Mal", "Bar", "ocio", 36.77, -6.34, "b"));          // tipo y plantilla no casan
            await almacen.Escribir("lugares/" + ReglaAlta.NuevoId(), Doc("Madrid", "Bar", "hosteleria", 40.4, -3.7, "b"));    // fuera de zona
            await almacen.Escribir("lugares/bar-cachon", Doc("Intruso", "Bar", "hosteleria", 36.77, -6.34, "b"));             // id que no es de alta
            await almacen.Escribir("lugares/" + ReglaAlta.NuevoId(), new Dictionary<string, object> { ["nombre"] = "Sin campos" });
            Assert.AreEqual(1, altas.Todas.Count); Assert.AreEqual("b", altas.Todas[0].Dueno);
            Assert.AreEqual("Bar de otro", lugares.Altas[0].Nombre); Assert.AreEqual(2, lugares.Lugares.Count);
            Assert.AreEqual("Bar Cachón", lugares.Buscar("bar-cachon").Nombre);
            Assert.IsFalse(altas.YaDioDeAlta); // el de otro no cuenta
        }

        [Test] public async Task CerrarSesion_QuitaLosAltasDelMapa()
        {
            await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            Assert.AreEqual(2, lugares.Lugares.Count);
            auth.Salir();
            Assert.AreEqual(1, lugares.Lugares.Count); Assert.IsEmpty(altas.Todas);
        }

        static Dictionary<string, object> Doc(string nombre, string tipo, string plantilla, double lat, double lon, string dueno) =>
            new Dictionary<string, object> { ["nombre"] = nombre, ["tipo"] = tipo, ["plantilla"] = plantilla, ["lat"] = lat, ["lon"] = lon,
                ["direccion"] = "", ["dueno"] = dueno, ["creado"] = HoraServidor.Ahora };

        // ── Borrar con la cuenta ──
        [Test] public void Borrado_ElLocalVaDespuesDelUsuario() => CollectionAssert.AreEqual(new[] {
            "usuarios/a", "lugares/alta-x" }, ServicioCuentas.DocumentosDe("a", altas: new[] { "lugares/alta-x" }));

        [Test] public async Task BorrarCuenta_BorraElLocalDadoDeAlta()
        {
            var id = (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Id;
            CollectionAssert.AreEqual(new[] { "lugares/" + id }, altas.Documentos);
            await cuentas.BorrarCuenta("clave");
            Assert.IsNull(cuentas.ErrorBorrado); Assert.IsNull(auth.Usuario);
            Assert.IsFalse((await almacen.Leer("lugares/" + id)).Valor.Existe);
            Assert.AreEqual(0, lugares.Altas.Count);
        }

        [Test] public async Task BorrarCuenta_SiFallaElBorradoDelLocal_RestauraElPerfil()
        {
            var id = (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Id;
            almacen.ResponderBorrar = ruta => Task.FromResult(ruta == "lugares/" + id ? Resultado<bool>.Fallo(ErroresServidor.SinConexion) : Resultado<bool>.Exito(true));
            await cuentas.BorrarCuenta("clave");
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.AreEqual("negocio", (await almacen.Leer("usuarios/a")).Valor.Campos["tipo"]);
            Assert.IsNotNull(auth.Usuario);
        }

        // ── Sesión y lectura ──
        class AltasFalsas : IAltas
        {
            public Task<Resultado<bool>> Respuesta = Task.FromResult(Resultado<bool>.Exito(true));
            public int Escuchas;
            public Action<Resultado<IReadOnlyList<LugarAlta>>> Aviso;
            public bool FallarEscuchaDeEntrada, Lanzar;
            public Task<Resultado<bool>> Crear(string uid, LugarAlta alta, string correo) => Respuesta;
            public IDisposable Escuchar(Action<Resultado<IReadOnlyList<LugarAlta>>> alCambiar)
            {
                Escuchas++; Aviso = alCambiar;
                if (Lanzar && Escuchas == 1) throw new InvalidOperationException("sin lectura");
                if (FallarEscuchaDeEntrada && Escuchas == 1) alCambiar(Resultado<IReadOnlyList<LugarAlta>>.Fallo(ErroresServidor.SinConexion));
                else alCambiar(Resultado<IReadOnlyList<LugarAlta>>.Exito(Array.Empty<LugarAlta>()));
                return null;
            }
        }

        ServicioAltas Con(AltasFalsas falsas)
        {
            altas.Dispose();
            return altas = new ServicioAltas(cuentas, falsas, lugares, ms => esperar(ms));
        }

        [TestCase(false)] [TestCase(true)] public async Task Lectura_FallaYSeReintentaALos10s(bool lanza)
        {
            var reintento = new TaskCompletionSource<bool>(); var esperas = new List<int>();
            esperar = ms => { esperas.Add(ms); return ms == ServicioAltas.ReintentoSegundos * 1000 ? reintento.Task : Task.Delay(ms); };
            var falsas = new AltasFalsas { FallarEscuchaDeEntrada = !lanza, Lanzar = lanza };
            Con(falsas);
            Assert.AreEqual(1, falsas.Escuchas); CollectionAssert.Contains(esperas, 10000);
            Assert.IsFalse((await altas.EsperarLectura()).Ok);
            reintento.SetResult(true); await Task.Delay(30);
            Assert.AreEqual(2, falsas.Escuchas);
            Assert.IsTrue((await altas.EsperarLectura()).Ok, "la lectura nueva sustituye a la fallida");
        }

        [Test] public async Task Lectura_SinBucleSiSeCerro()
        {
            var reintento = new TaskCompletionSource<bool>();
            esperar = ms => ms == 10000 ? reintento.Task : Task.Delay(ms);
            var falsas = new AltasFalsas { FallarEscuchaDeEntrada = true };
            Con(falsas); altas.Dispose();
            reintento.SetResult(true); await Task.Delay(30);
            Assert.AreEqual(1, falsas.Escuchas);
        }

        [Test] public async Task Sesion_CambiaMientrasSeEnvia_NoSeAtribuyeALaOtra()
        {
            var lote = new TaskCompletionSource<Resultado<bool>>();
            var falsas = new AltasFalsas { Respuesta = lote.Task };
            Con(falsas);
            await almacen.Escribir("usuarios/b", new Dictionary<string, object> { ["tipo"] = "negocio" });
            var primera = altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es");
            auth.Poner(new UsuarioCuenta("b", null, "b@x.es"));
            lote.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(EstadoAlta.NoPermitido, (await primera).Estado, "no es el TopeAlcanzado de la cuenta que mira ahora");
            Assert.IsFalse(altas.YaDioDeAlta, "la cuenta nueva no hereda el alta de la anterior");
        }

        [Test] public async Task Sesion_AltaEnColaDeUnaNoBloqueaALaOtraNiLeAvisa()
        {
            var lote = new TaskCompletionSource<Resultado<bool>>();
            Con(new AltasFalsas { Respuesta = lote.Task });
            esperar = _ => Task.CompletedTask;
            string rechazo = null; altas.Rechazada += e => rechazo = e;
            await almacen.Escribir("usuarios/b", new Dictionary<string, object> { ["tipo"] = "negocio" });
            Assert.AreEqual(EstadoAlta.EnCola, (await altas.Crear("Bar Pepe", "Bar", Sanlucar, "", "pepe@bar.es")).Estado);
            auth.Poner(new UsuarioCuenta("b", null, "b@x.es"));
            Assert.IsFalse(altas.YaDioDeAlta);
            lote.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Delay(30);
            Assert.IsNull(rechazo, "el rechazo es de la sesión anterior");
        }

        // ── ServicioLugares ──
        [Test] public void Lugares_BaseGanaSiSeRepiteElId_YAvisaSoloSiCambia()
        {
            int avisos = 0; lugares.AltasCambiadas += () => avisos++;
            var propio = new Lugar("alta-aaaaaaaaaaaaaaaaaaaa", "Nuevo", "Bar", Plantilla.Hosteleria, Sanlucar);
            var repetido = new Lugar("bar-cachon", "Falso", "Bar", Plantilla.Hosteleria, Sanlucar);
            lugares.PonerAltas(new[] { propio, repetido });
            Assert.AreEqual(1, avisos); Assert.AreEqual(2, lugares.Lugares.Count); Assert.AreEqual(1, lugares.Altas.Count);
            Assert.AreEqual("Bar Cachón", lugares.Buscar("bar-cachon").Nombre);
            lugares.PonerAltas(new[] { propio, repetido }); Assert.AreEqual(1, avisos);
            lugares.PonerAltas(null); Assert.AreEqual(2, avisos); Assert.AreEqual(1, lugares.Lugares.Count); Assert.IsNull(lugares.Buscar(propio.Id));
        }

        [Test] public void Lugares_RecargarConservaLosAltas()
        {
            lugares.PonerAltas(new[] { new Lugar("alta-aaaaaaaaaaaaaaaaaaaa", "Nuevo", "Bar", Plantilla.Hosteleria, Sanlucar) });
            lugares.Cargar();
            Assert.AreEqual(2, lugares.Lugares.Count);
        }
    }
}
