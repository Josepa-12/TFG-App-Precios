using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public partial class PantallaMapa
    {
        const float PlazoAtribucionSegundos = 5f;
        VisualElement botonCreditos;
        float segundosAtribucion;
        internal bool AtribucionVisible => atribucion != null && atribucion.style.display != DisplayStyle.None;

        void InicializarAtribucion()
        {
            botonCreditos = raiz.Q("boton-creditos");
            botonCreditos.AddManipulator(new Clickable(AlternarAtribucion));
            botonCreditos.RegisterCallback<NavigationSubmitEvent>(_ => AlternarAtribucion());
            segundosAtribucion = 0f;
            atribucion.style.display = DisplayStyle.Flex;
        }

        // Detrás de los botones del mapa: TalkBack no empieza la pantalla por los créditos
        void DeclararAtribucionEnTalkBack() =>
            accesibilidad.Boton(botonCreditos, () => Textos.T(ClavesTexto.MapaCreditos), AlternarAtribucion,
                valor: () => AtribucionVisible ? atribucion.text : null);

        public void AlternarAtribucion() => MostrarAtribucion(!AtribucionVisible);

        void MostrarAtribucion(bool visible)
        {
            if (atribucion == null || AtribucionVisible == visible) return;
            segundosAtribucion = 0f;
            atribucion.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            accesibilidad?.Reconstruir();
            accesibilidad?.RecuperarFoco();
            if (visible && AccesibilidadPantalla.LectorActivo)
                accesibilidad?.PedirFoco(botonCreditos, anuncio: atribucion.text);
        }

        /// <summary>Tiempo visible del mapa en segundos; permite probar el plazo sin esperar.</summary>
        internal void AvanzarTiempoAtribucion(float transcurrido)
        {
            if (!AtribucionVisible || InicioALaVista || ModalUbicacionAbierta || FichaAbierta || AccesibilidadPantalla.LectorActivo) return;
            segundosAtribucion += Mathf.Max(0f, transcurrido);
            if (segundosAtribucion >= PlazoAtribucionSegundos) MostrarAtribucion(false);
        }

        void PosicionarAtribucion(float abajo)
        {
            if (atribucion == null) return;
            atribucion.style.bottom = abajo;
            if (botonCreditos != null) botonCreditos.style.bottom = abajo;
            // Con ruta el botón de ubicación va abajo a la izquierda: el texto, más estrecho, no lo pisa
            atribucion.EnableInClassList("atribucion--ruta", rutaActiva && !EligiendoRuta);
        }
    }
}
