using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Rehace un lugar con lo que declara su negocio (historia 8.3), al leer y sin guardar nada (AD-3). Una declaración con el
    /// id de un concepto del lugar (también uno de la web) se suma a sus fuentes y manda sobre la web (CalculadoraPrecio); con un
    /// id nuevo da un concepto nuevo al final. Lo mismo con las variantes (id «concepto@variante»). Las declaraciones que no
    /// valen (ReglaDeclaracion.Validar) se ignoran.
    /// </summary>
    public static class ReglaDeclaracionesLugar
    {
        public static Lugar Mezclar(Lugar lugar, IReadOnlyList<ConceptoDeclarado> declarados)
        {
            if (lugar == null) throw new ArgumentNullException(nameof(lugar));
            if (lugar.Publico || declarados == null || declarados.Count == 0) return lugar;

            var porId = new Dictionary<string, ConceptoDeclarado>(StringComparer.Ordinal);
            foreach (var d in declarados)
                if (d != null && !string.IsNullOrEmpty(d.Id) && ReglaDeclaracion.Validar(d, null, false).Count == 0) porId[d.Id] = d;
            if (porId.Count == 0) return lugar;

            var conceptos = new List<Concepto>(lugar.Conceptos.Count + porId.Count);
            var vistos = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in lugar.Conceptos)
            {
                if (c == null) continue;
                vistos.Add(c.Id);
                conceptos.Add(porId.TryGetValue(c.Id, out var d) ? Sumar(lugar, c, d) : c);
            }
            foreach (var d in declarados)
            {
                if (d == null || !porId.TryGetValue(d.Id, out var valido) || !ReferenceEquals(valido, d) || !vistos.Add(d.Id)) continue;
                conceptos.Add(Nuevo(lugar, d));
            }
            return new Lugar(lugar.Id, lugar.Nombre, lugar.Tipo, lugar.Plantilla, lugar.Posicion, lugar.Direccion, lugar.Publico, conceptos);
        }

        static Concepto Sumar(Lugar lugar, Concepto c, ConceptoDeclarado d)
        {
            var variantes = new List<Variante>(c.Variantes);
            foreach (var dv in d.Variantes)
            {
                string id = c.Id + "@" + dv.Id;
                int i = variantes.FindIndex(v => v?.Id == id);
                if (i < 0) variantes.Add(NuevaVariante(lugar, c.Id, dv, d.Actualizado));
                else variantes[i] = new Variante(id, ReglaDeclaracion.Condicion(dv), ConDeclaracion(variantes[i].Fuentes, dv.Forma, dv.ImporteCent, dv.MaxCent, d.Actualizado));
            }
            var unidad = string.IsNullOrWhiteSpace(c.Unidad) ? (d.Unidad ?? "").Trim() : c.Unidad;
            return new Concepto(c.Id, c.Area, c.Nombre, unidad, ConDeclaracion(c.Fuentes, d.Forma, d.ImporteCent, d.MaxCent, d.Actualizado), variantes);
        }

        static Concepto Nuevo(Lugar lugar, ConceptoDeclarado d)
        {
            var variantes = new List<Variante>(d.Variantes.Count);
            foreach (var dv in d.Variantes) variantes.Add(NuevaVariante(lugar, d.Id, dv, d.Actualizado));
            var fuentes = new FuentesPrecio(lugar.Plantilla, null, new[] { ReglaDeclaracion.ADeclaracion(d.Forma, d.ImporteCent, d.MaxCent, d.Actualizado) });
            return new Concepto(d.Id, d.Area ?? "", d.Nombre.Trim(), (d.Unidad ?? "").Trim(), fuentes, variantes);
        }

        static Variante NuevaVariante(Lugar lugar, string conceptoId, VarianteDeclarada dv, DateTime fecha)
        {
            var fuentes = new FuentesPrecio(lugar.Plantilla, null, new[] { ReglaDeclaracion.ADeclaracion(dv.Forma, dv.ImporteCent, dv.MaxCent, fecha) });
            return new Variante(conceptoId + "@" + dv.Id, ReglaDeclaracion.Condicion(dv), fuentes);
        }

        // La declaración se añade detrás de las que ya hubiera; la web y los aportes se quedan como estaban
        static FuentesPrecio ConDeclaracion(FuentesPrecio f, FormaDeclarada forma, int importe, int max, DateTime fecha)
        {
            var todas = new List<Declaracion>(f.Declaraciones) { ReglaDeclaracion.ADeclaracion(forma, importe, max, fecha) };
            return new FuentesPrecio(f.Plantilla, f.Web, todas, f.Aportes);
        }
    }
}
