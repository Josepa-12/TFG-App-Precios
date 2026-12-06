using System;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «Mi negocio» (historia 8.5): la fila del perfil (solo cuenta de negocio), el panel encima del perfil con el local, sus
    /// precios con su estado, los avisos y las ofertas, y sus accesos: «Editar precios» y «Publicar oferta» (el editor de la
    /// 8.3 y 8.4, que sale por encima del panel), «Reenviar enlace» (8.1), «Dar de alta» (8.2) y «Borrar» una oferta.
    /// Lee de <see cref="ServicioPanelNegocio"/> (se crea al abrir y se suelta al cerrar).
    /// </summary>
    public partial class PantallaMapa
    {
        PantallaPanelNegocio vistaPanel;      // a la vista; null si no
        ServicioPanelNegocio servicioPanel;
        string localPanelRetenido;
        bool reenviandoEnlace, borrandoOfertaPanel;

        /// <summary>El panel «Mi negocio» está a la vista (encima del perfil).</summary>
        public bool PanelNegocioAbierto => vistaPanel != null;

        /// <summary>El panel; null si no está a la vista.</summary>
        public PantallaPanelNegocio PanelNegocio => vistaPanel;

        /// <summary>El servicio que lee el panel abierto; null si no está a la vista.</summary>
        public ServicioPanelNegocio ServicioPanel => servicioPanel;

        /// <summary>Hay panel: una cuenta de negocio con sesión y su servicio de locales (un cliente no ve «Mi negocio»).</summary>
        public bool PanelNegocioDisponible =>
            raiz != null && cuentas?.Usuario != null && cuentas.Tipo == TipoCuenta.Negocio && cuentas.Negocio != null;

        void CrearPanelNegocio()
        {
            if (cuentas?.Negocio == null) return; // sin servicio de locales (sin almacén) no hay panel: tampoco su fila
            // En la sección «Tu negocio» de la fila «Dar de alta», justo encima (orden 390)
            entradasPerfil.Add(new EntradaPerfil(ClavesTexto.AltaSeccion, 390, GlifoBienvenida.Bolsa, ClavesTexto.PanelFila,
                _ => AbrirPanelNegocio(), soloNegocio: true, disponible: () => PanelNegocioDisponible));
            cuentas.SesionCambiada += AlCambiarSesionPanel;
            cuentas.TipoCambiado += AlCambiarSesionPanel;
        }

        void OlvidarPanelNegocio()
        {
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= AlCambiarSesionPanel;
                cuentas.TipoCambiado -= AlCambiarSesionPanel;
            }
            CerrarPanelNegocio(enfocar: false);
        }

        // Sin sesión de negocio (cerrada, otra cuenta, cliente) el panel se va; recargar la misma cuenta no lo toca
        void AlCambiarSesionPanel()
        {
            if (vistaPanel != null && (servicioPanel == null || !servicioPanel.Disponible)) CerrarPanelNegocio();
        }

        /// <summary>Abre «Mi negocio» encima del perfil; modal exclusivo y el foco en su título.</summary>
        public void AbrirPanelNegocio()
        {
            if (vistaPanel != null || vistaPerfil == null || !PanelNegocioDisponible) return;
            CerrarAjustes(enfocar: false);
            CerrarTienda(enfocar: false);
            CerrarActividad(enfocar: false);
            var servicio = servicioPanel = new ServicioPanelNegocio(cuentas, lugaresPrecios, aportesLugares);
            var vista = vistaPanel = new PantallaPanelNegocio(servicio, () => false /* 6b: «Añadir un sitio» ya no es un alta propia del panel */, () => cuentas?.Negocio?.Puede == true);
            (vistaPerfil.parent ?? raiz).Add(vista); // encima del perfil
            vista.Volver += CerrarPanelNegocioPulsado;
            vista.PedirEditarPrecios += EditarPreciosDesdePanel;
            vista.PedirPublicarOferta += PublicarOfertaDesdePanel;
            vista.PedirReenviar += ReenviarDesdePanel;
            vista.PedirAlta += AltaDesdePanel;
            vista.PedirBorrarOferta += BorrarOfertaDesdePanel;
            vista.Repintada += DeclararPanelNegocio;
            servicio.Cambiado += SincronizarLocalPanel;
            AjustarPanelNegocio();
            DeclararPanelNegocio();
            accesibilidad.Exclusivo = vista;
            ModalNuevo();
            accesibilidad.PedirFoco(vista.Titulo);
            SincronizarLocalPanel();
            _ = servicio.Leer();
        }

        // El local elegido se retiene (declaraciones y ofertas) y se escucha (aportes y avisos, por LugarPreguntaAportes)
        void SincronizarLocalPanel()
        {
            string id = servicioPanel?.Elegido;
            if (id == localPanelRetenido) return;
            localPanelRetenido = id;
            if (id == null) { cuentas?.Declaraciones?.Retener(null); cuentas?.Ofertas?.Retener(null); }
            else RetenerLocalPanel();
            ActualizarAportes(); // ya empieza a escuchar sus aportes y avisos, sin esperar al siguiente fotograma
        }

        // Quien cierra el editor suelta lo retenido: el panel vuelve a pedir su local
        void RetenerLocalPanel()
        {
            if (localPanelRetenido == null) return;
            cuentas?.Declaraciones?.Retener(localPanelRetenido);
            cuentas?.Ofertas?.Retener(localPanelRetenido);
        }

        string LocalPanelAportes => vistaPanel != null ? servicioPanel?.Elegido : null;

        // TalkBack: los controles cambian con el local, la pestaña y los datos; se redeclaran y el foco se queda donde estaba
        void DeclararPanelNegocio()
        {
            var vista = vistaPanel;
            if (vista == null || accesibilidad == null) return;
            accesibilidad.QuitarControles(vista);
            foreach (var c in vista.Controles())
            {
                var control = c;
                Func<bool> visible = () => vista == vistaPanel && control.Visible();
                Action alEnfocar = () => vista.DesplazarHasta(control.Elemento);
                if (control.Accion == null)
                    accesibilidad.Texto(control.Elemento, control.Etiqueta, visible, enModal: true, grupo: vista, alEnfocar: alEnfocar, rol: control.Rol);
                else
                    accesibilidad.Boton(control.Elemento, control.Etiqueta, control.Accion, control.Valor, visible, control.Seleccionado,
                        enModal: true, grupo: vista, alEnfocar: alEnfocar, rol: control.Rol);
            }
            if (accesibilidad.Exclusivo == vista) { accesibilidad.Reconstruir(); accesibilidad.RecuperarFoco(); }
        }

        void CerrarPanelNegocioPulsado() => CerrarPanelNegocio();

        // «Editar precios»: el editor de la 8.3 sale encima; sin permiso (ya no es suyo, otra sesión) un aviso
        async void EditarPreciosDesdePanel(string lugarId)
        {
            if (vistaPanel == null || EditorPreciosAbierto || lugarId == null) return;
            bool abierto = false;
            try { abierto = await AbrirEditorPrecios(lugarId); } catch { abierto = false; }
            if (!abierto && vistaPanel != null && !EditorPreciosAbierto) MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso));
        }

        // «Publicar oferta»: el mismo editor, ya en el formulario de la oferta
        async void PublicarOfertaDesdePanel(string lugarId)
        {
            if (vistaPanel == null || EditorPreciosAbierto || lugarId == null) return;
            bool abierto = false;
            try { abierto = await AbrirEditorPrecios(lugarId); } catch { abierto = false; }
            if (abierto) NuevaOfertaEditor();
            else if (vistaPanel != null && !EditorPreciosAbierto) MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso));
        }

        void ReenviarDesdePanel() => _ = ReenviarEnlaceNegocio();

        // «Dar de alta» cierra el perfil (y con él el panel) y abre la hoja del alta
        void AltaDesdePanel() => AbrirAlta();

        async void BorrarOfertaDesdePanel(string lugarId, string ofertaId)
        {
            var servicio = cuentas?.Ofertas;
            if (servicio == null || lugarId == null || ofertaId == null || borrandoOfertaPanel || vistaPanel == null) return;
            borrandoOfertaPanel = true;
            var vista = vistaPanel;
            try
            {
                var r = await servicio.Borrar(lugarId, ofertaId);
                if (r.Ok) MostrarToast(Textos.T(ClavesTexto.OfertaEditorBorrada));
                else if (r.Estado == EstadoOferta.NoPermitido) MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso));
                else MostrarToast(Textos.T(ClavesTexto.OfertaEditorError));
            }
            catch { if (vista == vistaPanel) MostrarToast(Textos.T(ClavesTexto.OfertaEditorError)); }
            finally { borrandoOfertaPanel = false; }
        }

        /// <summary>Quita el panel; vuelve el perfil con el foco en «Mi negocio» (o en su título si la fila ya no se ve).</summary>
        void CerrarPanelNegocio(bool enfocar = true)
        {
            var vista = vistaPanel;
            if (vista == null) return;
            // El editor se abrió desde el panel: se va con él
            CerrarEditorPrecios(enfocar: false);
            vistaPanel = null;
            var servicio = servicioPanel; servicioPanel = null;
            localPanelRetenido = null;
            vista.Volver -= CerrarPanelNegocioPulsado;
            vista.PedirEditarPrecios -= EditarPreciosDesdePanel;
            vista.PedirPublicarOferta -= PublicarOfertaDesdePanel;
            vista.PedirReenviar -= ReenviarDesdePanel;
            vista.PedirAlta -= AltaDesdePanel;
            vista.PedirBorrarOferta -= BorrarOfertaDesdePanel;
            vista.Repintada -= DeclararPanelNegocio;
            if (servicio != null) { servicio.Cambiado -= SincronizarLocalPanel; servicio.Dispose(); }
            cuentas?.Declaraciones?.Retener(null);
            cuentas?.Ofertas?.Retener(null);
            vista.Olvidar();
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad?.QuitarControles(vista);
            if (accesibilidad == null) return;
            accesibilidad.Exclusivo = vistaPerfil;
            accesibilidad.Reconstruir();
            if (enfocar && vistaPerfil != null)
            {
                var fila = vistaPerfil.FilaDe(ClavesTexto.PanelFila);
                bool seVe = fila != null && fila.style.display.value != DisplayStyle.None;
                accesibilidad.PedirFoco(seVe ? (VisualElement)fila : vistaPerfil.Titulo);
            }
        }

        void AjustarPanelNegocio()
        {
            if (vistaPanel == null) return;
            vistaPanel.PonerEscala(EscalaFuente.Sistema);
            float escala = EscalaDp;
            if (escala <= 0f) return;
            var segura = Screen.safeArea;
            vistaPanel.PonerZonaSegura(segura.xMin * escala, (Screen.height - segura.yMax) * escala,
                (Screen.width - segura.xMax) * escala, segura.yMin * escala);
        }

        // El editor salió desde el panel: su hueco (y los avisos breves) suben por encima del perfil; al cerrarlo vuelve
        void SubirHuecoEditor()
        {
            if (vistaPanel == null || raiz == null) return;
            raiz.Q("hueco-editar-precios")?.BringToFront();
            zonaSeguraToast?.BringToFront();
        }

        void BajarHuecoEditor()
        {
            var hueco = raiz?.Q("hueco-editar-precios");
            var detras = raiz?.Q("hueco-negocio");
            if (hueco != null && detras != null && hueco.parent == detras.parent) hueco.PlaceInFront(detras);
        }
    }
}
