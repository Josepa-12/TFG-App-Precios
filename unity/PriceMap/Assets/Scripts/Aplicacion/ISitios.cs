using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public sealed class Sitio
    {
        public Lugar Lugar { get; }
        public bool Confirmado { get; }
        public long Si { get; }
        public long No { get; }
        public EstadoSitio Estado => ReglaSitio.Estado(Confirmado, Si, No);
        public Sitio(Lugar lugar, bool confirmado = false, long si = 0, long no = 0)
        { Lugar = lugar; Confirmado = confirmado; Si = si; No = no; }
    }
    public interface ISitios
    {
        Task<Resultado<bool>> Crear(string uid, Sitio sitio, string dia);
        Task<Resultado<bool>> Votar(string uid, string lugarId, bool existe);
        Task<Resultado<bool>> Premiar(string uid, string lugarId);
        IDisposable Escuchar(Action<Resultado<IReadOnlyList<Sitio>>> alCambiar);
    }
}
