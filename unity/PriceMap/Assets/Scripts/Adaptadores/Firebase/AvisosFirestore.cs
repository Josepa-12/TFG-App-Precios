using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Avisos de precio sobre <see cref="IAlmacen"/> (historia 7.1): un lote con el aviso público
    /// «lugares/&lt;id&gt;/avisos/&lt;avisoId&gt;» (sin autor) y la copia privada
    /// «usuarios/&lt;uid&gt;/avisos/&lt;lugar&gt;_&lt;concepto&gt;_&lt;AAAAMMDD&gt;», que guarda el mismo avisoId.
    /// </summary>
    public sealed class AvisosFirestore : IAvisos
    {
        public const string Coleccion = "avisos";
        readonly IAlmacen almacen;
        public AvisosFirestore(IAlmacen almacen) { this.almacen = almacen; }

        public static string RutaCopia(string uid, string copiaId) => ServicioCuentas.RutaUsuario(uid) + "/" + Coleccion + "/" + copiaId;

        public async Task<Resultado<bool>> Crear(string uid, Aviso aviso)
        {
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/") || aviso == null)
                return Resultado<bool>.Fallo(ErroresServidor.NoValido);
            var rutaCopia = RutaCopia(uid, aviso.CopiaId);
            // Si ya está (también en la cola del móvil), no se vuelve a escribir. Sin conexión y sin copia no se sabe:
            // se escribe igual y, si fuera repetido, las reglas lo rechazarán al llegar.
            var lectura = await almacen.Leer(rutaCopia);
            if (lectura.Ok) { if (lectura.Valor.Existe) return Resultado<bool>.Exito(false); }
            else if (lectura.Error != ErroresServidor.SinConexion) return Resultado<bool>.Fallo(lectura.Error);

            var publico = new Dictionary<string, object>
            {
                ["lugarId"] = aviso.LugarId, ["conceptoId"] = aviso.ConceptoId, ["tipo"] = TiposAviso.Texto(aviso.Tipo),
                ["peso"] = aviso.Peso, ["creado"] = HoraServidor.Ahora,
            };
            var privado = new Dictionary<string, object>(publico) { ["avisoId"] = aviso.Id };
            return await almacen.EscribirLote(new List<(string ruta, IReadOnlyDictionary<string, object> campos)>
            {
                ("lugares/" + aviso.LugarId + "/avisos/" + aviso.Id, publico),
                (rutaCopia, privado),
            });
        }
    }
}
