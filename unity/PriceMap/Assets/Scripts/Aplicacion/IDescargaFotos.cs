using System.Threading;
using System.Threading.Tasks;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto para descargar la foto de la cuenta (historia 3.5: la de Google, en el avatar). Responde en el hilo principal y
    /// los fallos llegan con un código de ErroresCuenta, nunca como excepción (salvo la cancelación). La dirección nunca va al
    /// registro.
    /// </summary>
    public interface IDescargaFotos
    {
        /// <summary>Los bytes de la imagen (PNG o JPEG) de esa dirección https.</summary>
        Task<Resultado<byte[]>> Descargar(string url, CancellationToken ct);
    }
}
