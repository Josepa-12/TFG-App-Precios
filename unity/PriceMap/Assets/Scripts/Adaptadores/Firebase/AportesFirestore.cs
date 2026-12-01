using System.Collections.Generic;
using System.Linq;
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
        public System.IDisposable EscucharPendientes(string uid, System.Action<Resultado<IReadOnlyList<CopiaAporte>>> alCambiar)
        {
            if (alCambiar == null) throw new System.ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/"))
            { alCambiar(Resultado<IReadOnlyList<CopiaAporte>>.Fallo(ErroresServidor.NoValido)); return null; }
            return almacen.EscucharColeccionConPendientes(ServicioCuentas.RutaUsuario(uid) + "/aportes", r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<CopiaAporte>>.Exito(r.Valor.Where(d => d?.Documento?.Existe == true).Select(Copia).ToArray())
                : Resultado<IReadOnlyList<CopiaAporte>>.Fallo(r.Error)));
        }

        // La copia privada tiene la forma fija del aporte público (más visitaId)
        static CopiaAporte Copia(DocumentoConId d)
        {
            var c = d.Documento.Campos;
            Aporte aporte = null;
            try
            {
                string lugar = c.TryGetValue("lugarId", out var l) ? l as string : null;
                string forma = c.TryGetValue("forma", out var f) ? f as string : null;
                if (forma == "tramo")
                {
                    int? min = Entero(c, "minCent"); int? max = Entero(c, "maxCent");
                    // Tramo abierto: maxCent nulo o sin la clave
                    bool sinMaximo = !c.TryGetValue("maxCent", out var m) || m == null;
                    var tramo = TramoGasto.Todos.FirstOrDefault(t => min == t.MinCent && (t.MaxCent == null ? sinMaximo : max == t.MaxCent));
                    if (tramo != null) aporte = Aporte.DeTramo(lugar, tramo, d.Id);
                }
                else if (forma == "fijo" && Entero(c, "importeCent") is int importe)
                    aporte = Aporte.DeCopia(d.Id, lugar, c.TryGetValue("conceptoId", out var k) ? k as string : null, importe);
            }
            catch (System.ArgumentException) { aporte = null; }
            return new CopiaAporte(d.Id, aporte, d.Documento.PorEnviar);
        }

        internal static int? Entero(IReadOnlyDictionary<string, object> campos, string clave)
        {
            if (!campos.TryGetValue(clave, out var valor)) return null;
            switch (valor)
            {
                case int i: return i;
                case long n when n >= int.MinValue && n <= int.MaxValue: return (int)n;
                case double x when x == System.Math.Floor(x) && x >= int.MinValue && x <= int.MaxValue: return (int)x;
                default: return null;
            }
        }

        public Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion)
        {
            if (string.IsNullOrWhiteSpace(uid) || visita == null || valoracion == null || visita.LugarId != valoracion.LugarId) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var publico = new Dictionary<string, object> { ["lugarId"] = valoracion.LugarId, ["criterios"] = new Dictionary<string, object>(valoracion.Criterios.ToDictionary(x => x.Key, x => (object)x.Value)), ["creado"] = HoraServidor.Ahora };
            var privado = new Dictionary<string, object>(publico) { ["visitaId"] = visita.Id };
            return almacen.EscribirLote(new[] { ("lugares/" + valoracion.LugarId + "/valoraciones/" + valoracion.Id, (IReadOnlyDictionary<string, object>)publico), (ServicioCuentas.RutaUsuario(uid) + "/valoraciones/" + valoracion.Id, (IReadOnlyDictionary<string, object>)privado), (ServicioVisitas.Coleccion(uid) + "/" + visita.Id, (IReadOnlyDictionary<string, object>)new Dictionary<string, object> { ["valoracionId"] = valoracion.Id }) });
        }
    }
}
