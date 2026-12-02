using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Adaptadores.Firebase;
namespace PriceMap.Tests.EditMode
{
    public partial class PruebasCuentas
    {
        [Test] public async Task Firebase_RecargarActualizaCorreoVerificadoYAvisa()
        {
            var firebase = Firebase();
            auth.guardado = new UsuarioCuenta("a", null, "info@x.es"); auth.alCambiar();
            int cambios = 0; firebase.Cambiado += () => cambios++;
            auth.alRecargar = () => { auth.guardado = new UsuarioCuenta("a", null, "info@x.es", correoVerificado: true); return Task.CompletedTask; };
            Assert.IsTrue((await firebase.Recargar(CancellationToken.None)).Ok);
            Assert.IsTrue(firebase.Usuario.CorreoVerificado); Assert.AreEqual(1, cambios); Assert.AreEqual(1, auth.recargas);
        }
        [Test] public async Task Firebase_ReenviarYCambiarCorreo_NoLoCambiaAntesDeVerificar()
        {
            var firebase = Firebase(); auth.guardado = new UsuarioCuenta("a", null, "info@x.es"); auth.alCambiar();
            Assert.IsTrue((await firebase.EnviarVerificacion(CancellationToken.None)).Ok); Assert.AreEqual("info@x.es", auth.conCorreo.correo);
            Assert.IsTrue((await firebase.CambiarCorreo("nuevo@x.es", CancellationToken.None)).Ok); Assert.AreEqual("nuevo@x.es", auth.conCorreo.correo);
            Assert.AreEqual("info@x.es", firebase.Usuario.Correo);
            Assert.IsTrue((await firebase.CambiarCorreo("nuevo@x.es", CancellationToken.None)).Ok);
        }
        [TestCase("CodigoSinMapear", ErroresCuenta.Desconocido)]
        [TestCase("RequiresRecentLogin", ErroresCuenta.InicioReciente)]
        [TestCase("InvalidEmail", ErroresCuenta.CorreoNoValido)]
        [TestCase("NetworkRequestFailed", ErroresCuenta.SinConexion)]
        public void Verificacion_Codigos(string codigo, string esperado) => Assert.AreEqual(esperado, CodigosAuth.DeVerificacion(new FalloAuth(codigo)));
        [Test] public void Borrado_LocalesAntesDelUsuario() => CollectionAssert.AreEqual(new[] {
            "propiedad/bar", "usuarios/a/locales/bar", "propiedad/otro", "usuarios/a/locales/otro", "usuarios/a"
        }, ServicioCuentas.DocumentosDe("a", locales: new[] { "bar", "otro" }));
    }
}
