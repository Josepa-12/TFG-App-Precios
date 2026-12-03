using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>El perfil, cerrar sesión y borrar la cuenta (historia 3.5, parte 1), y la foto de la cuenta en los avatares.</summary>
    public partial class PantallaMapa
    {
        readonly List<EntradaPerfil> entradasPerfil = new List<EntradaPerfil>(EntradaPerfil.DeLaCuenta);
        PantallaPerfil vistaPerfil;            // a la vista; null si no
        VisualElement origenPerfil;            // dónde estaba el foco al abrirlo
        // Lo que se enseñó la última vez del borrado
        bool borrandoVisto;
        int fallosBorradoVistos;
        Texture2D fotoCuenta;                  // la foto de la cuenta ya decodificada; null sin ella (la inicial)

        /// <summary>El perfil está a la vista.</summary>
        public bool PerfilAbierto => vistaPerfil != null;

        /// <summary>El perfil; null si no está a la vista.</summary>
        public PantallaPerfil Perfil => vistaPerfil;

        /// <summary>La foto de la cuenta que se enseña en los avatares; null sin ella.</summary>
        public Texture2D FotoCuenta => fotoCuenta;

        /// <summary>Las filas del perfil: las de la cuenta y las que registren otras épicas.</summary>
        public IReadOnlyList<EntradaPerfil> EntradasPerfil => entradasPerfil;

        /// <summary>Añade una fila al perfil (otras épicas: tienda, actividad…); sale la próxima vez que se abra.</summary>
        public void RegistrarEntradaPerfil(EntradaPerfil entrada)
        {
            if (entrada == null) throw new ArgumentNullException(nameof(entrada));
            entradasPerfil.Add(entrada);
        }

        void CrearPerfil()
        {
            cuentas.TipoCambiado += AlCambiarSesionPerfil; // el tipo llega o se va con la sesión
            cuentas.FotoCambiada += AlCambiarFoto;
            cuentas.BorradoCambiado += AlCambiarBorrado;
            cuentas.CuentaBorrada += AlBorrarCuenta;
            AlCambiarFoto(); // la que ya hubiera
        }

        void OlvidarPerfil()
        {
            cuentas.TipoCambiado -= AlCambiarSesionPerfil;
            SoltarProgresoAvatar();
            cuentas.FotoCambiada -= AlCambiarFoto;
            cuentas.BorradoCambiado -= AlCambiarBorrado;
            cuentas.CuentaBorrada -= AlBorrarCuenta;
            vistaPerfil?.VaciarContrasena();
            if (fotoCuenta != null) Destroy(fotoCuenta);
            fotoCuenta = null;
        }

        // Opaco, a pantalla completa y encima de todo menos la entrada, el tipo de cuenta y la bienvenida; modal exclusivo y
        // el foco en su título. El toast se quita
        void AbrirPerfil()
        {
            if (raiz == null || vistaPerfil != null) return;
            origenPerfil = buscador != null && buscador.Visible ? buscador.ZonaAvatar : accesibilidad.UltimoFoco;
            if (MenuAbierto) Cerrar(enfocar: false, porNavegacion: false);
            if (FilaVozAbierta) CerrarFilaVoz();
            PlegarBuscadorPorOtraVentana();
            toast?.Ocultar();
            vistaPerfil = new PantallaPerfil(cuentas, entradasPerfil);
            vistaPerfil.PonerFoto(fotoCuenta);
            vistaPerfil.PonerNivel(NivelCuenta, sinAnimar: true); // al abrir ya está donde toca
            vistaPerfil.PonerReputacion(AportesCuenta);
            (raiz.Q("hueco-perfil") ?? raiz).Add(vistaPerfil);
            foreach (var c in vistaPerfil.Controles())
            {
                var control = c;
                var vista = vistaPerfil;
                Func<bool> visible = () => vista == vistaPerfil && control.Visible();
                Action alEnfocar = () => vista.DesplazarHasta(control.Elemento);
                if (control.Accion == null)
                    accesibilidad.Texto(control.Elemento, control.Etiqueta, visible, enModal: true, grupo: vista, alEnfocar: alEnfocar);
                else
                    accesibilidad.Boton(control.Elemento, control.Etiqueta, control.Accion, control.Valor, visible, control.Seleccionado,
                        enModal: true, grupo: vista, alEnfocar: alEnfocar);
            }
            vistaPerfil.EntrarPulsado += EntrarDesdePerfil;
            vistaPerfil.CerrarSesionPulsado += CerrarSesionDesdePerfil;
            vistaPerfil.Volver += VolverDelPerfil;
            vistaPerfil.VistaCambiada += AlCambiarVistaPerfil;
            vistaPerfil.EtiquetaCambiada += accesibilidad.RefrescarEtiqueta;
            AnotarBorrado();
            AjustarZonaPerfil();
            accesibilidad.Exclusivo = vistaPerfil;
            ModalNuevo();
            accesibilidad.PedirFoco(vistaPerfil.Titulo);
        }

        void AnotarBorrado()
        {
            borrandoVisto = cuentas.Borrando;
            fallosBorradoVistos = cuentas.FallosBorrado;
        }

        // Otra vista (hoja, paso 1 o 2): TalkBack la recorre y el foco va a su título; al volver al perfil, a la fila de donde salió
        void AlCambiarVistaPerfil()
        {
            var vista = vistaPerfil;
            if (vista == null) return;
            accesibilidad.Reconstruir();
            switch (vista.Vista)
            {
                case VistaPerfil.Perfil:
                    if (desdeReputacion && vista.Reputacion.style.display.value != DisplayStyle.None)
                    {
                        desdeReputacion = false;
                        accesibilidad.PedirFoco(vista.Reputacion);
                        break;
                    }
                    desdeReputacion = false;
                    var desde = vista.FilaDe(filaOrigenPerfil);
                    accesibilidad.PedirFoco(desde != null && desde.style.display.value != DisplayStyle.None ? (VisualElement)desde : vista.Titulo);
                    break;
                case VistaPerfil.CerrarSesion:
                    filaOrigenPerfil = ClavesTexto.PerfilCerrarSesion;
                    accesibilidad.PedirFoco(vista.TituloVisto);
                    break;
                case VistaPerfil.Reputacion:
                    desdeReputacion = true; // al volver, el foco va a la etiqueta
                    accesibilidad.PedirFoco(vista.TituloVisto);
                    break;
                default:
                    filaOrigenPerfil = ClavesTexto.PerfilBorrarCuenta;
                    accesibilidad.PedirFoco(vista.TituloVisto);
                    break;
            }
        }

        bool desdeReputacion; // se salió del perfil por la etiqueta de la reputación (historia 5.4)
        string filaOrigenPerfil; // la fila desde la que se salió del perfil (al volver, el foco va a ella)

        // Empieza a borrar: cambia el botón y TalkBack lo dice. Acaba con un error: el foco al botón con el error. La sesión
        // no cambia (cancelado): sin aviso
        void AlCambiarBorrado()
        {
            var vista = vistaPerfil;
            bool empieza = !borrandoVisto && cuentas.Borrando;
            bool falla = fallosBorradoVistos != cuentas.FallosBorrado;
            AnotarBorrado();
            if (vista == null) return;
            vista.Actualizar();
            if (empieza)
            {
                accesibilidad.RefrescarEtiqueta(vista.BorrarCuenta);
                AccesibilidadPantalla.Anunciar(vista.BorrarCuenta.text);
                return;
            }
            accesibilidad.Reconstruir();
            if (falla) accesibilidad.PedirFoco(vista.BorrarCuenta, anuncio: vista.Aviso.text);
        }

        // «Entrar o crear cuenta»: se quita el perfil y sale la hoja de la cuenta; al cerrarla, el foco vuelve al avatar
        void EntrarDesdePerfil()
        {
            if (vistaPerfil == null || cuentas.Usuario != null) return;
            CerrarPerfil(enfocar: false);
            origenCuenta = buscador != null && buscador.Visible ? buscador.ZonaAvatar : null;
            cuentas.Abrir();
        }

        void VolverDelPerfil() => CerrarPerfil();

        // Se quita; el foco va a donde estaba (el avatar) y TalkBack dice el aviso si lo hay
        void CerrarPerfil(bool enfocar = true, string aviso = null)
        {
            if (vistaPerfil == null) return;
            CerrarAjustes(enfocar: false); // Ajustes va encima del perfil: se va con él
            CerrarTienda(enfocar: false);  // y la tienda (historia 5.1b)
            CerrarActividad(enfocar: false); // y «Tu actividad» (historia 6.1)
            CerrarPanelNegocio(enfocar: false); // y «Mi negocio» (historia 8.5)
            var vista = vistaPerfil;
            var origen = origenPerfil;
            vistaPerfil = null;
            // El toast de una compra rechazada (5.1b) subió encima del perfil: vuelve a su sitio
            if (RecompensaVista == null && raiz != null) zonaSeguraToast?.PlaceBehind(raiz.Q("hueco-explicacion"));
            origenPerfil = null;
            filaOrigenPerfil = null;
            desdeReputacion = false; // si se cerró con la hoja de la reputación abierta, la próxima apertura no enfoca la etiqueta
            vista.EntrarPulsado -= EntrarDesdePerfil;
            vista.CerrarSesionPulsado -= CerrarSesionDesdePerfil;
            vista.Volver -= VolverDelPerfil;
            vista.VistaCambiada -= AlCambiarVistaPerfil;
            vista.EtiquetaCambiada -= accesibilidad.RefrescarEtiqueta;
            vista.VaciarContrasena();
            cuentas.CancelarBorrado(); // la confirmación en curso se cancela y el error se olvida (si ya borra, llega al final)
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista);
            accesibilidad.Exclusivo = null;
            if (FichaAbierta || ModalUbicacionAbierta) accesibilidad.Reconstruir(); // sigue siendo modal, la de debajo
            else accesibilidad.Modal = false;
            if (aviso != null) PonerToast(aviso);
            if (enfocar)
            {
                if (LlegadaVisible) EnfocarLlegada();
                else accesibilidad.PedirFoco(origen ?? (VisualElement)botonUbicacion, anuncio: aviso);
            }
            AjustarTipoCuenta(); // una cuenta sin tipo que esperaba a que se cerrara
            AbrirSiToca();       // un enlace compartido que se ha resuelto con él delante
        }

        // La sesión ha cambiado: con el perfil delante, cerrar sesión lo quita con su aviso; si llega otra (la guardada), se
        // enseña la suya. El borrado se cierra en AlBorrarCuenta
        void AlCambiarSesionPerfil()
        {
            SeguirProgresoAvatar(); // con la sesión o el tipo llega (o se va) el nivel de un cliente; también TalkBack del avatar
            var vista = vistaPerfil;
            if (vista == null) return;
            if (cuentas.Usuario == null && cerrandoSesion)
            {
                cerrandoSesion = false;
                CerrarPerfil(aviso: Textos.T(ClavesTexto.PerfilSesionCerrada));
                return;
            }
            var antes = vista.Vista;
            vista.Actualizar();
            accesibilidad.Reconstruir();
            if (vista.Vista != antes) accesibilidad.PedirFoco(vista.TituloVisto); // la sesión se ha ido con un paso delante
        }

        bool cerrandoSesion; // se ha pulsado «Cerrar sesión» en la hoja (el aviso es suyo)

        // «Cerrar sesión» en la hoja del perfil: se sigue sin cuenta, se quita el perfil y sale el aviso
        void CerrarSesionDesdePerfil()
        {
            if (vistaPerfil == null || cuentas.Usuario == null) return;
            cerrandoSesion = true;
            cuentas.CerrarSesion();
            cerrandoSesion = false;
        }

        // Borrada: fuera el perfil y el aviso
        void AlBorrarCuenta()
        {
            if (vistaPerfil != null) CerrarPerfil(aviso: Textos.T(ClavesTexto.PerfilCuentaBorrada));
            else MostrarToast(Textos.T(ClavesTexto.PerfilCuentaBorrada));
        }

        // La foto llega (o se va): se decodifica una vez y va a los dos avatares; si no se entiende, la inicial
        void AlCambiarFoto()
        {
            var anterior = fotoCuenta;
            fotoCuenta = null;
            var bytes = cuentas.Foto;
            if (bytes != null && bytes.Length > 0)
            {
                var textura = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "foto-cuenta", wrapMode = TextureWrapMode.Clamp };
                if (ImageConversion.LoadImage(textura, bytes, markNonReadable: true)) fotoCuenta = textura;
                else
                {
                    Destroy(textura);
                    Debug.LogWarning("PriceMap: la foto de la cuenta no es una imagen; queda la inicial.");
                }
            }
            buscador?.PonerFoto(fotoCuenta);
            vistaPerfil?.PonerFoto(fotoCuenta);
            if (anterior != null) Destroy(anterior);
        }

        // ── Anillo de nivel en los avatares (historia 4.11, parte 3) ──

        ServicioProgreso progresoAvatar; // el que se escucha (lo crea Arranque; en algunas pruebas no hay)

        /// <summary>El nivel que enseñan los avatares: el de un cliente con sesión; null sin sesión, sin tipo o negocio.</summary>
        public Nivel? NivelCuenta =>
            cuentas?.Usuario != null && cuentas.EsCliente && cuentas.Progreso != null ? cuentas.Progreso.Nivel : (Nivel?)null;

        /// <summary>Aportes de precio que cuentan para la reputación (historia 5.4): solo un cliente con sesión; null en otro caso.</summary>
        public long? AportesCuenta =>
            cuentas?.Usuario != null && cuentas.EsCliente && cuentas.Progreso != null ? cuentas.Progreso.Aportes : (long?)null;

        // Se engancha al progreso de la cuenta (puede cambiar de instancia) y pinta los dos avatares
        void SeguirProgresoAvatar()
        {
            var actual = cuentas?.Progreso;
            if (actual != progresoAvatar)
            {
                SoltarProgresoAvatar();
                progresoAvatar = actual;
                if (actual != null) actual.Cambiado += PintarNivelAvatar;
            }
            PintarNivelAvatar();
            SeguirCosmeticos(); // lo equipado en la tienda, en el mapa (historia 5.2)
        }

        void SoltarProgresoAvatar()
        {
            if (progresoAvatar != null) progresoAvatar.Cambiado -= PintarNivelAvatar;
            progresoAvatar = null;
            SoltarCosmeticos();
        }

        void PintarNivelAvatar()
        {
            var nivel = NivelCuenta;
            bool sinAnimar = AnimacionesQuitadasAhora();
            if (buscador != null)
            {
                buscador.PonerNivel(nivel, sinAnimar);
                accesibilidad.RefrescarEtiqueta(buscador.ZonaAvatar);
            }
            if (vistaPerfil != null)
            {
                vistaPerfil.PonerNivel(nivel, sinAnimar);
                accesibilidad.RefrescarEtiqueta(vistaPerfil.Cabecera);
                vistaPerfil.PonerReputacion(AportesCuenta);
                accesibilidad.RefrescarEtiqueta(vistaPerfil.Reputacion);
            }
        }

        void AjustarZonaPerfil()
        {
            float escala = EscalaDp;
            if (vistaPerfil == null || escala <= 0f) return;
            var segura = Screen.safeArea;
            vistaPerfil.PonerZonaSegura(segura.xMin * escala, (Screen.height - segura.yMax) * escala,
                (Screen.width - segura.xMax) * escala, segura.yMin * escala);
        }

        // Destroy en el editor sin jugar no vale: DestroyImmediate
        static void Destroy(Texture2D textura)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(textura);
            else UnityEngine.Object.DestroyImmediate(textura);
        }
    }
}
