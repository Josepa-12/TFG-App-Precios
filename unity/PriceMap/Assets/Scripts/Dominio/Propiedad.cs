namespace PriceMap.Dominio
{
    public enum EstadoPropiedad { Pendiente, Verificada }
    public sealed class Propiedad
    {
        public string Uid { get; }
        public EstadoPropiedad Estado { get; }
        public Propiedad(string uid, EstadoPropiedad estado) { Uid = uid; Estado = estado; }
    }
}
