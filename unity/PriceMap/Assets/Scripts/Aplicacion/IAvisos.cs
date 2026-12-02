using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Puerto de los avisos de precio (historia 7.1).</summary>
    public interface IAvisos
    {
        /// <summary>
        /// Guarda el aviso público y la copia privada en un solo lote. True si se envió; false si ese usuario ya avisó de ese
        /// concepto hoy. Como las demás escrituras, sin conexión termina al confirmar el servidor (queda en la cola).
        /// </summary>
        Task<Resultado<bool>> Crear(string uid, Aviso aviso);
    }
}
