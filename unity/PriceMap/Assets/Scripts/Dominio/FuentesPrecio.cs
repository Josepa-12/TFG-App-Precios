using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Todo lo que se sabe del precio de un concepto o de una variante: web, declaraciones y aportes de los
    /// clientes (historia 4.10). Los avisos (historia 7.2) se añadirán aquí.
    /// </summary>
    public sealed class FuentesPrecio
    {
        static readonly IReadOnlyList<Declaracion> Ninguna = Array.Empty<Declaracion>();
        static readonly IReadOnlyList<AportePrecio> NingunAporte = Array.Empty<AportePrecio>();

        public Plantilla Plantilla { get; }
        public PrecioWeb Web { get; }
        public IReadOnlyList<Declaracion> Declaraciones { get; }
        /// <summary>Aportes de los clientes de este concepto o variante (solo los suyos: ver <see cref="AportePrecio.De"/>).</summary>
        public IReadOnlyList<AportePrecio> Aportes { get; }

        public FuentesPrecio(Plantilla plantilla, PrecioWeb web = null, IReadOnlyList<Declaracion> declaraciones = null,
            IReadOnlyList<AportePrecio> aportes = null)
        {
            Plantilla = plantilla;
            Web = web;
            Declaraciones = declaraciones ?? Ninguna;
            Aportes = aportes ?? NingunAporte;
        }
    }
}
