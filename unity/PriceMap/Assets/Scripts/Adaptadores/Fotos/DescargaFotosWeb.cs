using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PriceMap.Adaptadores.Red;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Fotos
{
    /// <summary>
    /// La foto de la cuenta (historia 3.5) con el cliente HTTP común (en Android, la red del sistema). Solo https, como
    /// mucho MaximoBytes y 10 s. Nada va al registro: ni la dirección ni la respuesta.
    /// </summary>
    public sealed class DescargaFotosWeb : IDescargaFotos
    {
        /// <summary>Una foto de perfil pesa unos pocos KB; más que esto no se acepta.</summary>
        public const int MaximoBytes = 2 * 1024 * 1024;

        /// <summary>Lado (px) que se pide a Google: el avatar del perfil mide 64 dp (176 px a 2,75).</summary>
        public const int LadoPedido = 256;

        public async Task<Resultado<byte[]>> Descargar(string url, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return Resultado<byte[]>.Fallo(ErroresCuenta.Desconocido);
            var peticion = PeticionHttp.Get(ConTamano(url.Trim()), "PriceMap/1.0");
            peticion.SegundosMaximo = 10;
            peticion.Binaria = true;
            RespuestaHttp r;
            try { r = await ClienteHttp.Pedir(peticion, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return Resultado<byte[]>.Fallo(ErroresCuenta.Desconocido); }
            if (!r.Ok)
                return Resultado<byte[]>.Fallo(r.Resultado == RespuestaHttp.ErrorConexion ? ErroresCuenta.SinConexion : ErroresCuenta.Desconocido);
            if (r.Datos.Length == 0 || r.Datos.Length > MaximoBytes) return Resultado<byte[]>.Fallo(ErroresCuenta.Desconocido);
            return Resultado<byte[]>.Exito(r.Datos);
        }

        static readonly Regex TamanoGoogle = new Regex(@"=s\d+-c$");

        /// <summary>Las fotos de Google llegan a 96 px («=s96-c»): se pide una más grande. Las demás, como estén.</summary>
        internal static string ConTamano(string url) => TamanoGoogle.Replace(url, "=s" + LadoPedido + "-c");
    }
}
