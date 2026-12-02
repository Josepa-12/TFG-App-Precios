using System.Threading.Tasks;

namespace PriceMap.Aplicacion
{
    public sealed class RegistroNulo : IRegistroEventos
    {
        public Task Registrar(string idAnonimo, EventoEvaluacion evento) => Task.CompletedTask;
    }
}
