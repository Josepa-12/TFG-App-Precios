using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Ajustes de la app (historia 3.5, parte 2): la fila «Ajustes de la app» del perfil (con y sin cuenta), la pantalla
    /// encima del perfil y lo que cambian sus ajustes en el mapa (modo de la ficha y de «Cómo llegar», animaciones).
    /// </summary>
    public partial class PantallaMapa
    {
        public ServicioEvaluacion Evaluacion { get; set; }

        readonly List<SeccionAjustes> seccionesAjustes = new List<SeccionAjustes>();
        PantallaAjustes vistaAjustes;          // a la vista; null si no

        /// <summary>Ajustes está a la vista (encima del perfil).</summary>
        public bool AjustesAbiertos => vistaAjustes != null;

        /// <summary>Ajustes; null si no está a la vista.</summary>
        public PantallaAjustes Ajustes => vistaAjustes;

        /// <summary>Añade una sección a Ajustes (otras épicas); sale la próxima vez que se abra.</summary>
        public void RegistrarSeccionAjustes(SeccionAjustes seccion)
        {
            if (seccion == null) throw new ArgumentNullException(nameof(seccion));
            seccionesAjustes.Add(seccion);
        }

        /// <summary>Las animaciones se quitan: «Reducir animaciones» de Ajustes o, con «Sistema», las del móvil.</summary>
        bool AnimacionesQuitadasAhora()
        {
            bool sistema = accesibilidadSistema != null && accesibilidadSistema.AnimacionesQuitadas;
            return ajustes != null ? ajustes.AnimacionesQuitadas(sistema) : sistema;
        }

        /// <summary>Las animaciones están quitadas ahora (buscador sin transición, cámara sin acercamiento ni suavizado).</summary>
        public bool AnimacionesQuitadas => animacionesQuitadas;

        void CrearAjustes()
        {
            if (ajustes == null) return;
            ajustes.Cambiado += AlCambiarAjustes;
            if (ficha != null) ficha.Acciones.ModoInicial = ajustes.ModoViaje;
            entradasPerfil.Add(new EntradaPerfil(ClavesTexto.PerfilSeccionApp, 900, GlifoBienvenida.Info, ClavesTexto.AjustesFila,
                _ => AbrirAjustes(), sinCuenta: true));
        }

        void OlvidarAjustes()
        {
            if (ajustes != null) ajustes.Cambiado -= AlCambiarAjustes;
            vistaAjustes?.Olvidar();
        }

        // Un ajuste ha cambiado: el modo con que se abre la ficha y las animaciones, al momento
        void AlCambiarAjustes()
        {
            if (ficha != null) ficha.Acciones.ModoInicial = ajustes.ModoViaje;
            LeerAccesibilidadSistema();
        }

        /// <summary>Abre Ajustes encima del perfil (la fila «Ajustes de la app»); modal exclusivo y el foco en su título.</summary>
        public void AbrirAjustes()
        {
            if (raiz == null || ajustes == null || vistaAjustes != null || vistaPerfil == null) return;
            vistaAjustes = new PantallaAjustes(tema, ajustes, vozAjustes, notificaciones, ubicacion, Application.version, seccionesAjustes, evaluacion: Evaluacion);
            (vistaPerfil.parent ?? raiz).Add(vistaAjustes); // encima del perfil
            foreach (var c in vistaAjustes.Controles())
            {
                var control = c;
                var vista = vistaAjustes;
                Func<bool> visible = () => vista == vistaAjustes && control.Visible();
                Action alEnfocar = () => vista.DesplazarHasta(control.Elemento);
                if (control.Accion == null)
                    accesibilidad.Texto(control.Elemento, control.Etiqueta, visible, enModal: true, grupo: vista, alEnfocar: alEnfocar);
                else
                    accesibilidad.Boton(control.Elemento, control.Etiqueta, control.Accion, control.Valor, visible, control.Seleccionado,
                        enModal: true, grupo: vista, alEnfocar: alEnfocar, rol: control.Rol);
            }
            vistaAjustes.Volver += VolverDeAjustes;
            vistaAjustes.VistaCambiada += AlCambiarVistaAjustes;
            vistaAjustes.EstructuraCambiada += AlCambiarEstructuraAjustes;
            vistaAjustes.EtiquetaCambiada += accesibilidad.RefrescarEtiqueta;
            AjustarAjustes();
            accesibilidad.Exclusivo = vistaAjustes;
            accesibilidad.Reconstruir();
            accesibilidad.PedirFoco(vistaAjustes.Titulo);
        }

        void VolverDeAjustes() => CerrarAjustes();

        void AlCambiarEstructuraAjustes()
        {
            accesibilidad.Reconstruir();
            accesibilidad.RecuperarFoco();
        }

        // Del aviso a Ajustes (el foco a la fila del aviso) y al revés (a su título)
        void AlCambiarVistaAjustes()
        {
            var vista = vistaAjustes;
            if (vista == null) return;
            accesibilidad.Reconstruir();
            accesibilidad.PedirFoco(vista.Vista == VistaAjustes.Aviso ? (VisualElement)vista.TituloAviso : vista.FilaAviso);
        }

        /// <summary>Quita Ajustes; vuelve el perfil con el foco en «Ajustes de la app».</summary>
        void CerrarAjustes(bool enfocar = true)
        {
            if (vistaAjustes == null) return;
            var vista = vistaAjustes;
            vistaAjustes = null;
            vista.Volver -= VolverDeAjustes;
            vista.VistaCambiada -= AlCambiarVistaAjustes;
            vista.EstructuraCambiada -= AlCambiarEstructuraAjustes;
            vista.EtiquetaCambiada -= accesibilidad.RefrescarEtiqueta;
            vista.Olvidar();
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista);
            accesibilidad.Exclusivo = vistaPerfil;
            accesibilidad.Reconstruir();
            if (enfocar && vistaPerfil != null)
            {
                var fila = vistaPerfil.FilaDe(ClavesTexto.AjustesFila);
                accesibilidad.PedirFoco(fila != null ? (VisualElement)fila : vistaPerfil.Titulo);
            }
        }

        void AjustarAjustes()
        {
            if (vistaAjustes == null) return;
            vistaAjustes.PonerEscala(EscalaFuente.Sistema);
            float escala = EscalaDp;
            if (escala <= 0f) return;
            var segura = Screen.safeArea;
            vistaAjustes.PonerZonaSegura(segura.xMin * escala, (Screen.height - segura.yMax) * escala,
                (Screen.width - segura.xMax) * escala, segura.yMin * escala);
        }
    }
}
