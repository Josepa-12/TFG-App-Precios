namespace PriceMap.Aplicacion
{
    public enum EstadoReclamo { Verificada, Pendiente, YaReclamado, NoPermitido, Fallo }
    public enum MotivoReclamo { CorreoNoCoincide, SinContacto, CorreoSinVerificar }
    public sealed class ResultadoReclamo
    {
        public EstadoReclamo Estado { get; }
        public MotivoReclamo? Motivo { get; }
        public string ContactoEnmascarado { get; }
        public string Error { get; }
        public ResultadoReclamo(EstadoReclamo estado, MotivoReclamo? motivo = null, string contactoEnmascarado = null, string error = null)
        { Estado = estado; Motivo = motivo; ContactoEnmascarado = contactoEnmascarado; Error = error; }
    }
}
