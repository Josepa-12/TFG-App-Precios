using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// El plan de tarde de un usuario (historia 9.1): cuántas personas van y las paradas en orden. Inmutable; los cambios
    /// los hace <see cref="ReglaPlan"/> y devuelven otro plan.
    /// </summary>
    public sealed class Plan
    {
        public static readonly Plan Vacio = new Plan(ParametrosNegocio.PlanPersonasMinimo, Array.Empty<Parada>());

        public int Personas { get; }
        public IReadOnlyList<Parada> Paradas { get; }
        public int Cuenta => Paradas.Count;
        public bool EstaVacio => Paradas.Count == 0;

        public Plan(int personas, IReadOnlyList<Parada> paradas)
        {
            Personas = personas;
            Paradas = paradas ?? Array.Empty<Parada>();
        }
    }
}
