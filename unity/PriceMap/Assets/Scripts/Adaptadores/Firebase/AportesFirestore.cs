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
        public Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte) => Crear(uid, visita, aporte, null);

        public Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte, Recompensa recompensa)
        {
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/") || visita == null || aporte == null || visita.LugarId != aporte.LugarId)
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var publico = new Dictionary<string, object> { ["lugarId"] = aporte.LugarId, ["conceptoId"] = aporte.ConceptoId,
                ["forma"] = aporte.EsTramo ? "tramo" : "fijo", ["creado"] = HoraServidor.Ahora };
            if (aporte.EsTramo) { publico["minCent"] = aporte.MinCent.Value; publico["maxCent"] = aporte.MaxCent; }
            else publico["importeCent"] = aporte.ImporteCent;
            var privado = new Dictionary<string, object>(publico) { ["visitaId"] = visita.Id };
            // 6.1: el tipo (confirmación, otro precio, pionero) solo en la copia privada y en un aporte fijo
            if (!aporte.EsTramo && (aporte.Tipo == "confirmacion" || aporte.Tipo == "distinto" || aporte.Tipo == "pionero"))
                privado["tipo"] = aporte.Tipo;
            var lote = new List<(string ruta, IReadOnlyDictionary<string, object> campos)> {
                ("lugares/" + aporte.LugarId + "/aportes/" + aporte.Id, publico),
                (ServicioCuentas.RutaUsuario(uid) + "/aportes/" + aporte.Id, privado),
                (ServicioVisitas.Coleccion(uid) + "/" + visita.Id, new Dictionary<string, object> {
                    ["aporteHecho"] = true, ["aporteId"] = aporte.Id, ["estado"] = "respondida" })
            };
            AnadirRecompensa(lote, uid, ColeccionAportes, aporte.Id, recompensa, contarAporte: true);
            return almacen.EscribirLote(lote);
        }

        /// <summary>4.11: campos de «usuarios/&lt;uid&gt;» que nombran la copia privada nueva del lote con la recompensa.</summary>
        public const string CampoRecompensaColeccion = "recompensaColeccion", CampoRecompensaId = "recompensaId";
        public const string ColeccionAportes = "aportes", ColeccionValoraciones = "valoraciones";

        /// <summary>5.4: contador de aportes de precio de «usuarios/&lt;uid&gt;» (la reputación sale de él).</summary>
        public const string CampoAportes = "aportes";

        // Monedas y XP con incremento atómico, en el mismo lote: solo cuentan si el servidor lo acepta (también en cola).
        // 5.4: el lote de un aporte de precio sube además «aportes» en 1 (con o sin recompensa; nombra la copia privada nueva).
        static void AnadirRecompensa(List<(string ruta, IReadOnlyDictionary<string, object> campos)> lote, string uid,
            string coleccion, string id, Recompensa recompensa, bool contarAporte)
        {
            bool premio = recompensa != null && recompensa.Monedas > 0 && recompensa.Xp > 0;
            if (!premio && !contarAporte) return;
            var campos = new Dictionary<string, object> { [CampoRecompensaColeccion] = coleccion, [CampoRecompensaId] = id };
            if (premio) { campos["monedas"] = new Incremento(recompensa.Monedas); campos["xp"] = new Incremento(recompensa.Xp); }
            if (contarAporte) campos[CampoAportes] = new Incremento(1);
            lote.Add((ServicioCuentas.RutaUsuario(uid), campos));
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
                    aporte = Aporte.DeCopia(d.Id, lugar, c.TryGetValue("conceptoId", out var k) ? k as string : null, importe,
                        c.TryGetValue("tipo", out var t) ? t as string : null);
            }
            catch (System.ArgumentException) { aporte = null; }
            return new CopiaAporte(d.Id, aporte, d.Documento.PorEnviar, c.TryGetValue("creado", out var creado) && creado is System.DateTime fecha ? fecha : (System.DateTime?)null);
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

        public Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion) => Valorar(uid, visita, valoracion, null);

        public Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion, Recompensa recompensa)
        {
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/") || visita == null || valoracion == null || visita.LugarId != valoracion.LugarId) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var publico = new Dictionary<string, object> { ["lugarId"] = valoracion.LugarId, ["criterios"] = new Dictionary<string, object>(valoracion.Criterios.ToDictionary(x => x.Key, x => (object)x.Value)), ["creado"] = HoraServidor.Ahora };
            var privado = new Dictionary<string, object>(publico) { ["visitaId"] = visita.Id };
            var lote = new List<(string ruta, IReadOnlyDictionary<string, object> campos)> {
                ("lugares/" + valoracion.LugarId + "/valoraciones/" + valoracion.Id, publico),
                (ServicioCuentas.RutaUsuario(uid) + "/valoraciones/" + valoracion.Id, privado),
                (ServicioVisitas.Coleccion(uid) + "/" + visita.Id, new Dictionary<string, object> { ["valoracionId"] = valoracion.Id })
            };
            AnadirRecompensa(lote, uid, ColeccionValoraciones, valoracion.Id, recompensa, contarAporte: false);
            return almacen.EscribirLote(lote);
        }
    }
}
