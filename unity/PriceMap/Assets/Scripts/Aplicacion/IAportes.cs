using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public interface IAportes
    {
        Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte);
    }
}
