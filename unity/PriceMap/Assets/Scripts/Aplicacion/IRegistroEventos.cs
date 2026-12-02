using System.Threading.Tasks;

namespace PriceMap.Aplicacion
{
    /// <summary>Solo ServicioEvaluacion escribe eventos; nunca se consultan desde la app.</summary>
    public interface IRegistroEventos
    {
        Task Registrar(string idAnonimo, EventoEvaluacion evento);
    }
}
