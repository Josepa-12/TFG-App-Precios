using System;
using PriceMap.Aplicacion;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// La tienda (historia 5.1, parte 2): la fila «Tienda» del perfil (solo cliente), la pantalla encima del perfil, «Ir a la
    /// tienda» desde la recompensa, el toast si el servidor rechaza una compra y el cierre al perder la sesión de cliente.
    /// </summary>
    public partial class PantallaMapa
    {
        PantallaTienda vistaTienda;            // a la vista; null si no
        ServicioProgreso progresoTienda;       // el que se escucha para el rechazo de una compra

        /// <summary>La tienda está a la vista (encima del perfil).</summary>
        public bool TiendaAbierta => vistaTienda != null;

        /// <summary>La tienda; null si no está a la vista.</summary>
        public PantallaTienda Tienda => vistaTienda;

        /// <summary>Hay tienda: un cliente con sesión y su progreso (sin cuenta o con negocio, ni fila ni botón).</summary>
        public bool TiendaDisponible => raiz != null && cuentas?.Usuario != null && cuentas.EsCliente && cuentas.Progreso != null;

        void CrearTienda()
        {
            // Sin progreso (sin almacén; lo crea Arranque antes de la pantalla) no hay tienda: tampoco su fila
            if (cuentas?.Progreso == null) return;
            entradasPerfil.Add(new EntradaPerfil(ClavesTexto.TiendaSeccion, 500, GlifoBienvenida.Tienda, ClavesTexto.TiendaFila,
                _ => AbrirTienda(), soloCliente: true));
            cuentas.SesionCambiada += AlCambiarSesionTienda;
            cuentas.TipoCambiado += AlCambiarSesionTienda;
            SeguirProgresoTienda();
        }

        void OlvidarTienda()
        {
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= AlCambiarSesionTienda;
                cuentas.TipoCambiado -= AlCambiarSesionTienda;
            }
            SoltarProgresoTienda();
            vistaTienda?.Olvidar();
        }

        void SeguirProgresoTienda()
        {
            var actual = cuentas?.Progreso;
            if (actual == progresoTienda) return;
            SoltarProgresoTienda();
            progresoTienda = actual;
            if (actual != null) actual.CompraRechazada += AvisarCompraRechazada;
        }

        void SoltarProgresoTienda()
        {
            if (progresoTienda != null) progresoTienda.CompraRechazada -= AvisarCompraRechazada;
            progresoTienda = null;
        }

        // Saldo y tarjeta ya han vuelto (lo hace el progreso): el aviso, encima de la tienda o del perfil si están a la vista
        // (vuelve detrás de hueco-explicacion al cerrar el perfil, en CerrarPerfil)
        void AvisarCompraRechazada(string id)
        {
            if (vistaTienda != null || vistaPerfil != null) zonaSeguraToast?.BringToFront();
            MostrarToast(Textos.T(ClavesTexto.TiendaRechazada));
        }

        // Sin sesión de cliente (cerrada, otra cuenta de negocio, sin tipo) la tienda se va
        void AlCambiarSesionTienda()
        {
            SeguirProgresoTienda();
            if (vistaTienda != null && !TiendaDisponible) CerrarTienda();
        }

        /// <summary>Abre la tienda encima del perfil (la fila «Tienda»); modal exclusivo y el foco en su título.</summary>
        public void AbrirTienda()
        {
            if (vistaTienda != null || vistaPerfil == null || !TiendaDisponible) return;
            CerrarAjustes(enfocar: false);
            CerrarActividad(enfocar: false);
            vistaTienda = new PantallaTienda(cuentas.Progreso);
            (vistaPerfil.parent ?? raiz).Add(vistaTienda); // encima del perfil
            foreach (var c in vistaTienda.Controles())
            {
                var control = c;
                var vista = vistaTienda;
                Func<bool> visible = () => vista == vistaTienda && control.Visible();
                Action alEnfocar = () => vista.DesplazarHasta(control.Elemento);
                if (control.Accion == null)
                    accesibilidad.Texto(control.Elemento, control.Etiqueta, visible, enModal: true, grupo: vista, alEnfocar: alEnfocar);
                else
                    accesibilidad.Boton(control.Elemento, control.Etiqueta, control.Accion, control.Valor, visible, control.Seleccionado,
                        enModal: true, grupo: vista, alEnfocar: alEnfocar);
            }
            vistaTienda.Volver += VolverDeTienda;
            vistaTienda.VistaCambiada += AlCambiarVistaTienda;
            vistaTienda.EtiquetaCambiada += accesibilidad.RefrescarEtiqueta;
            AjustarTienda();
            accesibilidad.Exclusivo = vistaTienda;
            ModalNuevo();
            accesibilidad.PedirFoco(vistaTienda.Titulo);
        }

        // «Ir a la tienda» de la recompensa: se cierra, se abre el perfil y la tienda encima (Atrás: tienda → perfil → mapa)
        void IrATiendaDesdeRecompensa()
        {
            if (!TiendaDisponible) return;
            RecompensaVista?.Cerrar();
            AbrirPerfil();
            AbrirTienda();
        }

        void VolverDeTienda() => CerrarTienda();

        // A la hoja (el foco a su título) y de vuelta (a la tarjeta de donde salió)
        void AlCambiarVistaTienda()
        {
            var vista = vistaTienda;
            if (vista == null) return;
            accesibilidad.Reconstruir();
            if (vista.Vista == VistaTienda.Confirmar) accesibilidad.PedirFoco(vista.TituloConfirmar);
            else
            {
                var tarjeta = vista.TarjetaDe(vista.UltimoElegido);
                accesibilidad.PedirFoco(tarjeta != null ? (VisualElement)tarjeta : vista.Titulo);
            }
        }

        /// <summary>Quita la tienda; vuelve el perfil con el foco en «Tienda» (o en su título si la fila ya no se ve).</summary>
        void CerrarTienda(bool enfocar = true)
        {
            if (vistaTienda == null) return;
            var vista = vistaTienda;
            vistaTienda = null;
            vista.Volver -= VolverDeTienda;
            vista.VistaCambiada -= AlCambiarVistaTienda;
            vista.EtiquetaCambiada -= accesibilidad.RefrescarEtiqueta;
            vista.Olvidar();
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista);
            accesibilidad.Exclusivo = vistaPerfil;
            accesibilidad.Reconstruir();
            if (enfocar && vistaPerfil != null)
            {
                var fila = vistaPerfil.FilaDe(ClavesTexto.TiendaFila);
                bool seVe = fila != null && fila.style.display.value != DisplayStyle.None;
                accesibilidad.PedirFoco(seVe ? (VisualElement)fila : vistaPerfil.Titulo);
            }
        }

        void AjustarTienda()
        {
            if (vistaTienda == null) return;
            vistaTienda.PonerEscala(EscalaFuente.Sistema);
            float escala = EscalaDp;
            if (escala <= 0f) return;
            var segura = Screen.safeArea;
            vistaTienda.PonerZonaSegura(segura.xMin * escala, (Screen.height - segura.yMax) * escala,
                (Screen.width - segura.xMax) * escala, segura.yMin * escala);
        }
    }
}
