using System;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Oferta de un negocio (historia 8.4; FR46): un texto corto, un precio opcional y el instante en que termina
    /// (<see cref="Fin"/>, el final del día local que eligió el dueño, en UTC). Nada de esto se guarda en el lugar (AD-3): se
    /// lee de <c>lugares/&lt;id&gt;/ofertas</c> y se decide su vigencia al leer (<see cref="ReglaOferta"/>).
    /// </summary>
    public sealed class Oferta
    {
        public string Id { get; }
        public string Texto { get; }
        /// <summary>Precio en céntimos, o null si la oferta no lo dice («2x1 en cañas»).</summary>
        public int? PrecioCent { get; }
        public DateTime Fin { get; }
        public DateTime Creado { get; }

        public Oferta(string id, string texto, int? precioCent, DateTime fin, DateTime creado)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Texto = texto ?? "";
            PrecioCent = precioCent;
            Fin = fin.ToUniversalTime();
            Creado = creado.ToUniversalTime();
        }
    }
}
