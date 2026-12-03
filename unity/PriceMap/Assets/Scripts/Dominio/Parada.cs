using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Una parada del plan de tarde (historia 9.1): de un lugar (su id y los conceptos que se usarán, vacío al añadir) o de un
    /// punto libre del mapa (id propio de 20 alfanuméricos, nombre, posición y dirección opcional; sin conceptos).
    /// </summary>
    public sealed class Parada
    {
        static readonly IReadOnlyList<string> SinConceptos = Array.Empty<string>();

        public bool EsPunto { get; }
        /// <summary>El id del lugar, o el del punto.</summary>
        public string Id { get; }
        /// <summary>Solo en los puntos; en un lugar, vacío (el nombre lo da el lugar).</summary>
        public string Nombre { get; }
        public Coordenada Posicion { get; }
        public string Direccion { get; }
        public IReadOnlyList<string> Conceptos { get; }

        Parada(bool esPunto, string id, string nombre, Coordenada posicion, string direccion, IReadOnlyList<string> conceptos)
        {
            EsPunto = esPunto; Id = id; Nombre = nombre ?? ""; Posicion = posicion; Direccion = direccion ?? "";
            Conceptos = conceptos ?? SinConceptos;
        }

        public static Parada DeLugar(string lugarId, IReadOnlyList<string> conceptos = null) =>
            new Parada(false, lugarId, "", default, "", conceptos);

        public static Parada DePunto(string id, string nombre, Coordenada posicion, string direccion = "") =>
            new Parada(true, id, nombre, posicion, direccion, null);

        public Parada ConConceptos(IReadOnlyList<string> conceptos) =>
            EsPunto ? this : new Parada(false, Id, Nombre, Posicion, Direccion, conceptos);

        public Parada ConNombre(string nombre) =>
            EsPunto ? new Parada(true, Id, nombre, Posicion, Direccion, null) : this;
    }
}
