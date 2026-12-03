using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Calcula lo que se muestra de un precio (AD-3): siempre igual para todos y nunca guardado.
    /// "Ahora" llega como parámetro (AD-12).
    /// </summary>
    public static class CalculadoraPrecio
    {
        /// <summary>
        /// Las fechas del servidor llegan en UTC y "ahora" puede venir en hora local: se comparan en UTC.
        /// Las fechas sin zona (Unspecified) se toman tal cual, como en las pruebas.
        /// </summary>
        static DateTime Comparable(DateTime t) => t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : t;

        /// <summary>
        /// Con al menos <see cref="ParametrosNegocio.MinAportesClientes"/> aportes de los últimos
        /// <see cref="ParametrosNegocio.VentanaAportesDias"/> días mandan los clientes («según N clientes»), salvo que
        /// la fuente oficial que manda tenga fecha posterior al último aporte; si no, la declaración válida más reciente
        /// del negocio; si no hay, la web oficial; si tampoco, "sin precio".
        /// </summary>
        public static PrecioMostrado Calcular(FuentesPrecio fuentes, DateTime ahora)
        {
            if (fuentes == null) throw new ArgumentNullException(nameof(fuentes));

            var oficial = Oficial(fuentes, ahora);
            var clientes = DeClientes(fuentes, oficial.Valor?.Forma, ahora);
            if (clientes == null) return oficial;
            // Un precio oficial con fecha posterior al último aporte gana: el negocio lo cambió después (decisión del
            // usuario, 01/12). Sin fecha (web «a consultar», sin precio), mandan los clientes
            // Las dos fechas en UTC y nunca después de "ahora", como la de los aportes
            var fechaOficial = oficial.Frescura?.UltimaConfirmacion;
            if (!fechaOficial.HasValue) return clientes;
            var oficialComparable = Comparable(fechaOficial.Value);
            if (oficialComparable > Comparable(ahora)) oficialComparable = Comparable(ahora);
            return oficialComparable > clientes.Frescura.Value.UltimaConfirmacion ? oficial : clientes;
        }

        static PrecioMostrado Oficial(FuentesPrecio fuentes, DateTime ahora)
        {
            Declaracion ultima = null;
            // Con la misma fecha gana la que va después en la lista (la última que llegó)
            foreach (var d in fuentes.Declaraciones)
                if (d != null && d.EsValida && (ultima == null || Comparable(d.Creado) >= Comparable(ultima.Creado))) ultima = d;
            // «A consultar» declarado (historia 8.3): sin importe, pero con la fecha de la declaración (decide si es más nuevo que los aportes)
            if (ultima != null && ultima.EsConsultar)
                return new PrecioMostrado(null, true, Origen.Declarado(), new Frescura(Estado(fuentes.Plantilla, ultima.Creado, ahora), ultima.Creado));
            if (ultima != null)
                return new PrecioMostrado(ultima.Valor, false, Origen.Declarado(),
                    new Frescura(Estado(fuentes.Plantilla, ultima.Creado, ahora), ultima.Creado));

            var web = fuentes.Web;
            if (web != null)
            {
                // Sin importe (o con un importe imposible, ≤ 0): el servicio existe, pero hay que consultarlo
                if (web.EsConsultar || !web.Valor.Value.EsValido)
                    return new PrecioMostrado(null, true, Origen.DeWeb(web.Url, web.FechaConsulta), null);
                return new PrecioMostrado(web.Valor, false, Origen.DeWeb(web.Url, web.FechaConsulta),
                    new Frescura(Estado(fuentes.Plantilla, web.FechaConsulta, ahora), web.FechaConsulta));
            }

            return new PrecioMostrado(null, false, Origen.SinPrecio(), null);
        }

        /// <summary>
        /// Precio de los clientes (historia 4.10, FR31/FR32), o null si no llegan al umbral. La forma es la de la fuente
        /// oficial (fija sin ella); con aportes en tramos, rango. El más reciente da la frescura (FR33).
        /// </summary>
        static PrecioMostrado DeClientes(FuentesPrecio fuentes, FormaPrecio? formaOficial, DateTime ahora)
        {
            if (fuentes.Aportes.Count < ParametrosNegocio.MinAportesClientes) return null;

            var limite = Comparable(ahora).AddDays(-ParametrosNegocio.VentanaAportesDias);
            var fijos = new List<AportePrecio>();
            var tramos = new List<AportePrecio>();
            foreach (var a in fuentes.Aportes)
            {
                // Un aporte con fecha posterior a "ahora" (reloj desfasado) cuenta
                if (a == null || !a.EsValido || Comparable(a.Creado) < limite) continue;
                (a.EsTramo ? tramos : fijos).Add(a);
            }

            // Fijos y tramos no se mezclan (cada plantilla usa una forma); si llegan los dos, manda el grupo mayor
            // (con empate, los tramos)
            var usados = tramos.Count >= fijos.Count ? tramos : fijos;
            if (usados.Count < ParametrosNegocio.MinAportesClientes) return null;

            // En UTC y nunca después de "ahora": un reloj desfasado no deja la confirmación en el futuro
            var masReciente = Comparable(usados[0].Creado);
            foreach (var a in usados)
                if (Comparable(a.Creado) > masReciente) masReciente = Comparable(a.Creado);
            var ahoraComparable = Comparable(ahora);
            if (masReciente > ahoraComparable) masReciente = ahoraComparable;

            var valor = usados == tramos ? DeTramos(tramos) : DeFijos(fijos, formaOficial ?? FormaPrecio.Fijo);
            return new PrecioMostrado(valor, false, Origen.DeClientes(usados.Count, masReciente),
                new Frescura(Estado(fuentes.Plantilla, masReciente, ahora), masReciente));
        }

        static ValorPrecio DeFijos(List<AportePrecio> fijos, FormaPrecio forma)
        {
            var importes = new List<int>(fijos.Count);
            foreach (var a in fijos) importes.Add(a.ImporteCent);
            switch (forma)
            {
                case FormaPrecio.Desde:
                    return ValorPrecio.Desde(Estadisticos.Percentil(importes, ParametrosNegocio.PercentilDesde));
                case FormaPrecio.Rango:
                    return RangoOFijo(Estadisticos.Percentil(importes, ParametrosNegocio.PercentilRangoBajo),
                        Estadisticos.Percentil(importes, ParametrosNegocio.PercentilRangoAlto));
                default:
                    return ValorPrecio.Fijo(Estadisticos.Mediana(importes));
            }
        }

        /// <summary>
        /// P25 de los mínimos y P75 de los máximos; con más de la mitad abiertos, rango abierto desde el P25 de los
        /// mínimos; si no, los abiertos cuentan con su mínimo para el P75.
        /// </summary>
        static ValorPrecio DeTramos(List<AportePrecio> tramos)
        {
            var minimos = new List<int>(tramos.Count);
            var maximos = new List<int>(tramos.Count);
            int abiertos = 0;
            foreach (var a in tramos)
            {
                minimos.Add(a.MinCent);
                if (a.MaxCent == null) abiertos++;
                maximos.Add(a.MaxCent ?? a.MinCent);
            }
            int bajo = Estadisticos.Percentil(minimos, ParametrosNegocio.PercentilRangoBajo);
            // «Menos de 10 €» empieza en 0: se enseña desde 1 € (decisión del usuario, 01/12), siempre un importe válido
            if (bajo <= 0) bajo = 100;
            if (abiertos * 2 > tramos.Count) return ValorPrecio.Rango(bajo, null);
            int alto = Estadisticos.Percentil(maximos, ParametrosNegocio.PercentilRangoAlto);
            return RangoOFijo(bajo, Math.Max(bajo, alto));
        }

        /// <summary>Un rango con los dos extremos iguales se muestra como precio fijo (nunca «20–20 €»).</summary>
        static ValorPrecio RangoOFijo(int bajo, int alto) => bajo == alto ? ValorPrecio.Fijo(bajo) : ValorPrecio.Rango(bajo, alto);

        /// <summary>
        /// Frescura según la plantilla (FR-33). Hostelería: &lt; 30 días al día, &gt; 60 antiguo.
        /// Servicio local y ocio: &lt; 3 meses al día, &gt; 6 antiguo (meses de calendario).
        /// Una fecha posterior a "ahora" (reloj desfasado) cuenta como al día.
        /// </summary>
        public static EstadoFrescura Estado(Plantilla plantilla, DateTime ultimaConfirmacion, DateTime ahora)
        {
            ultimaConfirmacion = Comparable(ultimaConfirmacion);
            ahora = Comparable(ahora);
            if (ultimaConfirmacion >= ahora) return EstadoFrescura.AlDia; // futura (reloj desfasado); evita desbordar fechas extremas
            DateTime limiteAlDia, limiteAntiguo;
            if (plantilla == Plantilla.Hosteleria)
            {
                limiteAlDia = ultimaConfirmacion.AddDays(ParametrosNegocio.FrescuraHosteleriaDiasAlDia);
                limiteAntiguo = ultimaConfirmacion.AddDays(ParametrosNegocio.FrescuraHosteleriaDiasAntiguo);
            }
            else
            {
                limiteAlDia = ultimaConfirmacion.AddMonths(ParametrosNegocio.FrescuraOtrosMesesAlDia);
                limiteAntiguo = ultimaConfirmacion.AddMonths(ParametrosNegocio.FrescuraOtrosMesesAntiguo);
            }
            if (ahora < limiteAlDia) return EstadoFrescura.AlDia;
            // Nota: los meses son de calendario (AddMonths): del 31 de agosto, 6 meses llegan al 28 de febrero.
            if (ahora <= limiteAntiguo) return EstadoFrescura.PodriaHaberCambiado;
            return EstadoFrescura.Antiguo;
        }
    }
}
