using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public interface INegocio
    {
        Task<Resultado<Propiedad>> De(string lugarId);
        Task<Resultado<string>> Contacto(string lugarId);
        Task<Resultado<bool>> Crear(string uid, string lugarId, EstadoPropiedad estado);
        Task<Resultado<bool>> Promover(string lugarId);
        IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<string>>> alCambiar);
    }
}
