using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;
namespace PriceMap.Tests.EditMode
{
    public class PruebasNegocio
    {
        class Preferencias : IPreferencias
        {
            public string Leer(string clave) => null;
            public void Guardar(string clave, string valor) { }
            public void Borrar(string clave) { }
        }
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioNegocio negocio;
        [SetUp] public void Preparar()
        {
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            almacen.Escribir("usuarios/a", new Dictionary<string, object> { ["tipo"] = "negocio" }).Wait();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), Task.Delay, almacen);
            auth.Poner(new UsuarioCuenta("a", null, "Info@X.es", correoVerificado: true));
            negocio = new ServicioNegocio(cuentas, new NegocioFirestore(almacen));
            almacen.Escribir("contactosLugares/bar", new Dictionary<string, object> { ["email"] = "info@x.es" }).Wait();
            almacen.Escrituras.Clear();
        }
        [TearDown] public void Cerrar() => negocio.Dispose();
        [Test] public async Task Coincide_LoteYEspejo()
        {
            Assert.AreEqual(EstadoReclamo.Verificada, (await negocio.Reclamar("bar")).Estado);
            Assert.AreEqual(2, almacen.Escrituras.Count);
            CollectionAssert.AreEqual(new[] { "bar" }, negocio.Locales);
            var propiedad = await negocio.De("bar"); Assert.IsTrue(negocio.Mia(propiedad.Valor));
            Assert.AreEqual("verificada", (await almacen.Leer("propiedad/bar")).Valor.Campos["estado"]);
            Assert.AreEqual((await almacen.Leer("propiedad/bar")).Valor.Campos["creado"], (await almacen.Leer("usuarios/a/locales/bar")).Valor.Campos["creado"]);
        }
        [TestCase("otro@x.es", true, MotivoReclamo.CorreoNoCoincide)]
        [TestCase("info@x.es", false, MotivoReclamo.CorreoSinVerificar)]
        public async Task Pendiente(string correo, bool verificado, MotivoReclamo motivo)
        {
            auth.Poner(new UsuarioCuenta("a", null, correo, correoVerificado: verificado));
            var r = await negocio.Reclamar("bar");
            Assert.AreEqual(EstadoReclamo.Pendiente, r.Estado); Assert.AreEqual(motivo, r.Motivo);
            if (motivo == MotivoReclamo.CorreoNoCoincide) Assert.AreEqual("i***@x.es", r.ContactoEnmascarado);
            Assert.IsFalse(negocio.Mia((await negocio.De("bar")).Valor));
        }
        [Test] public async Task SinContacto() => Assert.AreEqual(MotivoReclamo.SinContacto, (await negocio.Reclamar("otro")).Motivo);
        [Test] public async Task Ajena_NoEscribe()
        {
            await almacen.Escribir("propiedad/bar", new Dictionary<string, object> { ["uid"] = "otro", ["estado"] = "pendiente" });
            almacen.Escrituras.Clear();
            Assert.AreEqual(EstadoReclamo.YaReclamado, (await negocio.Reclamar("bar")).Estado); Assert.IsEmpty(almacen.Escrituras);
        }
        [TestCase(true)] [TestCase(false)] public async Task NoPermitido(bool cliente)
        {
            if (cliente)
            {
                await almacen.Escribir("usuarios/cliente", new Dictionary<string, object> { ["tipo"] = "cliente" });
                auth.Poner(new UsuarioCuenta("cliente", null, "info@x.es", correoVerificado: true));
            }
            else auth.Salir();
            Assert.AreEqual(EstadoReclamo.NoPermitido, (await negocio.Reclamar("bar")).Estado); Assert.IsEmpty(negocio.Locales);
        }
        [Test] public async Task Promover_ConservaFechaYEspejo()
        {
            auth.Poner(new UsuarioCuenta("a", null, "info@x.es")); await negocio.Reclamar("bar");
            var creado = (await almacen.Leer("propiedad/bar")).Valor.Campos["creado"];
            Assert.AreEqual(MotivoReclamo.CorreoSinVerificar, (await negocio.Promover("bar")).Motivo);
            auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, u.Correo, correoVerificado: true);
            await auth.Recargar(CancellationToken.None);
            Assert.AreEqual(EstadoReclamo.Verificada, (await negocio.Promover("bar")).Estado);
            Assert.AreEqual(creado, (await almacen.Leer("propiedad/bar")).Valor.Campos["creado"]);
            var cantidad = almacen.Escrituras.Count;
            Assert.AreEqual(EstadoReclamo.Verificada, (await negocio.Reclamar("bar")).Estado);
            Assert.AreEqual(cantidad, almacen.Escrituras.Count);
        }
        [TestCase(false)] [TestCase(true)] public async Task SinConexion_NoEscribe(bool cache)
        {
            almacen.ResponderDocumentoServidor = _ => cache ? Resultado<Documento>.Exito(new Documento(false, null, true)) : Resultado<Documento>.Fallo(ErroresServidor.SinConexion);
            var r = await negocio.Reclamar("bar"); Assert.AreEqual(EstadoReclamo.Fallo, r.Estado); Assert.AreEqual(ErroresServidor.SinConexion, r.Error); Assert.IsEmpty(almacen.Escrituras);
        }
        [Test] public async Task LoteFallido_NoDejaPropiedadNiEspejo()
        {
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            Assert.AreEqual(EstadoReclamo.Fallo, (await negocio.Reclamar("bar")).Estado);
            Assert.IsFalse((await almacen.Leer("propiedad/bar")).Valor.Existe); Assert.IsEmpty(negocio.Locales);
        }
        [Test] public async Task CambioSesionDuranteLectura_NoEscribe()
        {
            almacen.ResponderDocumentoServidor = _ => { auth.Salir(); return Resultado<Documento>.Exito(new Documento(false, null, false)); };
            Assert.AreEqual(EstadoReclamo.NoPermitido, (await negocio.Reclamar("bar")).Estado); Assert.IsEmpty(almacen.Escrituras);
        }
        [Test] public async Task Borrando_NoReclama()
        {
            var confirmar = new TaskCompletionSource<Resultado<bool>>(); auth.ResponderConfirmar = (_, __) => confirmar.Task;
            var borrado = cuentas.BorrarCuenta("clave");
            Assert.AreEqual(EstadoReclamo.NoPermitido, (await negocio.Reclamar("bar")).Estado);
            confirmar.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); await borrado;
        }
        [Test] public async Task BorrarCuenta_DosLocales()
        {
            await negocio.Reclamar("bar"); await negocio.Reclamar("otro");
            await cuentas.BorrarCuenta("clave"); Assert.IsNull(cuentas.ErrorBorrado); Assert.IsNull(auth.Usuario);
            foreach (var ruta in ServicioCuentas.DocumentosDe("a", locales: new[] { "bar", "otro" })) Assert.IsFalse((await almacen.Leer(ruta)).Valor.Existe, ruta);
        }
        [Test] public async Task FalloBorrarAuth_RestauraPerfil()
        {
            await negocio.Reclamar("bar");
            auth.ResponderBorrar = _ => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.SinConexion));
            await cuentas.BorrarCuenta("clave");
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.AreEqual("negocio", (await almacen.Leer("usuarios/a")).Valor.Campos["tipo"]);
        }
        class LecturaDemorada : INegocio
        {
            public Action<Resultado<IReadOnlyList<string>>> Responder;
            public Task<Resultado<Propiedad>> De(string id) => throw new NotSupportedException();
            public Task<Resultado<string>> Contacto(string id) => throw new NotSupportedException();
            public Task<Resultado<bool>> Crear(string uid, string id, EstadoPropiedad estado) => throw new NotSupportedException();
            public Task<Resultado<bool>> Promover(string id) => throw new NotSupportedException();
            public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<string>>> alCambiar) { Responder = alCambiar; return null; }
        }
        [Test] public async Task BorrarEsperaLectura_YNoBorraSiFalla()
        {
            negocio.Dispose(); var puerto = new LecturaDemorada(); negocio = new ServicioNegocio(cuentas, puerto);
            var borrado = cuentas.BorrarCuenta("clave"); Assert.IsFalse(borrado.IsCompleted);
            puerto.Responder(Resultado<IReadOnlyList<string>>.Fallo(ErroresServidor.SinConexion));
            await borrado;
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.IsTrue((await almacen.Leer("usuarios/a")).Valor.Existe); Assert.AreEqual(0, auth.Borradas);
        }
        [Test] public async Task BorrarEsperaLoteEnCurso()
        {
            var lote = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => lote.Task;
            var reclamo = negocio.Reclamar("bar"); var borrado = cuentas.BorrarCuenta("clave");
            Assert.IsFalse(borrado.IsCompleted);
            lote.SetResult(Resultado<bool>.Exito(true)); await reclamo; await borrado;
            Assert.IsNull(cuentas.ErrorBorrado);
            Assert.IsFalse((await almacen.Leer("propiedad/bar")).Valor.Existe);
            Assert.IsFalse((await almacen.Leer("usuarios/a/locales/bar")).Valor.Existe);
        }
        [Test] public async Task Falsas_ReenviarCambioYRecarga()
        {
            string enviado = null; auth.ResponderVerificacion = (correo, _) => { enviado = correo; return Task.FromResult(Resultado<bool>.Exito(true)); };
            Assert.IsTrue((await auth.EnviarVerificacion(CancellationToken.None)).Ok); Assert.AreEqual("Info@X.es", enviado);
            Assert.IsTrue((await auth.CambiarCorreo("nuevo@x.es", CancellationToken.None)).Ok); Assert.AreEqual("nuevo@x.es", enviado);
            Assert.AreEqual("Info@X.es", auth.Usuario.Correo);
            Assert.IsTrue((await auth.CambiarCorreo("nuevo@x.es", CancellationToken.None)).Ok);
            auth.ResponderVerificacion = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.InicioReciente));
            Assert.AreEqual(ErroresCuenta.InicioReciente, (await auth.CambiarCorreo("nuevo@x.es", CancellationToken.None)).Error);
            auth.AlRecargar = u => new UsuarioCuenta(u.Uid, null, "nuevo@x.es", correoVerificado: true);
            Assert.IsTrue((await auth.Recargar(CancellationToken.None)).Ok); Assert.AreEqual("nuevo@x.es", cuentas.Usuario.Correo);
            Assert.AreEqual(ErroresCuenta.Cancelado, (await auth.EnviarVerificacion(new CancellationToken(true))).Error);
        }
        [TestCase("verificada", true)]
        [TestCase("pendiente", false)]
        [TestCase("pendiente", true)]
        public async Task DobleToque_DevuelveLaPropiedadPropia(string estado, bool coincide)
        {
            if (!coincide) auth.Poner(new UsuarioCuenta("a", null, "otro@x.es", correoVerificado: true));
            almacen.ResponderLote = async () => {
                await almacen.Escribir("propiedad/bar", new Dictionary<string, object> { ["uid"] = "a", ["estado"] = estado });
                return Resultado<bool>.Fallo(ErroresServidor.SinPermiso);
            };
            var r = await negocio.Reclamar("bar");
            Assert.AreEqual(estado == "verificada" ? EstadoReclamo.Verificada : EstadoReclamo.Pendiente, r.Estado);
            Assert.IsNull(r.Error);
            Assert.AreEqual(coincide ? (MotivoReclamo?)null : MotivoReclamo.CorreoNoCoincide, r.Motivo);
            Assert.AreEqual(coincide ? null : "i***@x.es", r.ContactoEnmascarado);
        }
        [Test] public async Task IdConSaltoFinal_NoLeeNiEscribe()
        {
            int lecturas = 0;
            almacen.ResponderDocumentoServidor = _ => { lecturas++; return Resultado<Documento>.Exito(new Documento(false, null, false)); };
            Assert.AreEqual(ErroresServidor.NoValido, (await negocio.Reclamar("bar\n")).Error);
            Assert.AreEqual(ErroresServidor.NoValido, (await negocio.Promover("bar\n")).Error);
            Assert.AreEqual(ErroresServidor.NoValido, (await negocio.De("bar\n")).Error);
            Assert.AreEqual(0, lecturas); Assert.IsEmpty(almacen.Escrituras);
        }
        [Test] public async Task ContactoInexistente_CamposNull_EsSinContacto()
        {
            almacen.ResponderDocumentoServidor = _ => Resultado<Documento>.Exito(new Documento(false, null, false));
            var contacto = await new NegocioFirestore(almacen).Contacto("bar");
            Assert.IsTrue(contacto.Ok); Assert.IsNull(contacto.Valor);
            Assert.AreEqual(MotivoReclamo.SinContacto, (await negocio.Reclamar("bar")).Motivo);
        }
        [Test] public async Task Google_TieneCorreoVerificado_YReclama()
        {
            var usuario = new UsuarioCuenta("a", null, "info@x.es", conGoogle: true);
            Assert.IsTrue(usuario.CorreoVerificado); auth.Poner(usuario);
            Assert.AreEqual(EstadoReclamo.Verificada, (await negocio.Reclamar("bar")).Estado);
        }
        [Test] public async Task Reclamar_PropiaPendiente_PromueveCuandoCoincide()
        {
            auth.Poner(new UsuarioCuenta("a", null, "otro@x.es", correoVerificado: true));
            Assert.AreEqual(EstadoReclamo.Pendiente, (await negocio.Reclamar("bar")).Estado);
            var creado = (await almacen.Leer("propiedad/bar")).Valor.Campos["creado"];
            auth.Poner(new UsuarioCuenta("a", null, "info@x.es", correoVerificado: true));
            Assert.AreEqual(EstadoReclamo.Verificada, (await negocio.Reclamar("bar")).Estado);
            var propiedad = (await almacen.Leer("propiedad/bar")).Valor;
            Assert.AreEqual("verificada", propiedad.Campos["estado"]); Assert.AreEqual(creado, propiedad.Campos["creado"]);
            CollectionAssert.AreEqual(new[] { "bar" }, negocio.Locales);
        }
    }
}
