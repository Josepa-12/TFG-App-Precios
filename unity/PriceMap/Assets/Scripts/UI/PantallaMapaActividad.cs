using System;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «Tu actividad» (historia 6.1): la fila «Ver mi actividad» del perfil (solo cliente), la pantalla encima del perfil con sus
    /// pendientes, aportes y favoritos, «Responder» (abre la pregunta), tocar un favorito (abre su ficha) y el cierre al perder
    /// la sesión de cliente.
    /// </summary>
    public partial class PantallaMapa
    {
        PantallaActividad vistaActividad; // a la vista; null si no

        /// <summary>«Tu actividad» está a la vista (encima del perfil).</summary>
        public bool ActividadAbierta => vistaActividad != null;

        /// <summary>«Tu actividad»; null si no está a la vista.</summary>
        public PantallaActividad Actividad => vistaActividad;

        /// <summary>Hay actividad: un cliente con sesión y su servicio (sin cuenta o con negocio, ni fila ni pantalla).</summary>
        public bool ActividadDisponible => raiz != null && cuentas?.Usuario != null && cuentas.EsCliente && cuentas.Actividad != null;

        void CrearActividad()
        {
            // Sin servicio (sin almacén; lo crea Arranque antes de la pantalla) no hay actividad: tampoco su fila
            if (cuentas?.Actividad == null) return;
            entradasPerfil.Add(new EntradaPerfil(ClavesTexto.ActividadSeccion, 400, GlifoBienvenida.Hecho, ClavesTexto.ActividadFila,
                _ => AbrirActividad(), soloCliente: true, punto: () => PuntoVigilancia, clavePunto: ClavesTexto.VigilanciaPunto));
            cuentas.SesionCambiada += AlCambiarSesionActividad;
            cuentas.TipoCambiado += AlCambiarSesionActividad;
        }

        void OlvidarActividad()
        {
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= AlCambiarSesionActividad;
                cuentas.TipoCambiado -= AlCambiarSesionActividad;
            }
            vistaActividad?.Olvidar();
        }

        // Sin sesión de cliente (cerrada, cuenta de negocio, sin tipo) la pantalla se va
        void AlCambiarSesionActividad()
        {
            if (vistaActividad != null && !ActividadDisponible) CerrarActividad();
        }

        /// <summary>Abre «Tu actividad» encima del perfil (la fila «Ver mi actividad»); modal exclusivo y el foco en su título.</summary>
        public void AbrirActividad()
        {
            if (vistaActividad != null || vistaPerfil == null || !ActividadDisponible) return;
            CerrarAjustes(enfocar: false);
            CerrarTienda(enfocar: false);
            var servicio = cuentas.Actividad;
            vistaActividad = new PantallaActividad(servicio,
                () => ReglaFavoritos.Ordenar(servicio.Favoritos, lugaresPreguntas.Lugares, ubicacion?.Posicion, true),
                () => ubicacion?.Posicion, lugaresPreguntas.Buscar);
            (vistaPerfil.parent ?? raiz).Add(vistaActividad); // encima del perfil
            vistaActividad.Volver += CerrarActividadPulsado;
            vistaActividad.Responder += ResponderDesdeActividad;
            vistaActividad.FavoritoElegido += AbrirFavoritoDesdeActividad;
            vistaActividad.DesactivarAviso += DesactivarAvisoDesdeActividad;
            vistaActividad.Repintada += DeclararActividad;
            vistaActividad.EtiquetaCambiada += accesibilidad.RefrescarEtiqueta;
            AjustarActividad();
            DeclararActividad();
            accesibilidad.Exclusivo = vistaActividad;
            ModalNuevo();
            accesibilidad.PedirFoco(vistaActividad.Titulo);
            cuentas.Vigilancia?.VerCambios(); // ya se han visto los cambios sin avisar: fuera el punto
        }

        // «Desactivar» de un aviso activo (historia 7.3): se quita y sale el toast, como desde la ficha
        void DesactivarAvisoDesdeActividad(string lugarId)
        {
            cuentas?.Vigilancia?.Desactivar(lugarId);
            MostrarToast(Textos.T(ClavesTexto.VigilanciaDesactivado));
        }

        // Las filas cambian con la pestaña y con los datos: se vuelven a declarar y el foco se queda donde estaba
        void DeclararActividad()
        {
            var vista = vistaActividad;
            if (vista == null || accesibilidad == null) return;
            accesibilidad.QuitarControles(vista);
            foreach (var c in vista.Controles())
            {
                var control = c;
                Func<bool> visible = () => vista == vistaActividad && control.Visible();
                Action alEnfocar = () => vista.DesplazarHasta(control.Elemento);
                if (control.Accion == null)
                    accesibilidad.Texto(control.Elemento, control.Etiqueta, visible, enModal: true, grupo: vista, alEnfocar: alEnfocar,
                        rol: control.Rol);
                else
                    accesibilidad.Boton(control.Elemento, control.Etiqueta, control.Accion, control.Valor, visible, control.Seleccionado,
                        enModal: true, grupo: vista, alEnfocar: alEnfocar, rol: control.Rol);
            }
            if (accesibilidad.Exclusivo == vista) { accesibilidad.Reconstruir(); accesibilidad.RecuperarFoco(); }
        }

        void CerrarActividadPulsado() => CerrarActividad();

        // «Responder»: la pregunta sale encima (hueco de las preguntas); al cerrarla se vuelve aquí
        void ResponderDesdeActividad(string visitaId)
        {
            var visitas = cuentas?.Visitas;
            if (visitas == null) return;
            if (!visitas.AbrirPregunta(visitaId)) visitas.Comprobar(); // caducada: se refresca la lista
        }

        // Un favorito abre su ficha en el mapa: se quita lo que lo tapa (esta pantalla y el perfil)
        void AbrirFavoritoDesdeActividad(ElementoFavorito elemento)
        {
            if (elemento == null) return;
            CerrarPerfil(enfocar: false);
            AbrirFavorito(elemento);
        }

        /// <summary>Quita «Tu actividad»; vuelve el perfil con el foco en «Ver mi actividad» (o en su título si la fila ya no se ve).</summary>
        void CerrarActividad(bool enfocar = true)
        {
            if (vistaActividad == null) return;
            var vista = vistaActividad;
            vistaActividad = null;
            vista.Volver -= CerrarActividadPulsado;
            vista.Responder -= ResponderDesdeActividad;
            vista.FavoritoElegido -= AbrirFavoritoDesdeActividad;
            vista.DesactivarAviso -= DesactivarAvisoDesdeActividad;
            vista.Repintada -= DeclararActividad;
            vista.EtiquetaCambiada -= accesibilidad.RefrescarEtiqueta;
            vista.Olvidar();
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista);
            accesibilidad.Exclusivo = vistaPerfil;
            accesibilidad.Reconstruir();
            if (enfocar && vistaPerfil != null)
            {
                var fila = vistaPerfil.FilaDe(ClavesTexto.ActividadFila);
                bool seVe = fila != null && fila.style.display.value != DisplayStyle.None;
                accesibilidad.PedirFoco(seVe ? (VisualElement)fila : vistaPerfil.Titulo);
            }
        }

        void AjustarActividad()
        {
            if (vistaActividad == null) return;
            vistaActividad.PonerEscala(EscalaFuente.Sistema);
            float escala = EscalaDp;
            if (escala <= 0f) return;
            var segura = Screen.safeArea;
            vistaActividad.PonerZonaSegura(segura.xMin * escala, (Screen.height - segura.yMax) * escala,
                (Screen.width - segura.xMax) * escala, segura.yMin * escala);
        }
    }
}
