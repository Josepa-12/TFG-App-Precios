using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «Avísame si cambia» (historia 7.3, parte de la pantalla): el botón de la ficha (sin cuenta pide cuenta y sigue al
    /// entrar; con cuenta de negocio no sale; otro toque lo desactiva con un toast), los toasts del tope, de los fallos y de
    /// los cambios que no se pudieron avisar por falta de permiso, el punto de «Tu actividad» y abrir la ficha al tocar la
    /// notificación. Lo guardado y comprobado es de <see cref="ServicioVigilancia"/>.
    /// </summary>
    public partial class PantallaMapa
    {
        bool avisameAntes;

        // Hay servicio de vigilancia y la sesión no es de negocio (sin cuenta sí sale: pedirá cuenta)
        bool VigilanciaDisponible => cuentas?.Vigilancia != null && (cuentas.Usuario == null || cuentas.Tipo != TipoCuenta.Negocio);

        void CrearVigilancia()
        {
            var servicio = cuentas?.Vigilancia;
            if (ficha == null || servicio == null) return;
            ficha.VigilanciaDisponible = () => VigilanciaDisponible;
            ficha.VincularVigilancia(servicio);
            ficha.PedirAvisame += TocarAvisame;
            servicio.Cambiado += AlCambiarVigilancia;
            servicio.LimiteAlcanzado += AlLlegarAlLimiteVigilancia;
            servicio.Fallo += AlFallarVigilancia;
            servicio.CambiosSinPermiso += AlCambiarSinPermiso;
            servicio.AbrirLugar += AbrirLugarVigilado;
            cuentas.SesionCambiada += AlCambiarSesionVigilancia;
            cuentas.TipoCambiado += AlCambiarSesionVigilancia;
            // Una notificación tocada antes de que la pantalla escuchara
            var pendiente = servicio.TomarLugar();
            if (pendiente != null) AbrirLugarVigilado(pendiente);
        }

        void OlvidarVigilancia()
        {
            var servicio = cuentas?.Vigilancia;
            if (ficha != null) ficha.PedirAvisame -= TocarAvisame;
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= AlCambiarSesionVigilancia;
                cuentas.TipoCambiado -= AlCambiarSesionVigilancia;
            }
            if (servicio == null) return;
            servicio.Cambiado -= AlCambiarVigilancia;
            servicio.LimiteAlcanzado -= AlLlegarAlLimiteVigilancia;
            servicio.Fallo -= AlFallarVigilancia;
            servicio.CambiosSinPermiso -= AlCambiarSinPermiso;
            servicio.AbrirLugar -= AbrirLugarVigilado;
        }

        /// <summary>«Avísame si cambia» de la ficha: activa o, si ya está, desactiva (con toast).</summary>
        void TocarAvisame()
        {
            var lugar = ficha?.Lugar;
            var servicio = cuentas?.Vigilancia;
            if (lugar == null || servicio == null || !ficha.AvisameVisible) return;
            if (servicio.Esta(lugar.Id))
            {
                servicio.Desactivar(lugar.Id);
                MostrarToast(Textos.T(ClavesTexto.VigilanciaDesactivado));
                return;
            }
            servicio.Activar(lugar);
        }

        // Los vigilados cambian (activar, quitar, cambios sin avisar): el botón, el punto del perfil y TalkBack
        void AlCambiarVigilancia()
        {
            ficha?.RefrescarAvisame();
            var lugar = ficha != null && FichaAbierta ? ficha.Lugar : null;
            bool ahora = lugar != null && cuentas?.Vigilancia?.Esta(lugar.Id) == true;
            if (accesibilidad != null && ficha != null && ficha.AvisameVisible) accesibilidad.RefrescarEtiqueta(ficha.Avisame);
            if (ahora && !avisameAntes) AccesibilidadPantalla.Anunciar(Textos.T(ClavesTexto.VigilanciaActivo));
            avisameAntes = ahora;
            vistaPerfil?.Actualizar(); // el punto de «Tu actividad»
        }

        // El botón sale o se va (cuenta de negocio, sesión cerrada)
        void AlCambiarSesionVigilancia()
        {
            ficha?.RefrescarAvisame();
            if (FichaAbierta) accesibilidad?.Reconstruir();
        }

        void AlLlegarAlLimiteVigilancia() => MostrarToast(Textos.T(ClavesTexto.VigilanciaLimite));

        void AlFallarVigilancia(string codigo) => MostrarToast(Textos.T(ClavesTexto.VigilanciaError));

        // Sin permiso de notificaciones: al volver, un toast con lo que cambió
        void AlCambiarSinPermiso(IReadOnlyList<CambioPrecio> cambios)
        {
            if (cambios == null || cambios.Count == 0) return;
            string texto = cambios.Count == 1
                ? Textos.T(cambios[0].YaTienePrecio ? ClavesTexto.VigilanciaSinPermisoNuevo : ClavesTexto.VigilanciaSinPermiso, cambios[0].Nombre)
                : Textos.T(ClavesTexto.VigilanciaSinPermisoVarios, cambios.Count);
            MostrarToast(texto);
        }

        /// <summary>La ficha del lugar de una notificación tocada; si ya no se conoce, nada.</summary>
        void AbrirLugarVigilado(string lugarId)
        {
            var lugar = lugaresPreguntas?.Buscar(lugarId);
            if (lugar != null) AbrirFicha(lugar);
        }

        /// <summary>Hay cambios de precio sin avisar: el punto de «Tu actividad».</summary>
        bool PuntoVigilancia => cuentas?.Vigilancia?.CambiosSinAvisar > 0;

        // Declara el botón de la ficha para TalkBack (botón con estado seleccionado), tras las acciones
        void DeclararAvisameEnTalkBack()
        {
            DeclararPlanEnTalkBack(); // historia 9.1: «Añadir al plan», justo antes
            if (cuentas?.Vigilancia == null) return;
            accesibilidad.Boton(ficha.Avisame, () => ficha.Avisame.Anuncio, ficha.Avisame.Pulsar,
                visible: () => FichaALaVista && ficha.AvisameVisible, seleccionado: () => ficha.Avisame.Activo,
                enModal: true, grupo: ficha);
        }
    }
}
