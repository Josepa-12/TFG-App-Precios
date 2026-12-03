using System;
using System.Collections.Generic;
using System.Linq;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Gasto estimado del plan (historia 9.2, FR55, AD-10): suma en céntimos el precio mostrado de lo que se usará en cada
    /// parada. Hostelería (rango por persona) y lo demás se multiplican por las personas; lo que se cobra una vez para el
    /// grupo (por su unidad: <see cref="ParametrosNegocio.PlanUnidadesPorGrupo"/>) cuenta una sola vez. «Desde» suma el mínimo;
    /// «a consultar» y sin precio no suman. Sin propinas ni transporte. Pura: nada se guarda (AD-3).
    /// </summary>
    public static class CalculadoraPlan
    {
        internal static int Limitar(long cent) => cent > int.MaxValue ? int.MaxValue : (int)cent;

        /// <summary>La unidad se cobra una vez para el grupo (sin mayúsculas ni tildes).</summary>
        public static bool EsPorGrupo(string unidad)
        {
            string n = ReglaBusqueda.Normalizar(unidad);
            if (n.Length == 0) return false;
            foreach (var u in ParametrosNegocio.PlanUnidadesPorGrupo)
                if (ReglaBusqueda.Normalizar(u) == n) return true;
            return false;
        }

        /// <param name="lugarDe">Lugar de esa parada con los aportes de ahora, o null si ya no existe.</param>
        /// <param name="ahora">Hora para calcular los precios (como la ficha).</param>
        /// <param name="ahoraLocal">Hora local del lugar, para la variante vigente.</param>
        public static GastoPlan Calcular(Plan plan, Func<string, Lugar> lugarDe, DateTime ahora, DateTime ahoraLocal)
        {
            if (plan == null) return GastoPlan.Vacio;
            var paradas = new List<GastoParada>();
            foreach (var parada in plan.Paradas)
                paradas.Add(DeParada(parada, parada.EsPunto ? null : lugarDe?.Invoke(parada.Id), plan.Personas, ahora, ahoraLocal));
            return new GastoPlan(plan.Personas, paradas);
        }

        /// <summary>Gasto de una parada: un punto no tiene precio; un lugar que ya no existe no cuenta.</summary>
        public static GastoParada DeParada(Parada parada, Lugar lugar, int personas, DateTime ahora, DateTime ahoraLocal)
        {
            if (parada.EsPunto) return GastoParada.SinPrecio;
            if (lugar == null) return GastoParada.Huerfana;

            var elegidos = new List<Concepto>();
            foreach (var id in parada.Conceptos)
            {
                var c = lugar.Conceptos.FirstOrDefault(x => x != null && x.Id == id);
                if (c != null && !elegidos.Contains(c)) elegidos.Add(c);
            }
            // Sin conceptos marcados (o ya no existen): el rango en hostelería o el primero con precio
            if (elegidos.Count == 0)
            {
                Concepto defecto = null;
                if (lugar.Plantilla == Plantilla.Hosteleria)
                    defecto = lugar.Conceptos.FirstOrDefault(c => c != null && PrecioDe(c, ahora, ahoraLocal)?.Forma == FormaPrecio.Rango);
                defecto ??= lugar.Conceptos.FirstOrDefault(c => c != null && PrecioDe(c, ahora, ahoraLocal) != null);
                if (defecto != null) elegidos.Add(defecto);
            }

            var lineas = new List<LineaGasto>();
            foreach (var c in elegidos)
            {
                var valor = PrecioDe(c, ahora, ahoraLocal);
                if (valor == null) continue;
                bool grupo = EsPorGrupo(c.Unidad);
                var v = valor.Value;
                lineas.Add(new LineaGasto(c.Id, c.Nombre, grupo, grupo ? 1 : personas, v.MinCent,
                    v.Forma == FormaPrecio.Rango ? v.MaxCent : v.ImporteCent, v.Forma == FormaPrecio.Desde));
            }
            return lineas.Count == 0 ? GastoParada.SinPrecio : new GastoParada(EstadoGasto.Calculado, lineas);
        }

        /// <summary>
        /// El precio que se usa de un concepto: el de la variante vigente si tiene importe y, si no, el del concepto
        /// (web, declarado o clientes, como en la ficha); null si no hay importe ("a consultar" o sin precio).
        /// </summary>
        public static ValorPrecio? PrecioDe(Concepto concepto, DateTime ahora, DateTime ahoraLocal)
        {
            if (concepto == null) return null;
            var mostradas = new List<(Variante v, PrecioMostrado p)>();
            foreach (var v in concepto.Variantes)
            {
                if (v?.Condicion == null || v.Fuentes == null) continue;
                var pv = CalculadoraPrecio.Calcular(v.Fuentes, ahora);
                if (!pv.TienePrecio && !pv.EsConsultar) continue; // como la ficha: sin nada que mostrar, no cuenta
                mostradas.Add((v, pv));
            }
            var vigente = ReglaVariantes.Vigente(mostradas.ConvertAll(m => m.v), ahoraLocal);
            if (vigente != null)
            {
                var pv = mostradas.First(m => ReferenceEquals(m.v, vigente)).p;
                if (pv.TienePrecio && pv.Valor.Value.EsValido) return pv.Valor;
            }
            var basico = CalculadoraPrecio.Calcular(concepto.Fuentes, ahora);
            return basico.TienePrecio && basico.Valor.Value.EsValido ? basico.Valor : null;
        }
    }
}
