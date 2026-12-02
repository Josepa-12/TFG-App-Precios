using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {

        /// <summary>
        /// Historia 3.3 (el correo, en CuentaCorreo), capturas "cuenta", "cuenta-error" y "cuenta-bienvenida" (y "-oscuro"), "cuenta-sesion" (y "-oscuro"
        /// y "-200": la letra cabe en el avatar y el toast no pisa los controles) y, con el texto al 200 %, "cuenta-200" y
        /// "cuenta-bienvenida-200". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %,
        /// también con 360 dp de ancho.
        /// </summary>
        IEnumerator Cuenta()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas que capturar."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var responder = cuentasCaptura.Responder;
            PonerTipoCaptura(conTipo: true, XpCaptura); // al entrar no se pregunta el tipo (sus capturas, en TipoDeCuenta)
            void Abrir(bool completa)
            {
                cuentas.AhoraNo();
                if (completa) { preferenciasCuenta.Borrar(ServicioCuentas.ClaveOfrecida); cuentas.Ofrecer(); }
                else AbrirEntradaCaptura();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { cuentas.AhoraNo(); tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Abrir(completa: false);
                    yield return new WaitForSeconds(0.7f);
                    ComprobarCuenta("hoja" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta" + sufijo);
                    cuentasCaptura.Responder = _ => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(ErroresCuenta.SinConexion));
                    pantalla.Cuenta?.PulsarEntrar();
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Cuenta == null || !pantalla.Cuenta.AvisoVisible) Debug.LogError("PriceMap: no se ve el error al entrar.");
                    ComprobarCuenta("error" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-error" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                    Abrir(completa: true);
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Cuenta == null || !pantalla.Cuenta.Completa) Debug.LogError("PriceMap: tras la bienvenida no sale la pantalla de la cuenta.");
                    ComprobarCuenta("pantalla completa" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-bienvenida" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                }
                cuentas.AhoraNo();
                if (pantalla.CuentaAbierta) Debug.LogError("PriceMap: «Ahora no» no cierra la cuenta.");
                tema.Alternar();

                // Entrar: la letra en el avatar y el toast
                cuentasCaptura.Responder = responder;
                foreach (var sufijo in new[] { "", "-oscuro", "-200" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); } // oscuro y otra vez claro
                    if (sufijo == "-200")
                    {
                        EscalaFuente.Forzada = () => 2f;
                        var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                        if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                        yield return new WaitForSeconds(0.5f);
                    }
                    // Sin los ajustes que subió la vuelta anterior: si no, al entrar la cuenta vuelve a poner su tema (3.6c)
                    PonerTipoCaptura(conTipo: true, XpCaptura);
                    Abrir(completa: false);
                    yield return new WaitForSeconds(0.5f);
                    pantalla.Cuenta?.PulsarEntrar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarSesion("sesión" + sufijo);
                    yield return Capturar("cuenta-sesion" + sufijo);
                    // Historia 4.11, parte 3: el anillo de nivel en la cápsula, ya sin el toast
                    yield return new WaitForSeconds(3.3f);
                    ComprobarSesion("anillo" + sufijo, conToast: false);
                    yield return Capturar("avatar-nivel" + sufijo);
                    cuentasCaptura.Poner(null);
                }

                // Con el texto del sistema al 200 %, en hoja (con su error) y a pantalla completa
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    cuentasCaptura.Responder = _ => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(ErroresCuenta.NoDisponible));
                    foreach (bool completa in new[] { false, true })
                    {
                        Abrir(completa);
                        yield return new WaitForSeconds(0.8f);
                        ComprobarCuenta($"{(completa ? "pantalla completa" : "hoja")} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        if (ancho == AnchoMovilDp) yield return Capturar(completa ? "cuenta-bienvenida-200" : "cuenta-200");
                        yield return new WaitForSeconds(0.5f);
                        pantalla.Cuenta?.PulsarEntrar();
                        yield return new WaitForSeconds(0.8f);
                        ComprobarCuenta($"error {(completa ? "a pantalla completa" : "en hoja")} al 200 % con {ancho:F0} dp", cabeEntera: false);
                    }
                }
            }
            finally
            {
                cuentas.AhoraNo();
                cuentasCaptura.Responder = responder;
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 3.3, parte 2: capturas "cuenta-correo" (y "-oscuro"), "cuenta-correo-entrar" con un error,
        /// "cuenta-correo-usado", "cuenta-correo-olvidada" (oscuro), "cuenta-correo-teclado" (con el campo enfocado) y, al
        /// 200 %, "cuenta-correo-200". En cada paso, que ningún texto se corta ni se sale y que los botones llegan a 48 dp;
        /// con el campo enfocado, que el botón principal queda en la mitad de arriba. Al 200 %, también con 360 dp de ancho.
        /// </summary>
        IEnumerator CuentaCorreo()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) yield break;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var responder = cuentasCaptura.ResponderCorreo;
            PonerTipoCaptura(conTipo: true); // al entrar no se pregunta el tipo
            void Fallar(string error) =>
                cuentasCaptura.ResponderCorreo = (_, __, ___) => System.Threading.Tasks.Task.FromResult(Resultado<UsuarioCuenta>.Fallo(error));
            void Abrir(PasoCuenta paso, string contrasena)
            {
                cuentas.AhoraNo();
                AbrirEntradaCaptura();
                cuentas.IrA(paso);
                var f = pantalla.Cuenta.Formulario;
                f.Correo.SetValueWithoutNotify("ana@example.com");
                f.Contrasena.SetValueWithoutNotify(contrasena);
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { cuentas.AhoraNo(); tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Abrir(PasoCuenta.Crear, "12345678");
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("crear" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Fallar(ErroresCuenta.NoCoinciden);
                    Abrir(PasoCuenta.Entrar, "12345");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("entrar con error" + sufijo, cabeEntera: true);
                    if (!pantalla.Cuenta.Formulario.CajaContrasena.ClassListContains(FormularioCuenta.ClaseMal)) Debug.LogError("PriceMap: el error de la contraseña no está junto a su campo.");
                    yield return Capturar("cuenta-correo-entrar" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Fallar(ErroresCuenta.CorreoUsado);
                    Abrir(PasoCuenta.Crear, "12345678");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarFormulario("correo usado" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo-usado" + sufijo);
                    yield return new WaitForSeconds(0.5f);

                    Abrir(PasoCuenta.Olvidada, "");
                    pantalla.Cuenta.Formulario.Enviar();
                    yield return new WaitForSeconds(0.7f);
                    if (!cuentas.Enviado) Debug.LogError("PriceMap: no sale el aviso del enlace enviado.");
                    ComprobarFormulario("enlace enviado" + sufijo, cabeEntera: true);
                    yield return Capturar("cuenta-correo-olvidada" + sufijo);
                    yield return new WaitForSeconds(0.5f);
                }
                cuentas.AhoraNo();
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el campo enfocado: los botones, debajo de los campos
                cuentasCaptura.ResponderCorreo = responder;
                Abrir(PasoCuenta.Crear, "12345678");
                yield return new WaitForSeconds(0.5f);
                pantalla.Cuenta.Formulario.Contrasena.Focus();
                yield return new WaitForSeconds(0.7f);
                var conTeclado = pantalla.Cuenta.Formulario;
                float mitad = conTeclado.worldBound.yMin + conTeclado.layout.height * (1f - FormularioCuenta.FraccionTeclado);
                if (!conTeclado.ConTeclado || conTeclado.Principal.worldBound.yMax > mitad)
                    Debug.LogError($"PriceMap: con el teclado ({conTeclado.ConTeclado}), el botón {conTeclado.Principal.worldBound} pasa de {mitad:F0}.");
                ComprobarFormulario("con el teclado", cabeEntera: false);
                yield return Capturar("cuenta-correo-teclado");
                yield return new WaitForSeconds(0.5f);

                // Con el texto del sistema al 200 %
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    foreach (var (paso, error) in new[] { (PasoCuenta.Crear, null), (PasoCuenta.Crear, ErroresCuenta.CorreoUsado),
                        (PasoCuenta.Crear, ErroresCuenta.NoDisponible), (PasoCuenta.Entrar, ErroresCuenta.NoCoinciden), (PasoCuenta.Olvidada, "") })
                    {
                        Abrir(paso, "12345678");
                        if (!string.IsNullOrEmpty(error)) Fallar(error);
                        if (error != null) pantalla.Cuenta.Formulario.Enviar();
                        yield return new WaitForSeconds(0.8f);
                        ComprobarFormulario($"{paso} {error} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        var f = pantalla.Cuenta.Formulario;
                        if (ancho == AnchoMovilDp && error == null) yield return Capturar("cuenta-correo-200");
                        if (ancho == AnchoMovilDp && error == ErroresCuenta.CorreoUsado) yield return Capturar("cuenta-correo-usado-200");
                        // Hasta el final: los botones se ven enteros
                        f.Pagina.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.3f);
                        if (f.Secundario.worldBound.yMax > f.Pagina.contentViewport.worldBound.yMax + 0.5f)
                            Debug.LogError($"PriceMap: {paso} {error} al 200 %: los botones no se ven ni desplazando ({f.Secundario.worldBound}).");
                        yield return new WaitForSeconds(0.2f);
                    }
                    cuentasCaptura.ResponderCorreo = responder;
                    Abrir(PasoCuenta.Crear, "12345678");
                    yield return new WaitForSeconds(0.5f);
                    pantalla.Cuenta.Formulario.Contrasena.Focus();
                    yield return new WaitForSeconds(0.7f);
                    var g = pantalla.Cuenta.Formulario;
                    float tope = g.worldBound.yMin + g.layout.height * (1f - FormularioCuenta.FraccionTeclado);
                    Debug.Log($"PriceMap: cuenta con correo al 200 % con el teclado y {ancho:F0} dp: botón {g.Principal.worldBound}, hasta {tope:F0}.");
                    g.Pagina.scrollOffset = new Vector2(0f, 100000f);
                    yield return new WaitForSeconds(0.3f);
                    if (g.Principal.worldBound.yMax > tope + 0.5f) Debug.LogError($"PriceMap: al 200 % el teclado tapa el botón incluso desplazando ({g.Principal.worldBound}, hasta {tope:F0}).");
                }

                // Entra: se cierra con su saludo
                Abrir(PasoCuenta.Crear, "12345678");
                pantalla.Cuenta.Formulario.Enviar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.CuentaAbierta || cuentas.Usuario == null) Debug.LogError("PriceMap: con correo no se entra.");
            }
            finally
            {
                cuentas.AhoraNo();
                cuentasCaptura.ResponderCorreo = responder;
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 3.4, parte 2: capturas "tipo-cuenta" (nada marcado), "tipo-cuenta-marcada" (con «Negocio») y sus "-oscuro" y,
        /// con el texto al 200 %, "tipo-cuenta-200". En cada una, que ningún texto se corta ni se sale y que los botones y las
        /// tarjetas llegan a 48 dp; al 200 %, también con 360 dp de ancho y desplazando hasta el final. Atrás cierra la sesión
        /// y «Continuar» la deja con su tipo y saluda.
        /// </summary>
        IEnumerator TipoDeCuenta()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para el tipo de cuenta."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            void Entrar()
            {
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false); // cuenta nueva
                AbrirEntradaCaptura();
                pantalla.Cuenta?.PulsarEntrar();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    Entrar();
                    yield return new WaitForSeconds(0.7f);
                    if (!pantalla.TipoCuentaAbierta) { Debug.LogError("PriceMap: al entrar con una cuenta nueva no sale el tipo de cuenta."); yield break; }
                    if (pantalla.Toast.Visible) Debug.LogError("PriceMap: el saludo se ve con el tipo de cuenta delante.");
                    ComprobarTipoCuenta("sin marcar" + sufijo, cabeEntera: true);
                    yield return Capturar("tipo-cuenta" + sufijo);
                    pantalla.VistaTipoCuenta.Marcar(TipoCuenta.Negocio);
                    yield return new WaitForSeconds(0.5f);
                    ComprobarTipoCuenta("negocio" + sufijo, cabeEntera: true);
                    yield return Capturar("tipo-cuenta-marcada" + sufijo);
                    pantalla.Atras();
                    yield return new WaitForSeconds(0.5f);
                    if (pantalla.TipoCuentaAbierta || cuentas.Usuario != null) Debug.LogError("PriceMap: atrás no cierra la sesión en el tipo de cuenta.");
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // «Continuar»: con su tipo y el saludo
                Entrar();
                yield return new WaitForSeconds(0.5f);
                pantalla.VistaTipoCuenta?.PulsarContinuar();
                if (!pantalla.TipoCuentaAbierta) Debug.LogError("PriceMap: «Continuar» sin marca ha hecho algo.");
                pantalla.VistaTipoCuenta?.Marcar(TipoCuenta.Cliente);
                pantalla.VistaTipoCuenta?.PulsarContinuar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.TipoCuentaAbierta || cuentas.Tipo != TipoCuenta.Cliente || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras «Continuar», abierta {pantalla.TipoCuentaAbierta}, tipo {cuentas.Tipo}, saludo {pantalla.Toast.Visible}.");
                cuentasCaptura.Poner(null);

                // Con el texto del sistema al 200 %: la página se desplaza y lo de abajo se ve entero
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    Entrar();
                    yield return new WaitForSeconds(0.8f);
                    var vista = pantalla.VistaTipoCuenta;
                    if (vista == null) { Debug.LogError("PriceMap: al 200 % no sale el tipo de cuenta."); break; }
                    vista.Marcar(TipoCuenta.Negocio);
                    yield return new WaitForSeconds(0.4f);
                    ComprobarTipoCuenta($"al 200 % con {ancho:F0} dp", cabeEntera: false);
                    if (ancho == AnchoMovilDp) yield return Capturar("tipo-cuenta-200");
                    vista.Pagina.scrollOffset = new Vector2(0f, 100000f);
                    yield return new WaitForSeconds(0.3f);
                    if (vista.Negocio.worldBound.yMax > vista.Pagina.contentViewport.worldBound.yMax + 0.5f)
                        Debug.LogError($"PriceMap: al 200 % con {ancho:F0} dp, «Negocio» no se ve ni desplazando ({vista.Negocio.worldBound}).");
                    pantalla.Atras();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                if (pantalla.TipoCuentaAbierta) cuentas.CancelarEleccion();
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Sin sesión, el avatar abre el perfil (historia 3.5) y su «Entrar o crear cuenta», la hoja de la cuenta.</summary>
        void AbrirEntradaCaptura()
        {
            pantalla.TocarAvatar();
            pantalla.Perfil?.PulsarEntrar();
        }

        /// <summary>
        /// Historia 3.5, parte 1: capturas "perfil-sin-cuenta", "perfil" (con cuenta de cliente), "perfil-cerrar", "perfil-borrar-1"
        /// y "perfil-borrar-2" (Google), con sus "-oscuro"; "perfil-borrar-2-correo" (con la contraseña mala) y, con el texto al
        /// 200 %, "perfil-200". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %,
        /// también con 360 dp de ancho y en cada paso. Cerrar sesión y borrar dejan la app sin cuenta con su aviso.
        /// </summary>
        IEnumerator Perfil()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para el perfil."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var confirmar = cuentasCaptura.ResponderConfirmar;
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            var anaConCorreo = new UsuarioCuenta(ana.Uid, ana.Nombre, ana.Correo); // la misma, con correo y contraseña
            void Entrar(UsuarioCuenta usuario)
            {
                PonerTipoCaptura(conTipo: true, XpCaptura);
                if (cuentas.Usuario != usuario) cuentasCaptura.Poner(usuario);
            }
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    // Sin cuenta: la invitación
                    if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.7f);
                    if (!pantalla.PerfilAbierto) { Debug.LogError("PriceMap: el avatar no abre el perfil."); yield break; }
                    ComprobarPerfil("sin cuenta" + sufijo, cabeEntera: true);
                    yield return Capturar("perfil-sin-cuenta" + sufijo);
                    Cerrar();

                    // Con cuenta de cliente, sus pasos
                    Entrar(ana);
                    yield return new WaitForSeconds(0.3f);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.7f);
                    ComprobarPerfil("con cuenta" + sufijo, cabeEntera: true);
                    yield return Capturar("perfil" + sufijo);
                    foreach (var (paso, nombre) in new[] { (VistaPerfil.CerrarSesion, "perfil-cerrar"), (VistaPerfil.Borrar, "perfil-borrar-1"), (VistaPerfil.Confirmar, "perfil-borrar-2") })
                    {
                        if (paso != VistaPerfil.Confirmar) pantalla.Perfil.Ir(VistaPerfil.Perfil);
                        pantalla.Perfil.Ir(paso);
                        yield return new WaitForSeconds(0.6f);
                        ComprobarPerfil(paso + sufijo, cabeEntera: true);
                        yield return Capturar(nombre + sufijo);
                    }
                    Cerrar();
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con correo: la contraseña y su error
                cuentasCaptura.ResponderConfirmar = (_, __) => System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.NoCoinciden));
                Entrar(anaConCorreo);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Borrar);
                pantalla.Perfil.Ir(VistaPerfil.Confirmar);
                pantalla.Perfil.Contrasena.SetValueWithoutNotify("12345678");
                pantalla.Perfil.PulsarBorrar();
                yield return new WaitForSeconds(0.7f);
                if (!pantalla.Perfil.Aviso.text.Contains("contraseña")) Debug.LogError("PriceMap: no se ve el error de la contraseña al borrar.");
                ComprobarPerfil("correo con error", cabeEntera: true);
                yield return Capturar("perfil-borrar-2-correo");
                cuentasCaptura.ResponderConfirmar = confirmar;
                Cerrar();

                // Cerrar sesión y borrar: sin cuenta y con su aviso
                Entrar(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.CerrarSesion);
                pantalla.Perfil.PulsarCerrarSesion();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PerfilAbierto || cuentas.Usuario != null || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras cerrar sesión, perfil {pantalla.PerfilAbierto}, sesión {cuentas.Usuario != null}, aviso {pantalla.Toast.Visible}.");
                Entrar(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Borrar);
                pantalla.Perfil.Ir(VistaPerfil.Confirmar);
                pantalla.Perfil.PulsarBorrar();
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PerfilAbierto || cuentas.Usuario != null || almacenCaptura.Borrados.Count == 0 || !pantalla.Toast.Visible)
                    Debug.LogError($"PriceMap: tras borrar, perfil {pantalla.PerfilAbierto}, sesión {cuentas.Usuario != null}, borrados {almacenCaptura.Borrados.Count}, aviso {pantalla.Toast.Visible}.");
                yield return new WaitForSeconds(0.5f);

                // Con el texto del sistema al 200 %: cada paso se desplaza y lo de abajo se ve entero
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    Entrar(anaConCorreo);
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.8f);
                    ComprobarPerfil($"al 200 % con {ancho:F0} dp", cabeEntera: false);
                    if (ancho == AnchoMovilDp) yield return Capturar("perfil-200");
                    foreach (var paso in new[] { VistaPerfil.CerrarSesion, VistaPerfil.Borrar, VistaPerfil.Confirmar })
                    {
                        if (paso != VistaPerfil.Confirmar) pantalla.Perfil.Ir(VistaPerfil.Perfil);
                        pantalla.Perfil.Ir(paso);
                        yield return new WaitForSeconds(0.5f);
                        ComprobarPerfil($"{paso} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        var pagina = paso == VistaPerfil.Borrar ? pantalla.Perfil.ContenidoBorrar : paso == VistaPerfil.Confirmar ? pantalla.Perfil.ContenidoConfirmar : null;
                        VisualElement ultimo = paso == VistaPerfil.Borrar ? pantalla.Perfil.CancelarBorrar
                            : paso == VistaPerfil.Confirmar ? pantalla.Perfil.CancelarConfirmar : pantalla.Perfil.CancelarCerrar;
                        if (pagina != null) pagina.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.3f);
                        float tope = pagina != null ? pagina.contentViewport.worldBound.yMax : pantalla.Perfil.worldBound.yMax;
                        if (ultimo.worldBound.yMax > tope + 0.5f)
                            Debug.LogError($"PriceMap: {paso} al 200 % con {ancho:F0} dp: «Cancelar» no se ve ni desplazando ({ultimo.worldBound}).");
                    }
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                cuentasCaptura.ResponderConfirmar = confirmar;
                cuentas.AhoraNo();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Los textos y botones del perfil a la vista (RevisarTextos), todo dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarPerfil(string caso, bool cabeEntera)
        {
            var vista = pantalla.Perfil;
            if (vista == null) { Debug.LogError($"PriceMap: el perfil ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var pagina = vista.Vista == VistaPerfil.Borrar ? vista.ContenidoBorrar : vista.Vista == VistaPerfil.Confirmar ? vista.ContenidoConfirmar : vista.Contenido;
            float contenido = pagina.contentContainer.layout.height, visto = pagina.contentViewport.layout.height;
            if (visto < 100f) Mal($"la página solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            if (vista.Vista == VistaPerfil.CerrarSesion && vista.CancelarCerrar.worldBound.yMax > vista.worldBound.yMax + 0.5f) Mal("«Cancelar» de la hoja se sale");
            if (Mathf.Abs(vista.Avatar.worldBound.width - 64f) > 1f && vista.Cabecera.resolvedStyle.display == DisplayStyle.Flex && vista.Vista == VistaPerfil.Perfil)
                Mal($"el avatar mide {vista.Avatar.worldBound.size}");
            // Historia 4.11, parte 3: el cliente con progreso ve el anillo, la insignia dentro de la tarjeta y la línea de nivel
            if (pantalla.NivelCuenta is Nivel n && vista.Vista == VistaPerfil.Perfil && vista.Cabecera.resolvedStyle.display == DisplayStyle.Flex)
            {
                if (vista.InsigniaNivel.text != n.Numero.ToString() || vista.NivelTexto.resolvedStyle.display != DisplayStyle.Flex)
                    Mal($"no se ve el nivel {n} (insignia \"{vista.InsigniaNivel.text}\", línea \"{vista.NivelTexto.text}\")");
                var tarjeta = vista.Cabecera.worldBound;
                var insignia = vista.InsigniaNivel.worldBound;
                if (insignia.xMax > tarjeta.xMax + 0.5f || insignia.yMax > tarjeta.yMax + 0.5f) Mal($"la insignia {insignia} se sale de {tarjeta}");
                Debug.Log($"PriceMap: perfil ({caso}): {n}, anillo {vista.Anillo.Fraccion:P0}, «{vista.NivelTexto.text}», TalkBack «{vista.TextoCabecera}»");
            }
            Debug.Log($"PriceMap: perfil ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el perfil ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos, tarjetas y botones del tipo de cuenta (RevisarTextos), el pie dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarTipoCuenta(string caso, bool cabeEntera)
        {
            var vista = pantalla.VistaTipoCuenta;
            if (vista == null) { Debug.LogError($"PriceMap: el tipo de cuenta ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            if (vista.Continuar.worldBound.yMax > vista.worldBound.yMax + 0.5f) Mal($"«Continuar» se sale ({vista.Continuar.worldBound})");
            if (visto < 100f) Mal($"la página solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            // Los iconos y los círculos no encogen con el texto grande (1 dp de margen: con 360 dp de ancho el dp no cae en
            // píxel entero y el redondeo los mueve hasta 0,9 dp)
            foreach (var (e, lado) in new (VisualElement, float)[]
            {
                (vista.Cliente.Icono, 52f), (vista.Cliente.Glifo, 26f), (vista.Cliente.Anillo, 24f),
                (vista.Negocio.Icono, 52f), (vista.Negocio.Glifo, 26f), (vista.Negocio.Anillo, 24f), (vista.Info, 20f),
            })
                if (Mathf.Abs(e.worldBound.width - lado) > 1f || Mathf.Abs(e.worldBound.height - lado) > 1f) Mal($"{e.name} mide {e.worldBound.size} y no {lado}");
            Debug.Log($"PriceMap: tipo de cuenta ({caso}): icono {vista.Cliente.Glifo.worldBound.size}, info {vista.Info.worldBound.size}, círculo {vista.Cliente.Anillo.worldBound.size}");
            Debug.Log($"PriceMap: tipo de cuenta ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el tipo de cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>Los textos y botones del formulario a la vista (RevisarTextos) y, si toca, todo sin desplazar.</summary>
        void ComprobarFormulario(string caso, bool cabeEntera)
        {
            var vista = pantalla.Cuenta?.Formulario;
            if (vista == null) { Debug.LogError($"PriceMap: el formulario de la cuenta ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            var zona = vista.parent.worldBound;
            if (vista.worldBound.yMax > zona.yMax + 0.5f || vista.worldBound.yMin < zona.yMin - 0.5f) Mal($"{vista.worldBound} se sale de {zona}");
            foreach (var c in new VisualElement[] { vista.CajaCorreo, vista.CajaContrasena, vista.BotonAtras })
                if (c.worldBound.height > 0f && c.worldBound.height < 47f) Mal( // medio píxel de redondeo
                    $"{c.name} mide {c.worldBound}");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"el contenido mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: cuenta con correo ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el formulario de la cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
        }

        /// <summary>
        /// Recién entrado: se ve el toast, sin pisar ni la columna de controles ni la píldora; la letra cabe en el círculo del
        /// avatar (la mayúscula, 0,7 del tamaño de letra de alto) y su zona llega a 48 dp.
        /// </summary>
        void ComprobarSesion(string caso, bool conToast = true)
        {
            var toast = pantalla.Toast;
            var buscador = pantalla.Buscador;
            var letra = buscador.Inicial;
            if (pantalla.CuentaAbierta || toast.Visible != conToast || letra.text != "A")
                Debug.LogError($"PriceMap: al entrar ({caso}), cuenta abierta {pantalla.CuentaAbierta}, toast visible {toast.Visible}, letra \"{letra.text}\".");
            var caja = toast.Texto.worldBound;
            var columna = pantalla.GetComponent<UIDocument>().rootVisualElement.Q("pila-derecha").worldBound;
            var pildora = pantalla.Pildora.worldBound;
            if (conToast && (caja.Overlaps(columna) || caja.Overlaps(pildora)))
                Debug.LogError($"PriceMap: el toast ({caso}) {caja} pisa la columna {columna} o la píldora {pildora}.");
            // Con el anillo de nivel (historia 4.11, parte 3) la letra va encogida en el disco de 30 dp
            float escala = letra.resolvedStyle.scale.value.x;
            float ancho = letra.MeasureTextSize(letra.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * escala;
            float alto = letra.resolvedStyle.fontSize * 0.7f * escala;
            var circulo = buscador.Avatar.worldBound;
            var nivel = buscador.NivelAvatar;
            float radio = nivel != null ? 15f : circulo.width / 2f;
            float descentrada = (letra.worldBound.center - circulo.center).magnitude;
            if (Mathf.Sqrt(ancho * ancho + alto * alto) / 2f + descentrada > radio)
                Debug.LogError($"PriceMap: la letra del avatar ({caso}) mide {ancho:F1} x {alto:F1} dp, a {descentrada:F1} del centro, y no cabe en {radio} dp de radio.");
            var zona = buscador.ZonaAvatar.worldBound;
            if (zona.width < 47.5f || zona.height < 47.5f) Debug.LogError($"PriceMap: la zona del avatar ({caso}) no llega a 48 dp: {zona}.");
            if (Mathf.Abs(circulo.width - 40f) > 0.5f || Mathf.Abs(circulo.height - 40f) > 0.5f) Debug.LogError($"PriceMap: el avatar ({caso}) mide {circulo.size} y no 40 dp.");
            if (pantalla.NivelCuenta != null)
            {
                // Cliente con progreso: anillo e insignia, sin que la cápsula los recorte
                var insignia = buscador.InsigniaNivel;
                var interior = buscador.Interior.worldBound;
                if (nivel == null || insignia.resolvedStyle.display != DisplayStyle.Flex || insignia.text != nivel.Value.Numero.ToString())
                    Debug.LogError($"PriceMap: el avatar ({caso}) no enseña el nivel: {nivel}, insignia \"{insignia.text}\".");
                else if (insignia.worldBound.xMax > interior.xMax + 0.5f || insignia.worldBound.yMax > interior.yMax + 0.5f)
                    Debug.LogError($"PriceMap: la insignia ({caso}) {insignia.worldBound} se sale de la cápsula {interior}.");
                Debug.Log($"PriceMap: anillo ({caso}): {nivel}, {buscador.Anillo.Fraccion:P0}, insignia {insignia.worldBound}.");
            }
            Debug.Log($"PriceMap: cuenta ({caso}): toast \"{toast.Texto.text}\" en {caja}; columna {columna}; píldora {pildora}; " +
                      $"letra {ancho:F1} x {alto:F1} dp en {circulo}; zona {zona}");
        }

        /// <summary>Los textos y botones de la cuenta (RevisarTextos), todo dentro de la pantalla y, si toca, sin desplazar.</summary>
        void ComprobarCuenta(string caso, bool cabeEntera)
        {
            var vista = pantalla.Cuenta;
            if (vista == null) { Debug.LogError($"PriceMap: la cuenta ({caso}) no está abierta."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            float contenido = vista.Pagina.contentContainer.layout.height, visto = vista.Pagina.contentViewport.layout.height;
            var tarjeta = vista.Tarjeta.worldBound;
            if (tarjeta.yMin < vista.worldBound.yMin - 0.5f || tarjeta.yMax > vista.worldBound.yMax + 0.5f) Mal($"la tarjeta {tarjeta} se sale de {vista.worldBound}");
            if (vista.AhoraNo.worldBound.yMax > tarjeta.yMax + 0.5f) Mal("«Ahora no» se sale");
            if (visto < 60f) Mal($"el texto solo tiene {visto:F0} dp");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"el texto mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: cuenta ({caso}): {textos} textos; contenido {contenido:F0} en {visto:F0} dp; tarjeta {tarjeta}; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la cuenta ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
