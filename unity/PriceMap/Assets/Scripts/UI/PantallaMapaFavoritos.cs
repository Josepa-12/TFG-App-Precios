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
            buscador.Favoritos.Elegido += AbrirFavorito;
            ficha.PedirNombreFavorito += PedirNombreFavorito;
            buscador.Favoritos.Cambiados += DeclararFavoritos;
            if (ubicacion != null) ubicacion.Cambiado += MoverFavoritos;
            PintarFavoritos();
        }
        public DialogoNombre NombreFavorito { get; private set; }
        public bool NombreFavoritoAbierto => NombreFavorito != null;
        public void AbrirFavorito(ElementoFavorito elemento)
        {
            if (elemento.Lugar != null) AbrirFicha(elemento.Lugar);
            else AbrirPunto(elemento.Posicion, null, elemento.Favorito);
        }
        void PedirNombreFavorito()
        {
            if (NombreFavoritoAbierto || !ficha.Punto.HasValue) return;
            var punto = ficha.Punto.Value;
            var dialogo = new DialogoNombre(ficha.Titulo.text, nombre =>
            {
                CerrarNombreFavorito();
                // La dirección se lee al guardar: Photon pudo responder con el diálogo abierto.
                var id = favoritos.GuardarPunto(nombre, punto, ficha.DireccionPunto);
                if (id != null) ficha.EsperarFavorito(id, nombre.Trim());
                accesibilidad.RefrescarEtiqueta(ficha.BotonFavorito);
            }, CerrarNombreFavorito);
            NombreFavorito = dialogo;
            ficha.parent.Add(dialogo);
            accesibilidad.Texto(dialogo.Texto, () => dialogo.Texto.text, enModal: true, grupo: dialogo);
            accesibilidad.Boton(dialogo.Campo, () => Textos.T(ClavesTexto.FavoritosNombreCampo), dialogo.Enfocar,
                valor: () => dialogo.Campo.value, enModal: true, grupo: dialogo);
            accesibilidad.Boton(dialogo.Secundario, () => dialogo.Secundario.text, CerrarNombreFavorito, enModal: true, grupo: dialogo);
            accesibilidad.Boton(dialogo.Principal, () => dialogo.Principal.text, dialogo.Guardar, enModal: true, grupo: dialogo);
            accesibilidad.Exclusivo = dialogo;
            ModalNuevo();
            accesibilidad.PedirFoco(dialogo.Campo);
            dialogo.schedule.Execute(dialogo.Enfocar);
        }
        void CerrarNombreFavorito()
        {
            var dialogo = NombreFavorito;
            if (dialogo == null) return;
            dialogo.Cerrar();
            NombreFavorito = null;
            if (accesibilidad == null) return;
            accesibilidad.QuitarControles(dialogo);
            accesibilidad.Exclusivo = null;
            accesibilidad.Reconstruir();
            if (ficha != null) accesibilidad.PedirFoco(ficha.BotonFavorito);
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
                accesibilidad.Boton(f.boton, () => f.anuncio, () => AbrirFavorito(f.lugar), visible: visible, enModal: true, grupo: seccion,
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
            CerrarNombreFavorito();
            if (ficha != null) { ficha.PedirNombreFavorito -= PedirNombreFavorito; ficha.VincularFavoritos(null); }
        }
    }
}
