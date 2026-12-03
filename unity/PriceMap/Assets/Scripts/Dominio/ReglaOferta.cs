using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    /// <summary>Qué está mal en una oferta que se va a publicar (historia 8.4); los errores salen junto a su campo.</summary>
    public enum ErrorOferta { TextoCorto, TextoLargo, PrecioCero, PrecioAlto, FinPasado, FinLejano }

    /// <summary>
    /// Reglas puras de las ofertas (historia 8.4, FR46, NFR-6): validación, fin del día local, id y vigencia. Las reglas de
    /// Firestore repiten los límites (texto 5–120, precio entero &gt; 0, fin en el futuro y a no más de 91 días).
    /// </summary>
    public static class ReglaOferta
    {
        public const int TextoMinimo = 5, TextoMaximo = 120;
        /// <summary>Días desde hoy que puede durar una oferta como mucho (hoy cuenta como el día 0).</summary>
        public const int DiasMaximo = 90;
        /// <summary>Avisos «ya no está vigente» (de cuentas distintas del mismo día cuentan cada uno) que la quitan.</summary>
        public const int AvisosParaQuitar = 3;
        /// <summary>Ofertas vigentes que puede tener un local a la vez (lo vigila la app; las reglas no cuentan).</summary>
        public const int VigentesMaximo = 3;

        /// <summary>Los errores, todos a la vez. <paramref name="diaFin"/> y <paramref name="hoy"/> son fechas locales (solo cuenta el día).</summary>
        public static IReadOnlyList<ErrorOferta> Validar(string texto, int? precioCent, DateTime diaFin, DateTime hoy)
        {
            var errores = new List<ErrorOferta>();
            int largo = (texto ?? "").Trim().Length;
            if (largo < TextoMinimo) errores.Add(ErrorOferta.TextoCorto);
            else if ((texto ?? "").Length > TextoMaximo) errores.Add(ErrorOferta.TextoLargo);
            if (precioCent.HasValue)
            {
                if (precioCent.Value <= 0) errores.Add(ErrorOferta.PrecioCero);
                else if (precioCent.Value > ParametrosNegocio.AporteMaximoCent) errores.Add(ErrorOferta.PrecioAlto);
            }
            if (diaFin.Date < hoy.Date) errores.Add(ErrorOferta.FinPasado);
            else if ((diaFin.Date - hoy.Date).TotalDays > DiasMaximo) errores.Add(ErrorOferta.FinLejano);
            return errores;
        }

        /// <summary>El instante (UTC) en que acaba ese día local: la medianoche que lo cierra.</summary>
        public static DateTime FinDelDia(DateTime diaLocal)
        {
            var siguiente = DateTime.SpecifyKind(diaLocal.Date.AddDays(1), DateTimeKind.Local);
            return siguiente.ToUniversalTime();
        }

        /// <summary>El último día en que vale la oferta, en hora local (para «Hasta el 30/11»).</summary>
        public static DateTime UltimoDia(Oferta oferta) => oferta.Fin.ToLocalTime().AddMinutes(-1).Date;

        /// <summary>Id de un documento de oferta: 20 caracteres [a-z0-9].</summary>
        public static string NuevoId() => Guid.NewGuid().ToString("N").Substring(0, 20);

        public static bool IdValido(string id) => id != null && Regex.IsMatch(id, @"\A[a-z0-9]{20}\z");

        /// <summary>Concepto con el que se avisa de que la oferta ya no está vigente (la regla de avisos no admite «:»).</summary>
        public static string ConceptoAviso(string ofertaId) => "oferta-" + ofertaId;

        /// <summary>Quedan por pasar menos de <see cref="AvisosParaQuitar"/> avisos y no ha llegado el fin.</summary>
        public static bool EsVigente(Oferta oferta, IReadOnlyList<Aviso> avisos, DateTime ahora)
        {
            if (oferta == null || !(ahora.ToUniversalTime() < oferta.Fin)) return false;
            return Caducadas(oferta, avisos) < AvisosParaQuitar;
        }

        /// <summary>Avisos «oferta caducada» de esa oferta puestos después de publicarla (cuenta de avisos, no de pesos).</summary>
        public static int Caducadas(Oferta oferta, IReadOnlyList<Aviso> avisos)
        {
            if (avisos == null || avisos.Count == 0) return 0;
            string concepto = ConceptoAviso(oferta.Id);
            int n = 0;
            foreach (var a in avisos)
                if (a != null && a.Tipo == TipoAviso.OfertaCaducada && a.ConceptoId == concepto && a.Creado > oferta.Creado) n++;
            return n;
        }

        /// <summary>Las ofertas vigentes, la más reciente primero.</summary>
        public static IReadOnlyList<Oferta> Vigentes(IReadOnlyList<Oferta> ofertas, IReadOnlyList<Aviso> avisos, DateTime ahora)
        {
            if (ofertas == null || ofertas.Count == 0) return Array.Empty<Oferta>();
            return ofertas.Where(o => EsVigente(o, avisos, ahora)).OrderByDescending(o => o.Creado).ThenBy(o => o.Id, StringComparer.Ordinal).ToList();
        }
    }
}
