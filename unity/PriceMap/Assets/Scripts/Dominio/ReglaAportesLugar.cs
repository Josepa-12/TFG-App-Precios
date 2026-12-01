using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Rehace un lugar con los aportes públicos de sus clientes (historia 4.10, parte 2), al leer y sin guardar nada (AD-3).
    /// Cada concepto y cada variante recibe los aportes con su id exacto (<see cref="AportePrecio.De"/>). Con al menos
    /// <see cref="ParametrosNegocio.MinAportesClientes"/> aportes válidos en la ventana: en hostelería, los tramos de
    /// <see cref="TramoGasto.ConceptoGasto"/> dan un concepto nuevo «Gasto por persona» al principio; un id de los conceptos
    /// sugeridos que el lugar no tiene da un concepto nuevo al final con su nombre y unidad. Los demás ids se ignoran.
    /// </summary>
    public static class ReglaAportesLugar
    {
        /// <param name="sugeridos">Conceptos sugeridos del tipo del lugar (historia 4.7); null = ninguno.</param>
        /// <param name="nombreGasto">Nombre del concepto de los tramos («Gasto por persona»).</param>
        /// <param name="unidadGasto">Su unidad («persona»).</param>
        /// <param name="ahora">"Ahora" (AD-12) para la ventana de los conceptos nuevos.</param>
        public static Lugar Mezclar(Lugar lugar, IReadOnlyList<AportePrecio> aportes, IReadOnlyList<ConceptoSugerido> sugeridos,
            string nombreGasto, string unidadGasto, DateTime ahora)
        {
            if (lugar == null) throw new ArgumentNullException(nameof(lugar));
            if (lugar.Publico || aportes == null || aportes.Count == 0) return lugar;

            var conceptos = new List<Concepto>(lugar.Conceptos.Count + 2);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in lugar.Conceptos)
            {
                if (c == null) continue;
                ids.Add(c.Id);
                foreach (var v in c.Variantes) if (v?.Id != null) ids.Add(v.Id);
                conceptos.Add(ConAportes(c, aportes));
            }

            if (lugar.Plantilla == Plantilla.Hosteleria && !ids.Contains(TramoGasto.ConceptoGasto))
            {
                var gasto = Nuevo(lugar, TramoGasto.ConceptoGasto, nombreGasto, unidadGasto, aportes, ahora);
                if (gasto != null) conceptos.Insert(0, gasto);
            }
            ids.Add(TramoGasto.ConceptoGasto); // nunca otra fila con ese id, aunque el catálogo lo trajera

            if (sugeridos != null)
                foreach (var s in sugeridos)
                {
                    if (s == null || !ids.Add(s.Id)) continue; // ya lo tiene el lugar, o el catálogo lo repite
                    var nuevo = Nuevo(lugar, s.Id, s.Nombre, s.Unidad, aportes, ahora);
                    if (nuevo != null) conceptos.Add(nuevo);
                }

            return new Lugar(lugar.Id, lugar.Nombre, lugar.Tipo, lugar.Plantilla, lugar.Posicion, lugar.Direccion, lugar.Publico, conceptos);
        }

        static Concepto ConAportes(Concepto c, IReadOnlyList<AportePrecio> aportes)
        {
            var variantes = new List<Variante>(c.Variantes.Count);
            foreach (var v in c.Variantes)
                variantes.Add(v?.Fuentes == null ? v : new Variante(v.Id, v.Condicion, Juntar(v.Fuentes, AportePrecio.De(aportes, v.Id))));
            return new Concepto(c.Id, c.Area, c.Nombre, c.Unidad, Juntar(c.Fuentes, AportePrecio.De(aportes, c.Id)), variantes);
        }

        // Los aportes que ya traiga la fuente se quedan; los de los clientes se añaden detrás
        static FuentesPrecio Juntar(FuentesPrecio f, IReadOnlyList<AportePrecio> nuevos)
        {
            if (nuevos.Count == 0) return f;
            var todos = new List<AportePrecio>(f.Aportes.Count + nuevos.Count);
            todos.AddRange(f.Aportes);
            todos.AddRange(nuevos);
            return new FuentesPrecio(f.Plantilla, f.Web, f.Declaraciones, todos);
        }

        // Concepto nuevo solo si sus aportes llegan al precio de los clientes (≥ 3 válidos en la ventana)
        static Concepto Nuevo(Lugar lugar, string id, string nombre, string unidad, IReadOnlyList<AportePrecio> aportes, DateTime ahora)
        {
            var suyos = AportePrecio.De(aportes, id);
            if (suyos.Count < ParametrosNegocio.MinAportesClientes) return null;
            var fuentes = new FuentesPrecio(lugar.Plantilla, null, null, suyos);
            if (CalculadoraPrecio.Calcular(fuentes, ahora).Origen.Tipo != TipoOrigen.Clientes) return null;
            return new Concepto(id, "", nombre, unidad, fuentes);
        }
    }
}
