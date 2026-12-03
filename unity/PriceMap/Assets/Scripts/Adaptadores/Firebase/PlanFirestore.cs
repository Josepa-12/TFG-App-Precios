using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// El plan de tarde sobre <see cref="IAlmacen"/> (historia 9.1): campo «plan» de «usuarios/&lt;uid&gt;» con
    /// <c>personas</c> y <c>paradas</c> (lista de mapas: <c>lugarId</c>+<c>conceptos</c>, o <c>id</c>+<c>nombre</c>+<c>lat</c>+
    /// <c>lon</c>+<c>direccion</c>). Lo que no cumple la forma no cuenta: un campo ausente o ilegible es un plan vacío, y una
    /// parada ilegible se salta.
    /// </summary>
    public sealed class PlanFirestore : IPlan
    {
        public const string Campo = "plan";
        readonly IAlmacen almacen;
        public PlanFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        static bool Valido(string uid) => !string.IsNullOrWhiteSpace(uid) && !uid.Contains("/");

        public IDisposable Escuchar(string uid, Action<Resultado<Plan>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (!Valido(uid)) { alCambiar(Resultado<Plan>.Fallo(ErroresServidor.NoValido)); return null; }
            return almacen.Escuchar(ServicioCuentas.RutaUsuario(uid), r => alCambiar(r.Ok
                ? Resultado<Plan>.Exito(Leer(r.Valor))
                : Resultado<Plan>.Fallo(r.Error)));
        }

        /// <summary>El plan que dice el documento; vacío si no hay o no se entiende.</summary>
        public static Plan Leer(Documento documento)
        {
            if (documento == null || !documento.Existe || !documento.Campos.TryGetValue(Campo, out var valor)) return Plan.Vacio;
            if (!(valor is IReadOnlyDictionary<string, object> mapa)) return Plan.Vacio;
            int personas = ParametrosNegocio.PlanPersonasMinimo;
            if (mapa.TryGetValue("personas", out var p) && (p is long || p is int || p is double))
            {
                double d = Convert.ToDouble(p);
                if (d >= ParametrosNegocio.PlanPersonasMinimo && d <= ParametrosNegocio.PlanPersonasMaximo && d == Math.Floor(d))
                    personas = (int)d;
            }
            var paradas = new List<Parada>();
            if (mapa.TryGetValue("paradas", out var lista) && lista is System.Collections.IEnumerable items && !(lista is string))
                foreach (var item in items)
                {
                    if (paradas.Count >= ParametrosNegocio.PlanParadasMaximo) break;
                    var parada = LeerParada(item as IReadOnlyDictionary<string, object>);
                    if (parada != null) paradas.Add(parada);
                }
            return new Plan(personas, paradas);
        }

        static Parada LeerParada(IReadOnlyDictionary<string, object> m)
        {
            if (m == null) return null;
            if (m.TryGetValue("lugarId", out var l) && l is string lugarId && lugarId.Length > 0)
            {
                var conceptos = new List<string>();
                if (m.TryGetValue("conceptos", out var cs) && cs is System.Collections.IEnumerable lista && !(cs is string))
                    foreach (var c in lista) if (c is string id && id.Length > 0 && !conceptos.Contains(id)) conceptos.Add(id);
                return Parada.DeLugar(lugarId, conceptos);
            }
            if (m.TryGetValue("id", out var i) && i is string idPunto && ReglaPlan.IdPuntoValido(idPunto)
                && m.TryGetValue("nombre", out var n) && n is string nombre && ReglaPlan.NombreValido(nombre)
                && m.TryGetValue("lat", out var la) && Numero(la, -90, 90, out var lat)
                && m.TryGetValue("lon", out var lo) && Numero(lo, -180, 180, out var lon))
            {
                m.TryGetValue("direccion", out var dir);
                return Parada.DePunto(idPunto, nombre.Trim(), new Coordenada(lat, lon), dir as string ?? "");
            }
            return null;
        }

        static bool Numero(object v, double min, double max, out double n)
        {
            n = 0;
            if (!(v is double || v is long || v is int || v is float)) return false;
            n = Convert.ToDouble(v);
            return n >= min && n <= max;
        }

        /// <summary>El plan como mapa completo para «usuarios/&lt;uid&gt;».plan.</summary>
        public static Dictionary<string, object> Mapa(Plan plan) => new Dictionary<string, object>
        {
            ["personas"] = (long)plan.Personas,
            ["paradas"] = plan.Paradas.Select(Mapa).ToList(),
        };

        static object Mapa(Parada p)
        {
            if (!p.EsPunto)
                return new Dictionary<string, object> { ["lugarId"] = p.Id, ["conceptos"] = p.Conceptos.ToList() };
            return new Dictionary<string, object>
            {
                ["id"] = p.Id, ["nombre"] = p.Nombre, ["lat"] = p.Posicion.Latitud, ["lon"] = p.Posicion.Longitud,
                ["direccion"] = p.Direccion ?? "",
            };
        }

        public Task<Resultado<bool>> Guardar(string uid, Plan plan)
        {
            if (!Valido(uid) || plan == null) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Escribir(ServicioCuentas.RutaUsuario(uid), new Dictionary<string, object> { [Campo] = Mapa(plan) });
        }
    }
}
