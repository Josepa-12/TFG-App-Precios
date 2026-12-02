using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Qué precios de un lugar están en revisión (historia 7.2; FR35, AD-3): calculado al leer por <see cref="ReglaRevision"/>
    /// y nunca guardado. Con <see cref="PosibleCierre"/>, todos los conceptos del lugar lo están.
    /// </summary>
    public sealed class Revision
    {
        /// <summary>Nada en revisión.</summary>
        public static readonly Revision Ninguna = new Revision(false, null);

        readonly HashSet<string> conceptos;

        /// <summary>Avisos de «el negocio ha cerrado» suficientes: «Puede que haya cerrado».</summary>
        public bool PosibleCierre { get; }

        /// <summary>Ids (de concepto o «concepto@variante») en revisión por sus propios avisos, sin contar el cierre.</summary>
        public IReadOnlyCollection<string> Conceptos => conceptos;

        public bool HayAlgo => PosibleCierre || conceptos.Count > 0;

        internal Revision(bool posibleCierre, IEnumerable<string> conceptos)
        {
            PosibleCierre = posibleCierre;
            this.conceptos = conceptos == null ? new HashSet<string>(StringComparer.Ordinal) : new HashSet<string>(conceptos, StringComparer.Ordinal);
        }

        /// <summary>Si ese concepto o variante está en revisión: por sus avisos o porque el negocio puede haber cerrado.</summary>
        public bool EnRevision(string conceptoId) =>
            PosibleCierre || (conceptoId != null && conceptos.Contains(conceptoId));
    }
}
