using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Adaptadores.Fotos;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// El perfil, cerrar sesión y borrar la cuenta (historia 3.5, parte 1): cada fila de la matriz con la pantalla del mapa
    /// real, cuentas falsas y un almacén en memoria; el servicio (orden del borrado, cancelación, la foto una vez por sesión),
    /// los adaptadores de Firebase con sus falsos, TalkBack, textos y contraste.
    /// </summary>
    public partial class PruebasCuentas
    {
        static readonly UsuarioCuenta Zoe = new UsuarioCuenta("zoe", null, "zoe@example.com"); // con correo

        /// <summary>Con sesión (Ana, de Google, si no se dice otra) y su tipo ya en el servidor; la app abierta.</summary>
        AlmacenEnMemoria ConCuenta(string tipo = "cliente", UsuarioCuenta usuario = null)
        {
            var almacen = new AlmacenEnMemoria();
            var u = usuario ?? CuentasFalsas.Ana;
            almacen.Poner(ServicioCuentas.RutaUsuario(u.Uid), new Dictionary<string, object> { ["tipo"] = tipo });
            ConAlmacen(almacen);
            google.Poner(u);
            Abrir();
            return almacen;
        }

        PantallaPerfil Perfil => pantalla.Perfil;

        // ───────────────────────── Matriz ─────────────────────────

        [Test]
        public void Perfil_SinCuenta_InvitacionYElBotonAbreLaHoja()
        {
            Abrir();
            pantalla.TocarAvatar();
            Assert.IsTrue(pantalla.PerfilAbierto);
            Assert.IsTrue(pantalla.ModalUbicacionAbierta, "Modal: el mapa no responde debajo.");
            Assert.AreSame(Perfil, arbol.Q("hueco-perfil").Children().Single());
            Assert.IsTrue(SeVe(Perfil.Invitacion));
            Assert.IsFalse(SeVe(Perfil.Cabecera));
            Assert.AreEqual("Perfil", Perfil.Titulo.text);
            Assert.AreEqual("Entra para guardar tu progreso", Perfil.TituloInvitacion.text);
            Assert.AreEqual("Entrar o crear cuenta", Perfil.Entrar.text);
            Assert.IsFalse(SeVe(Perfil.FilaDe(ClavesTexto.PerfilCerrarSesion)), "Sin cuenta no hay nada que cerrar.");
            Perfil.PulsarEntrar();
            Assert.IsFalse(pantalla.PerfilAbierto);
            Assert.IsTrue(pantalla.CuentaAbierta);
            Assert.IsFalse(pantalla.Cuenta.Completa, "La hoja de la historia 3.3.");
            cuentas.AhoraNo();
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
        }

        [TestCase("cliente", "Cuenta de cliente")]
        [TestCase("negocio", "Cuenta de negocio")]
        public void Perfil_ConCuenta_NombreCorreoTipoYSeccionCuenta(string tipo, string texto)
        {
            ConCuenta(tipo);
            pantalla.TocarAvatar();
            Assert.IsFalse(SeVe(Perfil.Invitacion));
            Assert.IsTrue(SeVe(Perfil.Cabecera));
            Assert.AreEqual("Ana García", Perfil.Nombre.text);
            Assert.AreEqual("ana@" + PantallaPerfil.Corte + "example." + PantallaPerfil.Corte + "com", Perfil.Correo.text, "Al 200 % se parte tras la @ y los puntos.");
            Assert.AreEqual(texto, Perfil.Tipo.text);
            Assert.AreEqual("A", Perfil.Inicial.text);
            Assert.IsFalse(Perfil.ConFoto);
            Assert.IsNotNull(Perfil.HuecoProgreso, "El sitio del nivel y la reputación.");
            Assert.AreEqual(DisplayStyle.None, Perfil.Reputacion.style.display.value, "Sin progreso de cliente, la etiqueta de la reputación no se dibuja.");
            var cerrar = Perfil.FilaDe(ClavesTexto.PerfilCerrarSesion);
            var borrar = Perfil.FilaDe(ClavesTexto.PerfilBorrarCuenta);
            Assert.IsTrue(SeVe(cerrar) && SeVe(borrar));
            Assert.AreEqual("Cerrar sesión", cerrar.Texto.text);
            Assert.AreEqual("Borrar cuenta", borrar.Texto.text);
            Assert.IsTrue(borrar.ClassListContains(PantallaPerfil.ClasePeligro), "En rojo.");
            Assert.IsFalse(cerrar.ClassListContains(PantallaPerfil.ClasePeligro));
            Assert.IsTrue(borrar.ClassListContains(FilaPerfil.ClaseUltima));
            Assert.AreEqual("CUENTA", Perfil.Q<Label>("perfil-seccion-" + ClavesTexto.PerfilSeccionCuenta).text);
        }

        [Test]
        public void Perfil_SinTipoAun_NoSeEnsenaElTipo()
        {
            ConAlmacen(new AlmacenGuion()); // el servidor aún no ha contestado
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            pantalla.TocarAvatar();
            Assert.IsFalse(SeVe(Perfil.Tipo));
        }

        [Test]
        public void Perfil_Atras_AlMapaYElFocoAlAvatar()
        {
            ConCuenta();
            pantalla.TocarAvatar();
            Assert.AreSame(Perfil.Titulo, pantalla.Accesibilidad.Enfocado);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.PerfilAbierto);
            Assert.IsEmpty(arbol.Q("hueco-perfil").Children());
            Assert.IsFalse(pantalla.Accesibilidad.Modal);
            Assert.IsNull(pantalla.Accesibilidad.Exclusivo);
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
            Assert.IsNotNull(cuentas.Usuario, "Atrás no cierra la sesión.");
        }

        [Test]
        public void Perfil_AtrasPasoAPaso()
        {
            ConCuenta();
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual(VistaPerfil.Borrar, Perfil.Vista, "Del paso 2 al 1.");
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual(VistaPerfil.Perfil, Perfil.Vista, "Del paso 1 al perfil.");
            Assert.AreSame(Perfil.FilaDe(ClavesTexto.PerfilBorrarCuenta), pantalla.Accesibilidad.Enfocado, "El foco, a la fila de donde salió.");
            Perfil.Ir(VistaPerfil.CerrarSesion);
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual(VistaPerfil.Perfil, Perfil.Vista, "La hoja se cierra.");
            Assert.IsTrue(pantalla.PerfilAbierto);
            Assert.IsTrue(pantalla.Atras());
            Assert.IsFalse(pantalla.PerfilAbierto);
        }

        [Test]
        public void Perfil_ConOtraVentanaDelante_ElAvatarNoLoAbre()
        {
            Abrir();
            cuentas.Abrir();
            pantalla.TocarAvatar();
            Assert.IsFalse(pantalla.PerfilAbierto);
        }

        [Test]
        public void Perfil_CerrarSesion_HojaCancelarYConfirmar()
        {
            var almacen = ConCuenta();
            pantalla.TocarAvatar();
            Perfil.FilaDe(ClavesTexto.PerfilCerrarSesion).Pulsar();
            Assert.AreEqual(VistaPerfil.CerrarSesion, Perfil.Vista);
            Assert.IsTrue(SeVe(Perfil.HojaCerrar));
            Assert.IsTrue(SeVe(Perfil.PaginaPerfil), "La hoja va encima del perfil.");
            Assert.AreEqual("¿Cerrar sesión?", Perfil.TituloCerrar.text);
            Assert.AreEqual(T(ClavesTexto.PerfilCerrarPara), Perfil.ParaCerrar.text);
            Assert.AreSame(Perfil.TituloCerrar, pantalla.Accesibilidad.Enfocado);
            Perfil.Ir(VistaPerfil.Perfil); // «Cancelar»
            Assert.IsNotNull(cuentas.Usuario, "Cancelar no cierra nada.");
            Assert.AreSame(Perfil.FilaDe(ClavesTexto.PerfilCerrarSesion), pantalla.Accesibilidad.Enfocado);

            Perfil.Ir(VistaPerfil.CerrarSesion);
            anuncios.Clear();
            Perfil.PulsarCerrarSesion();
            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, google.Salidas);
            Assert.AreEqual(1, almacen.CopiasOlvidadas, "Se quita la copia del móvil.");
            Assert.IsFalse(pantalla.PerfilAbierto);
            Assert.IsFalse(SeVe(pantalla.Buscador.Inicial), "Avatar genérico.");
            Assert.IsFalse(pantalla.Buscador.Avatar.ClassListContains(HojaBuscador.ClaseAvatarSesion));
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual("Has cerrado la sesión", pantalla.Toast.Texto.text);
            Assert.AreEqual(1, anuncios.Count(a => a == "Has cerrado la sesión"));
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
            Assert.IsEmpty(almacen.Borrados, "Cerrar sesión no borra nada.");
        }

        [Test]
        public void Perfil_CerrarSesion_SiFallaLaCopiaLaSesionQuedaCerrada()
        {
            registro.Clear();
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, new AlmacenQueNoOlvida(), registro.Add);
            google.Poner(CuentasFalsas.Ana);
            cuentas.CerrarSesion();
            Assert.IsNull(cuentas.Usuario);
            CollectionAssert.Contains(registro, "PriceMap: no se pudo quitar la copia del móvil (desconocido); la sesión queda cerrada.");
        }

        class AlmacenQueNoOlvida : AlmacenGuion, IAlmacen
        {
            Task<Resultado<bool>> IAlmacen.OlvidarCopia() => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
        }

        [Test]
        public void Perfil_Borrar_Paso1QueSeBorraYQueNo()
        {
            ConCuenta();
            pantalla.TocarAvatar();
            Perfil.FilaDe(ClavesTexto.PerfilBorrarCuenta).Pulsar();
            Assert.AreEqual(VistaPerfil.Borrar, Perfil.Vista);
            Assert.IsTrue(SeVe(Perfil.PaginaBorrar));
            Assert.IsFalse(SeVe(Perfil.PaginaPerfil));
            Assert.AreEqual("Borrar tu cuenta", Perfil.TituloBorrar.text);
            Assert.AreEqual("Se borra", Perfil.SeBorra.text);
            StringAssert.Contains("favoritos", Perfil.SeBorraPara.text);
            StringAssert.Contains("tipo de cuenta", Perfil.SeBorraPara.text);
            Assert.AreEqual("No se borra", Perfil.NoSeBorra.text);
            StringAssert.Contains("anónimos", Perfil.NoSeBorraPara.text);
            Assert.AreSame(Perfil.TituloBorrar, pantalla.Accesibilidad.Enfocado);
            Assert.AreEqual(0, google.Confirmaciones, "El paso 1 no pide nada.");
            Perfil.Ir(VistaPerfil.Perfil); // «Cancelar»
            Assert.AreEqual(VistaPerfil.Perfil, Perfil.Vista);
        }

        [Test]
        public void Perfil_Borrar_Google_ConfirmaBorraElDocumentoLuegoLaCuentaYSinCuenta()
        {
            var almacen = ConCuenta();
            var orden = new List<string>();
            google.ResponderConfirmar = (c, _) => { orden.Add("confirmar " + (c ?? "sin contraseña")); return Task.FromResult(Resultado<bool>.Exito(true)); };
            almacen.ResponderBorrar = r => { orden.Add("documento " + r); return Task.FromResult(Resultado<bool>.Exito(true)); };
            google.ResponderBorrar = _ => { orden.Add("cuenta"); return Task.FromResult(Resultado<bool>.Exito(true)); };
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Assert.AreEqual("¿Seguro que quieres borrarla?", Perfil.TituloConfirmar.text);
            Assert.AreEqual(T(ClavesTexto.PerfilConfirmarParaGoogle), Perfil.ParaConfirmar.text);
            Assert.IsFalse(SeVe(Perfil.GrupoContrasena), "Con Google no hay contraseña: se elige la cuenta.");
            Assert.AreEqual("Borrar mi cuenta", Perfil.BorrarCuenta.text);
            anuncios.Clear();
            Perfil.PulsarBorrar();
            CollectionAssert.AreEqual(new[] { "confirmar sin contraseña", "documento usuarios/falsa", "cuenta" }, orden);
            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, google.Borradas);
            CollectionAssert.AreEqual(new[] { "usuarios/falsa" }, almacen.Borrados);
            Assert.AreEqual(1, almacen.CopiasOlvidadas);
            Assert.IsFalse(pantalla.PerfilAbierto);
            Assert.IsFalse(pantalla.TipoCuentaAbierta, "Sin cuenta no se pregunta el tipo.");
            Assert.AreEqual("Tu cuenta se ha borrado", pantalla.Toast.Texto.text);
            Assert.AreEqual(1, anuncios.Count(a => a == "Tu cuenta se ha borrado"));
            Assert.IsFalse(SeVe(pantalla.Buscador.Inicial), "Avatar genérico.");
            Assert.AreSame(pantalla.Buscador.ZonaAvatar, pantalla.Accesibilidad.Enfocado);
        }

        [Test]
        public void Perfil_Borrar_Correo_LaContrasenaVaAConfirmarYNoSeQueda()
        {
            ConCuenta(usuario: Zoe);
            string recibida = null;
            google.ResponderConfirmar = (c, _) => { recibida = c; return Task.FromResult(Resultado<bool>.Exito(true)); };
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Assert.IsTrue(SeVe(Perfil.GrupoContrasena));
            Assert.AreEqual(T(ClavesTexto.PerfilConfirmarParaCorreo), Perfil.ParaConfirmar.text);
            Assert.IsTrue(Perfil.Contrasena.isPasswordField);
            Perfil.AlternarVer();
            Assert.IsFalse(Perfil.Contrasena.isPasswordField);
            Assert.AreEqual("Ocultar", Perfil.Ver.text);

            // La contraseña no se queda: ni con atrás, ni con «Cancelar», ni tras un intento fallido y atrás
            Perfil.Contrasena.value = "secreta123";
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual("", Perfil.Contrasena.value, "Atrás desde el paso 2.");
            Assert.IsTrue(Perfil.Contrasena.isPasswordField, "Otra vez oculta.");
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.Contrasena.value = "secreta123";
            Perfil.Ir(VistaPerfil.Perfil); // «Cancelar»
            Assert.AreEqual("", Perfil.Contrasena.value, "Tras «Cancelar».");
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            var bien = google.ResponderConfirmar;
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.NoCoinciden));
            Perfil.Contrasena.value = "mala";
            Perfil.PulsarBorrar();
            Assert.AreEqual("La contraseña no es correcta.", Perfil.Aviso.text);
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual("", Perfil.Contrasena.value, "Tras un intento fallido y atrás.");
            google.ResponderConfirmar = bien;
            Perfil.Ir(VistaPerfil.Confirmar);
            Assert.IsFalse(SeVe(Perfil.Aviso), "El error de antes se ha olvidado.");

            Perfil.Contrasena.value = "secreta123";
            Perfil.PulsarBorrar();
            Assert.AreEqual("secreta123", recibida);
            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, google.Borradas);
        }

        [TestCase(ErroresCuenta.NoCoinciden, "La contraseña no es correcta.")]
        [TestCase(ErroresCuenta.SinConexion, "Necesitas conexión para borrar la cuenta.")]
        [TestCase(ErroresCuenta.DemasiadosIntentos, "Demasiados intentos. Espera un rato.")]
        [TestCase(ErroresCuenta.Desconocido, "No se pudo borrar la cuenta. Inténtalo de nuevo.")]
        public void Perfil_Borrar_ConfirmacionFallida_NadaBorradoErrorYReintento(string error, string texto)
        {
            var almacen = ConCuenta(usuario: Zoe);
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Fallo(error));
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.Contrasena.value = "mala";
            anuncios.Clear();
            Perfil.PulsarBorrar();
            Assert.AreSame(Zoe, cuentas.Usuario, "La cuenta sigue.");
            Assert.AreEqual(0, google.Borradas);
            Assert.IsEmpty(almacen.Borrados, "El documento sigue.");
            Assert.IsTrue(almacen.Leer(ServicioCuentas.RutaUsuario(Zoe.Uid)).Result.Valor.Existe);
            Assert.AreEqual(VistaPerfil.Confirmar, Perfil.Vista);
            Assert.IsTrue(SeVe(Perfil.Aviso));
            Assert.AreEqual(texto, Perfil.Aviso.text);
            Assert.AreEqual(error == ErroresCuenta.NoCoinciden, Perfil.CajaContrasena.ClassListContains(FormularioCuenta.ClaseMal));
            Assert.AreSame(Perfil.BorrarCuenta, pantalla.Accesibilidad.Enfocado);
            CollectionAssert.Contains(anuncios, texto);
            CollectionAssert.Contains(registro, $"PriceMap: no se pudo borrar la cuenta ({error}).");
            Assert.IsFalse(registro.Any(r => r.Contains("zoe")), "Ni el correo ni el uid al registro.");

            // Reintento
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Exito(true));
            Perfil.PulsarBorrar();
            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, google.Borradas);
        }

        [Test]
        public void Perfil_Borrar_ContrasenaVacia_NiSePide()
        {
            ConCuenta(usuario: Zoe);
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.AreEqual(0, google.Confirmaciones);
            Assert.AreEqual("Escribe la contraseña.", Perfil.Aviso.text);
            Assert.IsTrue(Perfil.CajaContrasena.ClassListContains(FormularioCuenta.ClaseMal));
        }

        [Test]
        public void Perfil_Borrar_GoogleCancelado_VuelveAlPaso2SinErrorYNadaBorrado()
        {
            var almacen = ConCuenta();
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado));
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.AreEqual(VistaPerfil.Confirmar, Perfil.Vista);
            Assert.IsFalse(SeVe(Perfil.Aviso));
            Assert.IsFalse(cuentas.Borrando);
            Assert.IsNotNull(cuentas.Usuario);
            Assert.IsEmpty(almacen.Borrados);
            Assert.AreEqual(0, google.Borradas);
        }

        [Test]
        public void Perfil_Borrar_GoogleOtraCuenta_LoDice()
        {
            ConCuenta();
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.OtraCuenta));
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.AreEqual(T(ClavesTexto.PerfilErrorOtraCuenta), Perfil.Aviso.text);
            Assert.IsNotNull(cuentas.Usuario);
        }

        [Test]
        public void Perfil_Borrar_AtrasMientrasSeConfirma_CancelaYNadaBorrado()
        {
            var almacen = ConCuenta();
            var ct = default(CancellationToken);
            google.ResponderConfirmar = (_, t) =>
            {
                ct = t;
                var respuesta = new TaskCompletionSource<Resultado<bool>>();
                t.Register(() => respuesta.TrySetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)));
                return respuesta.Task;
            };
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.IsTrue(cuentas.Borrando);
            Assert.AreEqual("Borrando…", Perfil.BorrarCuenta.text);
            Perfil.PulsarBorrar();
            Assert.AreEqual(1, google.Confirmaciones, "Una sola petición.");
            Assert.IsTrue(pantalla.Atras());
            Assert.IsTrue(ct.IsCancellationRequested);
            Assert.IsFalse(cuentas.Borrando);
            Assert.AreEqual(VistaPerfil.Borrar, Perfil.Vista);
            Assert.IsEmpty(almacen.Borrados);
            Assert.IsNotNull(cuentas.Usuario);
        }

        [Test]
        public void Perfil_Borrar_ConfirmadaTarde_TrasCancelarNoBorra()
        {
            var almacen = ConCuenta();
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            google.ResponderConfirmar = (_, __) => respuesta.Task; // Firebase con correo no se puede cortar a medias
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            pantalla.Atras();
            respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.IsEmpty(almacen.Borrados);
            Assert.AreEqual(0, google.Borradas);
            Assert.IsNotNull(cuentas.Usuario);
            Assert.IsFalse(cuentas.Borrando);
        }

        [Test]
        public void Perfil_Borrar_FallaElDocumento_LaCuentaSigueYSeDice()
        {
            var almacen = ConCuenta();
            almacen.ResponderBorrar = _ => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.AreEqual(0, google.Borradas, "Sin borrar el documento no se borra la cuenta.");
            Assert.IsNotNull(cuentas.Usuario);
            Assert.AreEqual("Necesitas conexión para borrar la cuenta.", Perfil.Aviso.text);
        }

        [Test]
        public void Perfil_Borrar_ElDocumentoNoLlega_PasadoElPlazoComoSinConexion()
        {
            var almacen = new AlmacenGuion();
            almacen.alBorrar = _ => new TaskCompletionSource<Resultado<bool>>().Task; // en la cola, sin conexión
            var plazo = new TaskCompletionSource<bool>();
            TimeSpan pedido = default;
            cuentas = new ServicioCuentas(google, null, prefs, (t, __) => { pedido = t; return plazo.Task; }, almacen, registro.Add);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: new Dictionary<string, object> { ["tipo"] = "cliente" });
            var borrar = cuentas.BorrarCuenta(null);
            Assert.IsTrue(cuentas.Borrando);
            Assert.IsTrue(cuentas.BorradoSinVuelta, "Confirmada: ya no se cancela.");
            cuentas.CancelarBorrado();
            Assert.IsTrue(cuentas.Borrando);
            plazo.SetResult(true);
            Assert.IsTrue(borrar.IsCompleted);
            Assert.AreEqual(ServicioCuentas.EsperaBorrado, pedido);
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.AreEqual(0, google.Borradas);
            Assert.IsNotNull(cuentas.Usuario);
            // El borrado sigue en la cola: detrás va su documento otra vez, con su tipo
            var vuelta = almacen.escrituras.Single();
            Assert.AreEqual("usuarios/falsa", vuelta.ruta);
            Assert.AreEqual("cliente", vuelta.campos["tipo"]);
            Assert.AreSame(HoraServidor.Ahora, vuelta.campos["creado"]);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
        }

        [Test]
        public void Perfil_Borrar_ElDocumentoTardaPeroLlegaAntesDelPlazo_SeBorraTodo()
        {
            var almacen = new AlmacenGuion();
            var borrado = new TaskCompletionSource<Resultado<bool>>();
            almacen.alBorrar = _ => borrado.Task;
            var plazo = new TaskCompletionSource<bool>();
            bool plazoPedido = false;
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => { plazoPedido = true; return plazo.Task; }, almacen, registro.Add);
            int borradas = 0;
            cuentas.CuentaBorrada += () => borradas++;
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: new Dictionary<string, object> { ["tipo"] = "cliente" });
            var borrar = cuentas.BorrarCuenta(null);
            Assert.IsTrue(plazoPedido, "El plazo empieza.");
            borrado.SetResult(Resultado<bool>.Exito(true));
            Assert.IsTrue(borrar.IsCompleted);
            Assert.IsNull(cuentas.ErrorBorrado);
            Assert.AreEqual(1, google.Borradas);
            Assert.AreEqual(1, borradas);
            Assert.IsNull(cuentas.Usuario);
            Assert.IsEmpty(almacen.escrituras, "Nada que devolver.");
            plazo.SetResult(true); // el plazo que vence después no hace nada
            Assert.IsNull(cuentas.ErrorBorrado);
        }

        [Test]
        public void Perfil_Borrar_CambiaLaSesionMientrasSeConfirma_NadaBorrado()
        {
            var almacen = ConCuenta();
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            google.ResponderConfirmar = (_, __) => respuesta.Task;
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            google.Poner(Bea);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual(0, google.Borradas);
            Assert.IsEmpty(almacen.Borrados);
            Assert.AreSame(Bea, cuentas.Usuario);
            Assert.IsFalse(cuentas.Borrando);
        }

        [Test]
        public void Perfil_Borrar_FallaLaCuentaTrasElDocumento_SeDiceSigueLaSesionYVuelveElDocumento()
        {
            var almacen = ConCuenta();
            google.ResponderBorrar = _ => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.SinConexion));
            int borradas = 0;
            cuentas.CuentaBorrada += () => borradas++;
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            anuncios.Clear();
            Perfil.PulsarBorrar();
            CollectionAssert.AreEqual(new[] { "usuarios/falsa" }, almacen.Borrados, "El documento se llegó a borrar.");
            Assert.AreEqual(0, google.Borradas);
            Assert.AreSame(CuentasFalsas.Ana, cuentas.Usuario, "Sigue con sesión.");
            Assert.AreEqual(0, borradas);
            Assert.IsTrue(pantalla.PerfilAbierto);
            Assert.AreEqual(VistaPerfil.Confirmar, Perfil.Vista);
            Assert.AreEqual("Necesitas conexión para borrar la cuenta.", Perfil.Aviso.text);
            CollectionAssert.DoesNotContain(anuncios, "Tu cuenta se ha borrado");
            Assert.IsFalse(pantalla.Toast.Visible && pantalla.Toast.Texto.text == "Tu cuenta se ha borrado");
            var documento = almacen.Leer(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid)).Result.Valor;
            Assert.IsTrue(documento.Existe, "Vuelve su documento.");
            Assert.AreEqual("cliente", documento.Campos["tipo"]);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.IsFalse(cuentas.Eligiendo, "No se le pregunta el tipo otra vez.");
            Assert.IsFalse(pantalla.TipoCuentaAbierta);
        }

        [Test]
        public void Perfil_Borrar_YaBorrando_AtrasNoSale()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente" });
            almacen.ResponderBorrar = _ => new TaskCompletionSource<Resultado<bool>>().Task; // el documento, aún borrándose
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => new TaskCompletionSource<bool>().Task, almacen, registro.Add);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.PulsarBorrar();
            Assert.IsTrue(cuentas.BorradoSinVuelta);
            Assert.IsTrue(pantalla.Atras());
            Assert.AreEqual(VistaPerfil.Confirmar, Perfil.Vista);
            Assert.IsTrue(pantalla.PerfilAbierto);
            Assert.IsTrue(cuentas.Borrando);
        }

        class CuentasQueNoSalen : ICuentas
        {
            public UsuarioCuenta Usuario { get; set; }
            public event Action Cambiado { add { } remove { } }
            public Task<Resultado<UsuarioCuenta>> EntrarConGoogle(CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<UsuarioCuenta>> CrearConCorreo(string c, string p, CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<UsuarioCuenta>> EntrarConCorreo(string c, string p, CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<bool>> EnviarContrasena(string c, CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<bool>> EnviarVerificacion(CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<bool>> CambiarCorreo(string nuevo, CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<bool>> Recargar(CancellationToken ct) => throw new NotSupportedException();
            public void Salir() { } // como CuentasFirebase cuando SignOut falla: la sesión sigue
            public Task<Resultado<bool>> Confirmar(string c, CancellationToken ct) => throw new NotSupportedException();
            public Task<Resultado<bool>> Borrar(CancellationToken ct) => throw new NotSupportedException();
        }

        [Test]
        public void Servicio_CerrarSesion_SiNoSaleNoOlvidaLaCopia()
        {
            var almacen = new AlmacenGuion();
            var sigue = new CuentasQueNoSalen { Usuario = CuentasFalsas.Ana };
            var servicio = new ServicioCuentas(sigue, null, prefs, (_, __) => Task.CompletedTask, almacen);
            servicio.CerrarSesion();
            Assert.IsNotNull(servicio.Usuario);
            Assert.AreEqual(0, almacen.copiasOlvidadas, "Con la sesión y su escucha abiertas, la copia no se toca.");
        }

        [Test]
        public void Servicio_BorrarYCerrar_SinSesionNoHacenNada()
        {
            cuentas.CerrarSesion();
            cuentas.BorrarCuenta("x").Wait();
            Assert.AreEqual(0, google.Salidas);
            Assert.AreEqual(0, google.Confirmaciones);
            Assert.IsNull(cuentas.ErrorBorrado);
            CollectionAssert.AreEqual(new[] { "usuarios/u1" }, ServicioCuentas.DocumentosDe("u1"), "Sin ids de favoritos, solo el documento del usuario.");
        }

        // ───────────────────────── La foto ─────────────────────────

        class FotosFalsas : IDescargaFotos
        {
            public readonly List<string> pedidas = new List<string>();
            public Func<string, CancellationToken, Task<Resultado<byte[]>>> contestar =
                (_, __) => Task.FromResult(Resultado<byte[]>.Exito(Png()));
            public Task<Resultado<byte[]>> Descargar(string url, CancellationToken ct) { pedidas.Add(url); return contestar(url, ct); }
        }

        static byte[] Png()
        {
            var t = new Texture2D(4, 4);
            var bytes = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            return bytes;
        }

        static readonly UsuarioCuenta ConFoto = new UsuarioCuenta("foto", "Ana García", "ana@example.com", conGoogle: true,
            foto: "https://lh3.googleusercontent.com/a/abc=s96-c");

        [Test]
        public void Foto_UnaVezPorSesionYSeOlvidaAlSalir()
        {
            var fotos = new FotosFalsas();
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, null, registro.Add, fotos);
            int cambios = 0;
            cuentas.FotoCambiada += () => cambios++;
            google.Poner(ConFoto);
            CollectionAssert.AreEqual(new[] { ConFoto.Foto }, fotos.pedidas);
            Assert.IsNotNull(cuentas.Foto);
            Assert.AreEqual(1, cambios);
            google.Poner(ConFoto);
            Assert.AreEqual(1, fotos.pedidas.Count, "La misma sesión: no se vuelve a pedir.");
            google.Poner(null);
            Assert.IsNull(cuentas.Foto);
            Assert.AreEqual(2, cambios);
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(1, fotos.pedidas.Count, "Sin foto no se pide nada.");
        }

        [Test]
        public void Foto_SiFallaQuedaLaInicialYNoSeReintentaEnLaSesion()
        {
            var fotos = new FotosFalsas { contestar = (_, __) => Task.FromResult(Resultado<byte[]>.Fallo(ErroresCuenta.SinConexion)) };
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, null, registro.Add, fotos);
            google.Poner(ConFoto);
            Assert.IsNull(cuentas.Foto);
            CollectionAssert.Contains(registro, "PriceMap: no se pudo descargar la foto de la cuenta (cuenta-sin-conexion); queda la inicial.");
            Assert.IsFalse(registro.Any(r => r.Contains("googleusercontent")), "La dirección nunca va al registro.");
            google.Poner(ConFoto);
            Assert.AreEqual(1, fotos.pedidas.Count);
        }

        [Test]
        public void Foto_LaDeOtraSesionQueLlegaTardeNoSeUsa()
        {
            var respuesta = new TaskCompletionSource<Resultado<byte[]>>();
            var fotos = new FotosFalsas { contestar = (_, __) => respuesta.Task };
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, null, null, fotos);
            google.Poner(ConFoto);
            google.Poner(null);
            respuesta.SetResult(Resultado<byte[]>.Exito(Png()));
            Assert.IsNull(cuentas.Foto);
        }

        [Test]
        public void Foto_EnLaCapsulaYEnElPerfil_SinFotoLaInicial()
        {
            var fotos = new FotosFalsas();
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, null, null, fotos);
            Abrir();
            google.Poner(ConFoto);
            Assert.IsNotNull(pantalla.FotoCuenta);
            Assert.IsTrue(pantalla.Buscador.ConFoto);
            Assert.IsTrue(SeVe(pantalla.Buscador.FotoAvatar));
            Assert.IsFalse(SeVe(pantalla.Buscador.Inicial), "La foto en lugar de la letra.");
            pantalla.TocarAvatar();
            Assert.IsTrue(Perfil.ConFoto);
            Assert.IsTrue(SeVe(Perfil.FotoAvatar));
            Assert.IsFalse(SeVe(Perfil.Inicial));
            pantalla.Atras();
            google.Poner(null);
            Assert.IsNull(pantalla.FotoCuenta);
            Assert.IsFalse(SeVe(pantalla.Buscador.FotoAvatar));
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(SeVe(pantalla.Buscador.Inicial));
            Assert.IsFalse(SeVe(pantalla.Buscador.FotoAvatar));
        }

        [Test]
        public void Foto_QueNoEsUnaImagen_LaInicial()
        {
            var fotos = new FotosFalsas { contestar = (_, __) => Task.FromResult(Resultado<byte[]>.Exito(new byte[] { 1, 2, 3 })) };
            cuentas = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, null, null, fotos);
            Abrir();
            LogAssert.ignoreFailingMessages = true; // la decodificación puede quejarse además del aviso
            google.Poner(ConFoto);
            Assert.IsNull(pantalla.FotoCuenta);
            Assert.IsTrue(SeVe(pantalla.Buscador.Inicial));
        }

        [Test]
        public void Foto_UsuarioSoloAceptaHttps()
        {
            Assert.IsNull(new UsuarioCuenta("u", "a", "b", foto: "http://x/y.png").Foto);
            Assert.IsNull(new UsuarioCuenta("u", "a", "b", foto: "file:///x").Foto);
            Assert.AreEqual("https://x/y.png", new UsuarioCuenta("u", "a", "b", foto: "https://x/y.png").Foto);
        }

        [Test]
        public void Foto_AdaptadorPideLaDeGoogleMasGrande()
        {
            Assert.AreEqual("https://lh3.googleusercontent.com/a/abc=s256-c", DescargaFotosWeb.ConTamano("https://lh3.googleusercontent.com/a/abc=s96-c"));
            Assert.AreEqual("https://otra.es/foto.png", DescargaFotosWeb.ConTamano("https://otra.es/foto.png"));
            Assert.AreEqual(ErroresCuenta.Desconocido, new DescargaFotosWeb().Descargar("http://x/y", CancellationToken.None).Result.Error);
            string cs = File.ReadAllText("Assets/Scripts/Adaptadores/Fotos/DescargaFotosWeb.cs");
            StringAssert.Contains("ClienteHttp.Pedir", cs);
            StringAssert.Contains("Binaria = true", cs);
            StringAssert.DoesNotContain("Debug.", cs, "Ni la dirección ni la respuesta van al registro.");
            string java = File.ReadAllText("Assets/Plugins/Android/PuenteRed.java");
            StringAssert.Contains("public static byte[] datos(", java);
            string cliente = File.ReadAllText("Assets/Scripts/Adaptadores/Red/ClienteHttp.cs");
            StringAssert.Contains("CallStatic<sbyte[]>(\"datos\", id)", cliente);
        }

        // ───────────────────────── Filas registradas ─────────────────────────

        [Test]
        public void Perfil_OtraEpicaRegistraSuFila_SinTocarElPerfil()
        {
            ConCuenta();
            int tocadas = 0;
            pantalla.RegistrarEntradaPerfil(new EntradaPerfil(ClavesTexto.PerfilTitulo, 10, GlifoBienvenida.Mapa, ClavesTexto.PerfilEntrar, _ => tocadas++));
            Assert.Throws<ArgumentNullException>(() => pantalla.RegistrarEntradaPerfil(null));
            pantalla.TocarAvatar();
            // Solo las que se ven: «Tu negocio» existe pero oculta para un cliente (8.5)
            var secciones = Perfil.Query<Label>(className: "perfil__seccion").ToList().Where(l => l.style.display != DisplayStyle.None).Select(l => l.text).ToList();
            CollectionAssert.AreEqual(new[] { "PERFIL", "CUENTA" }, secciones, "Por el orden más bajo de sus filas: la de la cuenta, al final.");
            Perfil.FilaDe(ClavesTexto.PerfilEntrar).Pulsar();
            Assert.AreEqual(1, tocadas);
            Assert.AreEqual(4, pantalla.EntradasPerfil.Count); // con «Mi negocio» (8.5), oculta para un cliente
        }

        // ───────────────────────── TalkBack ─────────────────────────

        [Test]
        public void Perfil_TalkBack_SinCuentaModalYSoloLaInvitacion()
        {
            Abrir();
            pantalla.TocarAvatar();
            var acc = pantalla.Accesibilidad;
            Assert.IsTrue(acc.Modal);
            Assert.AreSame(Perfil, acc.Exclusivo);
            Assert.AreSame(Perfil.Titulo, acc.Enfocado);
            CollectionAssert.AreEqual(new[] { "Perfil", "Entra para guardar tu progreso", T(ClavesTexto.PerfilInvitacionPara), "Entrar o crear cuenta", "Atrás" }, Recorrido());
        }

        [Test]
        public void Perfil_TalkBack_CadaVistaSoloSusElementosYElFocoAlTitulo()
        {
            ConCuenta();
            pantalla.TocarAvatar();
            var acc = pantalla.Accesibilidad;
            CollectionAssert.AreEqual(new[] { "Perfil", "Ana García. ana@example.com. Cuenta de cliente", "Cuenta", "Cerrar sesión", "Borrar cuenta", "Atrás" }, Recorrido());
            Perfil.Ir(VistaPerfil.CerrarSesion);
            CollectionAssert.AreEqual(new[] { "¿Cerrar sesión?", T(ClavesTexto.PerfilCerrarPara), "Cerrar sesión", "Cancelar" }, Recorrido());
            Perfil.Ir(VistaPerfil.Perfil);
            Perfil.Ir(VistaPerfil.Borrar);
            CollectionAssert.AreEqual(new[]
            {
                "Borrar tu cuenta", "Se borra. " + T(ClavesTexto.PerfilSeBorraPara), "No se borra. " + T(ClavesTexto.PerfilNoSeBorraPara),
                "Continuar", "Cancelar", "Atrás",
            }, Recorrido());
            Perfil.Ir(VistaPerfil.Confirmar);
            Assert.AreSame(Perfil.TituloConfirmar, acc.Enfocado);
            CollectionAssert.AreEqual(new[] { "¿Seguro que quieres borrarla?", T(ClavesTexto.PerfilConfirmarParaGoogle), "Borrar mi cuenta", "Cancelar", "Atrás" }, Recorrido());
        }

        [Test]
        public void Perfil_TalkBack_ConCorreoLaContrasenaSinSuValorYElError()
        {
            ConCuenta(usuario: Zoe);
            google.ResponderConfirmar = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.NoCoinciden));
            pantalla.TocarAvatar();
            CollectionAssert.AreEqual(new[] { "Perfil", "zoe@example.com. Cuenta de cliente", "Cuenta", "Cerrar sesión", "Borrar cuenta", "Atrás" }, Recorrido());
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            Perfil.Contrasena.value = "secreta123";
            CollectionAssert.AreEqual(new[]
            {
                "¿Seguro que quieres borrarla?", T(ClavesTexto.PerfilConfirmarParaCorreo), "Contraseña", "Ver la contraseña",
                "Borrar mi cuenta", "Cancelar", "Atrás",
            }, Recorrido());
            Assert.IsFalse(Recorrido().Any(e => e.Contains("secreta")), "La contraseña nunca se dice.");
            Perfil.PulsarBorrar();
            CollectionAssert.Contains(Recorrido(), "La contraseña no es correcta.");
        }

        [Test]
        public void Perfil_TalkBack_AlEmpezarABorrarLoDice()
        {
            ConCuenta();
            google.ResponderConfirmar = (_, __) => new TaskCompletionSource<Resultado<bool>>().Task;
            pantalla.TocarAvatar();
            Perfil.Ir(VistaPerfil.Borrar);
            Perfil.Ir(VistaPerfil.Confirmar);
            anuncios.Clear();
            Perfil.PulsarBorrar();
            CollectionAssert.AreEqual(new[] { "Borrando…" }, anuncios);
        }

        [Test]
        public void Perfil_LoCompartidoEsperaAQueSeCierre()
        {
            Abrir();
            pantalla.TocarAvatar();
            pantalla.RecibirCompartido("geo:36.77,-6.35");
            Assert.IsFalse(pantalla.AplicarCompartidoPendiente());
            pantalla.Atras();
            Assert.IsTrue(pantalla.AplicarCompartidoPendiente());
        }

        [Test]
        public void Perfil_ConElMenuDePreciosAbierto_SeCierra()
        {
            Abrir();
            var delMapa = Recorrido();
            pantalla.AlternarMenu();
            pantalla.TocarAvatar();
            Assert.IsFalse(pantalla.MenuAbierto);
            Assert.IsTrue(pantalla.PerfilAbierto);
            pantalla.Atras();
            CollectionAssert.AreEqual(delMapa, Recorrido());
        }

        [Test]
        public void Perfil_ElTipoDeUnaCuentaNuevaEsperaAQueSeCierre()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            pantalla.TocarAvatar();
            almacen.Avisar(delMovil: false, campos: null); // el servidor dice que no tiene tipo
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsFalse(pantalla.TipoCuentaAbierta, "Con el perfil delante, espera.");
            pantalla.Atras();
            Assert.IsTrue(pantalla.TipoCuentaAbierta);
        }

        // ───────────────────────── Textos y aspecto ─────────────────────────

        [Test]
        public void Perfil_TextosDeLaMaquetaEnEspanol()
        {
            var claves = ClavesTexto.Todas.Where(c => c.StartsWith("perfil.")).ToList();
            Assert.AreEqual(30, claves.Count); // 29 de la parte 1 y la sección «Aplicación» (3.5b)
            foreach (var c in claves) Assert.IsNotEmpty(T(c), c);
            Assert.AreEqual("Necesitas conexión para borrar la cuenta.", T(ClavesTexto.PerfilErrorConexion));
            Assert.AreEqual("Borrar mi cuenta", T(ClavesTexto.PerfilBorrarBoton));
            Assert.AreEqual("¿Seguro que quieres borrarla?", T(ClavesTexto.PerfilConfirmarTitulo));
            StringAssert.StartsWith("No se puede deshacer.", T(ClavesTexto.PerfilConfirmarParaGoogle));
            StringAssert.StartsWith("No se puede deshacer.", T(ClavesTexto.PerfilConfirmarParaCorreo));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Perfil_CumpleElContraste(bool oscuro)
        {
            var c = PruebasContraste.Tema(oscuro);
            float Contraste(string a, string b) => PruebasContraste.Contraste(c[a], c[b]);
            Assert.GreaterOrEqual(Contraste("peligro", "surface"), 4.5f, "«Borrar cuenta» en la lista");
            Assert.GreaterOrEqual(Contraste("peligro", "bg"), 4.5f, "«Continuar» con borde rojo");
            Assert.GreaterOrEqual(Contraste("peligro-tinta", "peligro"), 4.5f, "«Borrar mi cuenta»");
            Assert.GreaterOrEqual(Contraste("peligro", "peligro-suave"), 3f, "icono del aviso");
            Assert.GreaterOrEqual(Contraste("accent-text", "surface-2"), 4.5f, "tipo de cuenta");
            Assert.GreaterOrEqual(Contraste("muted", "surface"), 4.5f, "correo y frases");
            Assert.GreaterOrEqual(Contraste("muted", "bg"), 4.5f, "título de la sección");
            Assert.GreaterOrEqual(Contraste("accent-ink", "accent"), 4.5f, "inicial");
            Assert.GreaterOrEqual(Contraste("text", "surface"), 4.5f, "filas");
        }

        [Test]
        public void Perfil_EstilosYZonaSegura()
        {
            ConAlmacen(new AlmacenEnMemoria());
            var vista = new PantallaPerfil(cuentas, EntradaPerfil.DeLaCuenta, T);
            StringAssert.Contains("min-height: var(--perfil-fila-alto);", Regla(@"\.perfil__fila,\n\.perfil__fila:hover,\n\.perfil__fila:active"));
            StringAssert.Contains("height: var(--zona-tactil-min);", Regla(@"\.bienvenida__atras"));
            StringAssert.Contains("white-space: normal;", Regla(@"\.perfil__fila-texto"));
            StringAssert.Contains("color: var(--color-peligro);", Regla(@"\.perfil__fila--peligro \.perfil__fila-texto,\n\.perfil__fila--peligro \.bienvenida__glifo\.perfil__fila-icono"));
            Assert.IsInstanceOf<ScrollView>(vista.Contenido);
            Assert.IsTrue(vista.ContenidoConfirmar.Contains(vista.BorrarCuenta), "Al 200 % los botones se alcanzan desplazando.");
            vista.PonerZonaSegura(1f, 30f, 2f, 20f);
            Assert.AreEqual(30f, vista.PaginaPerfil.style.paddingTop.value.value);
            Assert.AreEqual(20f, vista.PaginaConfirmar.style.paddingBottom.value.value);
            Assert.AreEqual(20f, vista.TarjetaCerrar.style.paddingBottom.value.value);
            var raiz = arbol ?? AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml").Instantiate();
            var r = raiz.Q("raiz");
            Assert.Less(r.IndexOf(raiz.Q("hueco-perfil")), r.IndexOf(raiz.Q("hueco-cuenta")), "La entrada, encima del perfil.");
            Assert.Less(r.IndexOf(raiz.Q("hueco-perfil")), r.IndexOf(raiz.Q("hueco-tipo-cuenta")));
        }

        // ───────────────────────── Adaptadores ─────────────────────────

        [Test]
        public void Firebase_ConfirmarConGoogle_EligeLaCuentaYReautentica()
        {
            auth = new AuthFalso { guardado = CuentasFalsas.Ana };
            var f = Firebase();
            Assert.IsTrue(f.Confirmar(null, CancellationToken.None).Result.Ok);
            Assert.AreEqual(1, selector.peticiones);
            Assert.AreEqual(("google", "token-secreto", (string)null), auth.confirmado);
            Assert.AreSame(CuentasFalsas.Ana, f.Usuario, "Confirmar no cambia la sesión.");
        }

        [Test]
        public void Firebase_ConfirmarConCorreo_SuCorreoYLaContrasena()
        {
            auth = new AuthFalso { guardado = Zoe };
            var f = Firebase();
            Assert.IsTrue(f.Confirmar("secreta123", CancellationToken.None).Result.Ok);
            Assert.AreEqual(0, selector.peticiones);
            Assert.AreEqual(("correo", "zoe@example.com", "secreta123"), auth.confirmado);
        }

        [TestCase("UserMismatch", true, ErroresCuenta.OtraCuenta)]
        [TestCase("WrongPassword", false, ErroresCuenta.NoCoinciden)]
        [TestCase("InvalidCredential", false, ErroresCuenta.NoCoinciden)]
        [TestCase("InvalidCredential", true, ErroresCuenta.Desconocido)]
        [TestCase("NetworkRequestFailed", false, ErroresCuenta.SinConexion)]
        [TestCase("TooManyRequests", false, ErroresCuenta.DemasiadosIntentos)]
        public void Firebase_ConfirmarFallido_SuCodigoYSigueLaSesion(string codigo, bool conGoogle, string esperado)
        {
            auth = new AuthFalso { guardado = conGoogle ? CuentasFalsas.Ana : Zoe, alConfirmar = () => Task.FromException(new FalloAuth(codigo)) };
            var f = Firebase();
            Assert.AreEqual(esperado, f.Confirmar("x", CancellationToken.None).Result.Error);
            Assert.IsNotNull(f.Usuario);
            Assert.AreEqual(0, auth.borradas);
        }

        [Test]
        public void Firebase_ConfirmarSinConexionOGoogleCancelado_NiSeIntenta()
        {
            auth = new AuthFalso { guardado = CuentasFalsas.Ana };
            var f = Firebase();
            conexion = false;
            Assert.AreEqual(ErroresCuenta.SinConexion, f.Confirmar(null, CancellationToken.None).Result.Error);
            Assert.AreEqual(0, selector.peticiones);
            conexion = true;
            selector.contestar = _ => Task.FromResult(new RespuestaGoogle(EstadoGoogle.Cancelada));
            Assert.AreEqual(ErroresCuenta.Cancelado, f.Confirmar(null, CancellationToken.None).Result.Error);
            Assert.IsNull(auth.confirmado.que);
        }

        [Test]
        public void Firebase_Borrar_SinSesionDespues()
        {
            auth = new AuthFalso { guardado = CuentasFalsas.Ana };
            var f = Firebase();
            Assert.IsTrue(f.Borrar(CancellationToken.None).Result.Ok);
            Assert.AreEqual(1, auth.borradas);
            Assert.IsNull(f.Usuario);
            auth.guardado = Zoe;
            auth.alCambiar();
            auth.alBorrar = () => Task.FromException(new FalloAuth("RequiresRecentLogin"));
            Assert.AreEqual(ErroresCuenta.Desconocido, f.Borrar(CancellationToken.None).Result.Error);
            Assert.AreSame(Zoe, f.Usuario);
        }

        [Test]
        public void Firebase_MismoUidOtraFoto_Cambia()
        {
            auth = new AuthFalso { guardado = ConFoto };
            var f = Firebase();
            int avisos = 0;
            f.Cambiado += () => avisos++;
            var otra = new UsuarioCuenta(ConFoto.Uid, ConFoto.Nombre, ConFoto.Correo, conGoogle: true, foto: "https://lh3.googleusercontent.com/a/nueva=s96-c");
            auth.guardado = otra;
            auth.alCambiar();
            Assert.AreEqual(1, avisos);
            Assert.AreEqual("https://lh3.googleusercontent.com/a/nueva=s96-c", f.Usuario.Foto);
            auth.guardado = new UsuarioCuenta(ConFoto.Uid, ConFoto.Nombre, ConFoto.Correo, conGoogle: true, foto: otra.Foto);
            auth.alCambiar();
            Assert.AreEqual(1, avisos, "Igual en todo: sin aviso.");
        }

        [Test]
        public void Firebase_LeeDeGoogleYLaFoto()
        {
            string cs = File.ReadAllText("Assets/Scripts/Adaptadores/Firebase/AccesoAuth.cs");
            StringAssert.Contains("ProviderId == ProveedorGoogle", cs);
            StringAssert.Contains("foto: u.PhotoUrl?.ToString()", cs);
            StringAssert.Contains("ReauthenticateAsync(credencial)", cs);
            StringAssert.Contains("EmailAuthProvider.GetCredential", cs);
            StringAssert.Contains("DeleteAsync()", cs);
            string firestore = File.ReadAllText("Assets/Scripts/Adaptadores/Firebase/AccesoFirestore.cs");
            int termina = firestore.IndexOf("TerminateAsync()", StringComparison.Ordinal);
            Assert.Greater(termina, 0);
            Assert.Greater(firestore.IndexOf("ClearPersistenceAsync()", StringComparison.Ordinal), termina, "Limpiar solo con la instancia parada.");
            StringAssert.Contains("ajustes.CacheSizeBytes = PreparacionFirebase.BytesCopia", firestore);
        }
    }

    /// <summary>
    /// El perfil en un panel del tamaño del Redmi (1080 × 2400 px a 2,75) y los toques repartidos por el panel, sin decirle
    /// a quién van (como PruebasGestosEnPanel); también con el texto al 200 %.
    /// </summary>
    public class PruebasPerfilEnPanel
    {
        GameObject objeto;
        RenderTexture textura;
        PanelSettings ajustes;
        VisualElement raiz;
        AlmacenEnMemoria almacen;
        CuentasFalsas google;
        ServicioCuentas cuentas;
        PantallaPerfil vista;

        class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        SynchronizationContext contextoAntes;

        [SetUp]
        public void Crear()
        {
            contextoAntes = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // las continuaciones (borrar), al momento
            Textos.Forzados = c => PrepararInterfaz.TextosEs[c];
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura;
            ajustes.scaleMode = PanelScaleMode.ConstantPixelSize;
            ajustes.scale = 2.75f;
            objeto = new GameObject("Panel del móvil");
            objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>();
            documento.panelSettings = ajustes;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true);
            raiz = documento.rootVisualElement;
            almacen = new AlmacenEnMemoria();
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente" });
            google = new CuentasFalsas();
            cuentas = new ServicioCuentas(google, null, new Preferencias(), (_, __) => Task.CompletedTask, almacen);
            google.Poner(CuentasFalsas.Ana);
            vista = new PantallaPerfil(cuentas, EntradaPerfil.DeLaCuenta);
            raiz.Q("hueco-perfil").Add(vista);
            Disponer();
        }

        [TearDown]
        public void Limpiar()
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes);
            textura.Release();
            Object.DestroyImmediate(textura);
            Textos.Forzados = null;
            EscalaFuente.Forzada = null;
            SynchronizationContext.SetSynchronizationContext(contextoAntes);
        }

        void Disponer()
        {
            var panel = raiz.panel;
            panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(panel, null);
        }

        void Dedo(EventType tipo, Vector2 punto)
        {
            var sistema = new Event { type = tipo, mousePosition = punto, button = 0, clickCount = 1, pointerType = UnityEngine.PointerType.Touch };
            using (EventBase e = tipo == EventType.MouseDown ? PointerDownEvent.GetPooled(sistema) : (EventBase)PointerUpEvent.GetPooled(sistema))
                raiz.panel.visualTree.SendEvent(e);
            Disponer();
        }

        void Tocar(VisualElement elemento)
        {
            var punto = elemento.worldBound.center;
            Dedo(EventType.MouseDown, punto);
            Dedo(EventType.MouseUp, punto);
        }

        [Test]
        public void ConElDedo_FilasPasosYBorrar()
        {
            Tocar(vista.FilaDe(ClavesTexto.PerfilCerrarSesion));
            Assert.AreEqual(VistaPerfil.CerrarSesion, vista.Vista);
            Tocar(vista.CancelarCerrar);
            Assert.AreEqual(VistaPerfil.Perfil, vista.Vista);
            Tocar(vista.FilaDe(ClavesTexto.PerfilBorrarCuenta));
            Assert.AreEqual(VistaPerfil.Borrar, vista.Vista);
            Tocar(vista.AtrasBorrar);
            Assert.AreEqual(VistaPerfil.Perfil, vista.Vista, "«‹» vuelve al perfil.");
            Tocar(vista.FilaDe(ClavesTexto.PerfilBorrarCuenta));
            Tocar(vista.Continuar);
            Assert.AreEqual(VistaPerfil.Confirmar, vista.Vista);
            Tocar(vista.BorrarCuenta);
            Assert.AreEqual(1, google.Borradas);
            Assert.IsNull(cuentas.Usuario);
            CollectionAssert.AreEqual(new[] { "usuarios/falsa" }, almacen.Borrados);
            vista.Actualizar(); // lo hace PantallaMapa al cambiar la sesión
            Assert.AreEqual(VistaPerfil.Perfil, vista.Vista, "Sin cuenta, el perfil con la invitación.");
        }

        [Test]
        public void ConElDedo_CerrarSesion()
        {
            Tocar(vista.FilaDe(ClavesTexto.PerfilCerrarSesion));
            Tocar(vista.ConfirmarCerrar);
            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, almacen.CopiasOlvidadas);
        }

        [Test]
        public void ConElTextoNormal_LasZonasLleganA48YElAvatarMide64()
        {
            Assert.AreEqual(1080f / 2.75f, vista.worldBound.width, 1f);
            foreach (var e in new VisualElement[] { vista.FilaDe(ClavesTexto.PerfilCerrarSesion), vista.FilaDe(ClavesTexto.PerfilBorrarCuenta) })
                Assert.GreaterOrEqual(e.worldBound.height, 55.5f, e.name);
            Assert.GreaterOrEqual(vista.BotonAtras.worldBound.height, 47.5f);
            Assert.AreEqual(64f, vista.Avatar.worldBound.width, 0.5f);
            Assert.AreEqual(64f, vista.Avatar.worldBound.height, 0.5f);
            foreach (var v in new[] { VistaPerfil.CerrarSesion, VistaPerfil.Borrar, VistaPerfil.Confirmar })
            {
                vista.Ir(VistaPerfil.Perfil);
                vista.Ir(v);
                Disponer();
                foreach (var b in vista.Query<Button>().ToList().Where(SeVeEnPantalla))
                    Assert.GreaterOrEqual(b.worldBound.height, 47.5f, $"{b.name} en {v}");
            }
            vista.Ir(VistaPerfil.Perfil);
            vista.Ir(VistaPerfil.Borrar);
            Disponer();
            float contenido = vista.ContenidoBorrar.contentContainer.layout.height, visto = vista.ContenidoBorrar.contentViewport.layout.height;
            Assert.LessOrEqual(contenido, visto + 0.5f, "El paso 1 cabe entero sin desplazar.");
            Assert.LessOrEqual(vista.CancelarBorrar.worldBound.yMax, raiz.worldBound.yMax + 0.5f);
        }

        // Dentro de las páginas a la vista (no las escondidas)
        bool SeVeEnPantalla(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        [TestCase(VistaPerfil.Perfil)]
        [TestCase(VistaPerfil.CerrarSesion)]
        [TestCase(VistaPerfil.Borrar)]
        [TestCase(VistaPerfil.Confirmar)]
        public void Al200_SinCortesYLoDeAbajoSeAlcanza(VistaPerfil v)
        {
            if (v == VistaPerfil.Confirmar)
            {
                vista.Ir(VistaPerfil.Borrar);
                cuentas.CancelarBorrado();
            }
            vista.Ir(v);
            EscalaFuente.Forzada = () => 2f;
            EscalaFuente.Aplicar(vista, 2f);
            Disponer();
            Disponer();
            var textos = vista.Query<Label>().ToList().Where(SeVeEnPantalla).Where(t => !string.IsNullOrEmpty(t.text) && t.contentRect.width > 0f).ToList();
            Assert.IsNotEmpty(textos);
            foreach (var t in textos)
            {
                var caja = t.contentRect;
                var necesita = t.MeasureTextSize(t.text, caja.width + 1f, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                Assert.LessOrEqual(necesita.y, caja.height + 1f, $"«{t.text}» no se corta.");
                foreach (var palabra in t.text.Split(' ', PantallaPerfil.Corte[0]))
                    Assert.LessOrEqual(t.MeasureTextSize(palabra, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x,
                        caja.width + 1f, $"«{palabra}» cabe a lo ancho.");
            }
            ScrollView pagina = v == VistaPerfil.Borrar ? vista.ContenidoBorrar : v == VistaPerfil.Confirmar ? vista.ContenidoConfirmar
                : v == VistaPerfil.Perfil ? vista.Contenido : null;
            VisualElement ultimo = v == VistaPerfil.Borrar ? vista.CancelarBorrar : v == VistaPerfil.Confirmar ? vista.CancelarConfirmar
                : v == VistaPerfil.Perfil ? (VisualElement)vista.FilaDe(ClavesTexto.PerfilBorrarCuenta) : vista.CancelarCerrar;
            if (pagina != null)
            {
                pagina.scrollOffset = new Vector2(0f, 100000f);
                Disponer();
                Assert.LessOrEqual(ultimo.worldBound.yMax, pagina.contentViewport.worldBound.yMax + 0.5f, "Desplazando, lo último se ve entero.");
            }
            Assert.LessOrEqual(ultimo.worldBound.yMax, raiz.worldBound.yMax + 0.5f, "Dentro de la pantalla.");
            if (v == VistaPerfil.Perfil || v == VistaPerfil.CerrarSesion)
            {
                Assert.AreEqual(64f, vista.Avatar.worldBound.width, 0.5f, "El avatar no encoge con el texto.");
                var icono = vista.FilaDe(ClavesTexto.PerfilBorrarCuenta).Icono.worldBound;
                Assert.AreEqual(22f, icono.width, 0.5f, "Ni el icono de la fila.");
                Assert.AreEqual(22f, icono.height, 0.5f);
            }
        }
    }
}
