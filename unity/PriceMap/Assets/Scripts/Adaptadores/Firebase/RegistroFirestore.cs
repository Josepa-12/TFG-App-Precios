using System;
using System.Threading.Tasks;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>Solo altas con id automático. Firestore conserva los envíos sin conexión.</summary>
    public sealed class RegistroFirestore : IRegistroEventos
    {
        readonly IServidor servidor;
        readonly IAccesoFirestore acceso;
        public RegistroFirestore(IServidor servidor) : this(servidor, new AccesoFirestore()) { }
        internal RegistroFirestore(IServidor servidor, IAccesoFirestore acceso)
        { this.servidor = servidor; this.acceso = acceso; }
        public Task Registrar(string idAnonimo, EventoEvaluacion evento)
        {
            if (!Guid.TryParseExact(idAnonimo, "D", out _) || evento == null) throw new ArgumentException("Evento no válido.");
            // No se espera a la preparación: así no se envía más tarde algo retirado antes de entregarlo.
            if (servidor.Estado != EstadoServidor.Listo) return Task.CompletedTask;
            return acceso.Agregar("evaluacion/" + idAnonimo + "/eventos", evento.Campos);
        }
    }
}
