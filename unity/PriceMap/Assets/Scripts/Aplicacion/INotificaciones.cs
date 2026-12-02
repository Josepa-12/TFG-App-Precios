using System;

namespace PriceMap.Aplicacion
{
    /// <summary>Permiso para mostrar notificaciones (historia 3.1).</summary>
    public enum EstadoNotificaciones
    {
        /// <summary>Aún no se ha concedido (ni se ha denegado en esta sesión).</summary>
        SinPermiso,
        Concedido,
        /// <summary>Android lo ha denegado en esta sesión.</summary>
        Denegado,
    }

    /// <summary>
    /// Puerto del permiso de notificaciones (historia 3.1): Android 13 o superior lo pide; antes, en el editor y en PC
    /// está concedido.
    /// </summary>
    public interface INotificaciones
    {
        /// <summary>Se lee al momento: también si se ha cambiado en los Ajustes del móvil.</summary>
        EstadoNotificaciones Estado { get; }

        /// <summary>Android aún puede preguntar; false tras denegarlo de forma definitiva (solo quedan los Ajustes del móvil).</summary>
        bool PuedePedir => true;

        /// <summary>Ha llegado la respuesta a PedirPermiso (en el hilo principal).</summary>
        event Action Cambiado;

        /// <summary>Lanza la petición de permiso de Android. Si ya está concedido, solo avisa con Cambiado.</summary>
        void PedirPermiso();

        /// <summary>
        /// Abre la pantalla de la app en los Ajustes del móvil (APPLICATION_DETAILS_SETTINGS), para activarlas cuando Android
        /// ya no pregunta (Ajustes de la app, historia 3.5, parte 2). Fuera de Android, nada.
        /// </summary>
        void AbrirAjustes() { }

        /// <summary>
        /// Programa una notificación local (historia 4.3, canal «Preguntas») para esa hora (UTC); con el mismo id sustituye a
        /// la anterior. Al tocarla se abre la app y <see cref="TomarAbierta"/> devuelve los datos. Fuera de Android, nada.
        /// </summary>
        void Programar(string id, string titulo, string texto, DateTime cuando, string datos) { }

        /// <summary>
        /// Muestra ya una notificación local (historia 7.3, canal «Avisos de precio»); con el mismo id sustituye a la anterior.
        /// Al tocarla se abre la app y <see cref="TomarAbierta"/> devuelve los datos. Fuera de Android, nada.
        /// </summary>
        void Mostrar(string id, string titulo, string texto, string datos) { }

        /// <summary>Quita la notificación con ese id, programada o ya en la barra. Sin ella, nada.</summary>
        void Cancelar(string id) { }

        /// <summary>Quita todas las notificaciones de la app, programadas o en la barra (al salir de la cuenta).</summary>
        void CancelarTodas() { }

        /// <summary>
        /// Los datos de la notificación tocada (también la que arrancó la app), una sola vez: después devuelve null hasta que
        /// se toque otra. Sin ninguna, null.
        /// </summary>
        string TomarAbierta() => null;
    }
}
