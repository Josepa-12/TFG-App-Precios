using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Regla de «en revisión» (historia 7.2; AD-3, AD-14), pura. Por concepto (o variante, con su id exacto): la suma de los
    /// pesos de sus avisos «el precio ha cambiado» y «ya no se ofrece» posteriores a su último aporte llega a
    /// <see cref="ParametrosNegocio.RevisionPuntos"/>. Los avisos de «cerrado» (concepto «*») se comparan con el último aporte
    /// de cualquier concepto del lugar; si llegan al umbral, hay <see cref="Revision.PosibleCierre"/> y todos los conceptos
    /// están en revisión. «Oferta caducada» no cuenta aquí. Solo cuentan los avisos de los últimos
    /// <see cref="ParametrosNegocio.RevisionMeses"/> meses (sin aportes, es la única condición). Fechas en UTC y nunca
    /// después de «ahora» (reloj desfasado), como en <see cref="CalculadoraPrecio"/>. Un aporte posterior a los avisos
    /// (una confirmación, o otro precio) los deja fuera: la revisión se cierra sola.
    /// </summary>
    public static class ReglaRevision
    {
        static DateTime Utc(DateTime t) => t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : t;

        public static Revision Calcular(IEnumerable<Aviso> avisos, IEnumerable<AportePrecio> aportes, DateTime ahora)
        {
            if (avisos == null) return Revision.Ninguna;
            var ahoraUtc = Utc(ahora);
            var limite = ahoraUtc.AddMonths(-ParametrosNegocio.RevisionMeses);

            // Último aporte de cada concepto y de cualquiera
            var ultimo = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            DateTime? ultimoCualquiera = null;
            if (aportes != null)
                foreach (var a in aportes)
                {
                    if (a == null || !a.EsValido) continue;
                    var t = Recortar(Utc(a.Creado), ahoraUtc);
                    if (!ultimo.TryGetValue(a.ConceptoId, out var previo) || t > previo) ultimo[a.ConceptoId] = t;
                    if (!ultimoCualquiera.HasValue || t > ultimoCualquiera.Value) ultimoCualquiera = t;
                }

            double cierre = 0;
            var sumas = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var av in avisos)
            {
                if (av == null || av.Tipo == TipoAviso.OfertaCaducada) continue;
                var t = Recortar(Utc(av.Creado), ahoraUtc);
                if (t < limite) continue;
                if (av.EsDelNegocio)
                {
                    if (av.Tipo != TipoAviso.Cerrado) continue;
                    if (ultimoCualquiera.HasValue && t <= ultimoCualquiera.Value) continue;
                    cierre += av.Peso;
                }
                else
                {
                    if (av.Tipo == TipoAviso.Cerrado) continue;
                    if (ultimo.TryGetValue(av.ConceptoId, out var ultimoSuyo) && t <= ultimoSuyo) continue;
                    sumas.TryGetValue(av.ConceptoId, out var suma);
                    sumas[av.ConceptoId] = suma + av.Peso;
                }
            }

            var enRevision = new List<string>();
            foreach (var par in sumas)
                if (par.Value >= ParametrosNegocio.RevisionPuntos) enRevision.Add(par.Key);
            return new Revision(cierre >= ParametrosNegocio.RevisionPuntos, enRevision);
        }

        /// <summary>
        /// Historia 8.5: los puntos que suma cada concepto (o variante) con sus avisos vigentes, con las mismas condiciones que
        /// <see cref="Calcular"/> (últimos meses, posteriores a su último aporte, sin «oferta caducada»). El concepto
        /// <see cref="Aviso.TodoElNegocio"/> lleva los puntos de «cerrado». Solo salen los que suman algo. No toca
        /// <see cref="Calcular"/>: el panel del negocio enseña «En revisión (3 puntos)».
        /// </summary>
        public static IReadOnlyDictionary<string, double> Puntos(IEnumerable<Aviso> avisos, IEnumerable<AportePrecio> aportes, DateTime ahora)
        {
            var resultado = new Dictionary<string, double>(StringComparer.Ordinal);
            if (avisos == null) return resultado;
            var ahoraUtc = Utc(ahora);
            var limite = ahoraUtc.AddMonths(-ParametrosNegocio.RevisionMeses);
            var ultimo = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            DateTime? ultimoCualquiera = null;
            if (aportes != null)
                foreach (var a in aportes)
                {
                    if (a == null || !a.EsValido) continue;
                    var t = Recortar(Utc(a.Creado), ahoraUtc);
                    if (!ultimo.TryGetValue(a.ConceptoId, out var previo) || t > previo) ultimo[a.ConceptoId] = t;
                    if (!ultimoCualquiera.HasValue || t > ultimoCualquiera.Value) ultimoCualquiera = t;
                }
            foreach (var av in avisos)
            {
                if (av == null || av.Tipo == TipoAviso.OfertaCaducada) continue;
                var t = Recortar(Utc(av.Creado), ahoraUtc);
                if (t < limite) continue;
                if (av.EsDelNegocio)
                {
                    if (av.Tipo != TipoAviso.Cerrado || (ultimoCualquiera.HasValue && t <= ultimoCualquiera.Value)) continue;
                }
                else
                {
                    if (av.Tipo == TipoAviso.Cerrado) continue;
                    if (ultimo.TryGetValue(av.ConceptoId, out var ultimoSuyo) && t <= ultimoSuyo) continue;
                }
                resultado.TryGetValue(av.ConceptoId, out var suma);
                resultado[av.ConceptoId] = suma + av.Peso;
            }
            return resultado;
        }

        static DateTime Recortar(DateTime t, DateTime ahora) => t > ahora ? ahora : t;
    }
}
