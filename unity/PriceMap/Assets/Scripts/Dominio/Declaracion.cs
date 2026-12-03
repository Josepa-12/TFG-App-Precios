using System;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Precio declarado por el negocio desde su cuenta, con la fecha (del servidor) en que lo hizo. Puede ser «a consultar»
    /// (historia 8.3): el negocio dice que el servicio existe pero no da el importe.
    /// </summary>
    public sealed class Declaracion
    {
        public ValorPrecio Valor { get; }
        public DateTime Creado { get; }
        /// <summary>«A consultar»: sin importe (<see cref="Valor"/> no cuenta).</summary>
        public bool EsConsultar { get; }

        public Declaracion(ValorPrecio valor, DateTime creado)
        {
            Valor = valor;
            Creado = creado;
        }

        Declaracion(DateTime creado)
        {
            Creado = creado;
            EsConsultar = true;
        }

        /// <summary>Una declaración «a consultar» (historia 8.3).</summary>
        public static Declaracion AConsultar(DateTime creado) => new Declaracion(creado);

        /// <summary>Se puede usar: «a consultar» o con un importe válido.</summary>
        public bool EsValida => EsConsultar || Valor.EsValido;
    }
}
