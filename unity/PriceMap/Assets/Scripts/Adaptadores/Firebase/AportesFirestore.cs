using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
namespace PriceMap.Adaptadores.Firebase
{
    public sealed class AportesFirestore : IAportes
    {
        readonly IAlmacen almacen;
        public AportesFirestore(IAlmacen almacen) { this.almacen = almacen; }
        public Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte)
        {
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/") || visita == null || aporte == null || visita.LugarId != aporte.LugarId)
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var publico = new Dictionary<string, object> { ["lugarId"] = aporte.LugarId, ["conceptoId"] = aporte.ConceptoId,
                ["forma"] = aporte.EsTramo ? "tramo" : "fijo", ["creado"] = HoraServidor.Ahora };
            if (aporte.EsTramo) { publico["minCent"] = aporte.MinCent.Value; publico["maxCent"] = aporte.MaxCent; }
            else publico["importeCent"] = aporte.ImporteCent;
            var privado = new Dictionary<string, object>(publico) { ["visitaId"] = visita.Id };
            return almacen.EscribirLote(new (string ruta, IReadOnlyDictionary<string, object> campos)[] {
                ("lugares/" + aporte.LugarId + "/aportes/" + aporte.Id, publico),
                (ServicioCuentas.RutaUsuario(uid) + "/aportes/" + aporte.Id, privado),
                (ServicioVisitas.Coleccion(uid) + "/" + visita.Id, new Dictionary<string, object> {
                    ["aporteHecho"] = true, ["aporteId"] = aporte.Id, ["estado"] = "respondida" })
            });
        }
    }
}
