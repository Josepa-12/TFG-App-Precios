using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public interface IVisitas
    {
        IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar);
        /// <summary>True si se creó; false si ya existía. Solo termina al confirmar o fallar.</summary>
        Task<Resultado<bool>> Crear(string uid, Visita visita);
    }
}
