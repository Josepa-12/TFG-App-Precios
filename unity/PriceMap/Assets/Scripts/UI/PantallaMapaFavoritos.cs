using System;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;
namespace PriceMap.UI
{
    public partial class PantallaMapa
    {
        ServicioFavoritos favoritos;
        ServicioLugares lugaresFavoritos;
        void CrearFavoritos(ServicioFavoritos servicio, ServicioLugares lugares)
        {
            favoritos = servicio; lugaresFavoritos = lugares;
            if (favoritos == null || buscador == null) return;
            ficha.VincularFavoritos(favoritos);
            if (toast != null) toast.Cambiado += AlCambiarToastFavoritos;
            favoritos.Cambiados += PintarFavoritos;
            favoritos.Fallo += FalloFavoritos;
            favoritos.Quitado += QuitadoFavoritos;
            buscador.Favoritos.Elegido += AbrirFicha;
            buscador.Favoritos.Cambiados += DeclararFavoritos;
            if (ubicacion != null) ubicacion.Cambiado += MoverFavoritos;
            PintarFavoritos();
        }
        Coordenada? posicionFavoritos;
        void MoverFavoritos()
        {
            if (posicionFavoritos == ubicacion?.Posicion) return;
            PintarFavoritos();
        }
        void PintarFavoritos()
        {
            posicionFavoritos = ubicacion?.Posicion;
            buscador.Favoritos.Poner(ReglaFavoritos.Ordenar(favoritos.Favoritos, lugaresFavoritos.Lugares, ubicacion?.Posicion, true), ubicacion?.Posicion);
            if (ficha.Abierta) accesibilidad?.RefrescarEtiqueta(ficha.BotonFavorito);
        }
        void DeclararFavoritos()
        {
            if (accesibilidad == null) return;
            var seccion = buscador.Favoritos;
            accesibilidad.QuitarControles(seccion);
            Func<bool> visible = () => BuscadorAbierto && buscador.MostrandoCategorias && seccion.HayFavoritos && !buscador.HayTexto && !ModalUbicacionAbierta;
            accesibilidad.Texto(seccion.Titulo, () => seccion.Titulo.text, visible, enModal: true, grupo: seccion);
            foreach (var fila in seccion.Filas)
            {
                var f = fila;
                accesibilidad.Boton(f.boton, () => f.anuncio, () => AbrirFicha(f.lugar), visible: visible, enModal: true, grupo: seccion,
                    alEnfocar: () => { if (buscador.Panel.panel != null) buscador.Panel.ScrollTo(f.boton); });
            }
            accesibilidad.Boton(seccion.VerTodos, () => seccion.VerTodos.text, seccion.Alternar,
                visible: () => visible() && seccion.VerTodos.style.display != DisplayStyle.None, enModal: true, grupo: seccion);
            accesibilidad.Reconstruir();
        }
        void AlCambiarToastFavoritos()
        {
            if (toast.Accion.style.display == DisplayStyle.None)
            {
                accesibilidad?.QuitarControles(toast);
                accesibilidad?.Reconstruir();
            }
        }
        void FalloFavoritos(string codigo) => MostrarToast(Textos.T(ClavesTexto.FavoritosError));
        void QuitadoFavoritos(Action deshacer)
        {
            if (toast == null) return;
            ColocarToast();
            toast.Mostrar(Textos.T(ClavesTexto.FavoritosQuitado), Textos.T(ClavesTexto.FavoritosDeshacer), deshacer);
            accesibilidad.QuitarControles(toast);
            accesibilidad.Boton(toast.Accion, () => toast.Accion.text, toast.PulsarAccion,
                visible: () => toast.Visible && toast.Accion.style.display != DisplayStyle.None, enModal: true, grupo: toast);
            accesibilidad.Reconstruir();
            AccesibilidadPantalla.Anunciar(Textos.T(ClavesTexto.FavoritosQuitado));
        }
        void OlvidarFavoritos()
        {
            if (favoritos == null) return;
            favoritos.Cambiados -= PintarFavoritos; favoritos.Fallo -= FalloFavoritos; favoritos.Quitado -= QuitadoFavoritos;
            if (ubicacion != null) ubicacion.Cambiado -= MoverFavoritos;
            if (toast != null) toast.Cambiado -= AlCambiarToastFavoritos;
            ficha?.VincularFavoritos(null);
        }
    }
}
