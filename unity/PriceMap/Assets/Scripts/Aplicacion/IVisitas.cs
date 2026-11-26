using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public interface IVisitas
    {
        IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar);
        /// <summary>
        /// True si se creó (con el estado inicial de la visita: nueva o, sin notificaciones, pendiente); false si ya existía.
        /// Solo termina al confirmar o fallar.
        /// </summary>
        Task<Resultado<bool>> Crear(string uid, Visita visita);
        /// <summary>
        /// Cambia solo el estado (historia 4.3; la regla de la 4.1 lo permite). Como Escribir: se ve al momento y termina
        /// al confirmarlo el servidor.
        /// </summary>
        Task<Resultado<bool>> CambiarEstado(string uid, string visitaId, EstadoVisita estado) =>
            Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoDisponible));
    }
}
