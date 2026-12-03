using System;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto del plan de tarde en la nube (historia 9.1): el plan vive en el campo «plan» de «usuarios/&lt;uid&gt;» (AD-18).
    /// Todo responde en el hilo principal; los fallos llegan con un código de <see cref="ErroresServidor"/>.
    /// </summary>
    public interface IPlan
    {
        /// <summary>Avisa con el plan de ahora y con cada cambio (los del propio móvil también) hasta Dispose.</summary>
        IDisposable Escuchar(string uid, Action<Resultado<Plan>> alCambiar);

        /// <summary>Guarda el plan entero como mapa; sin conexión queda en la cola de Firestore.</summary>
        Task<Resultado<bool>> Guardar(string uid, Plan plan);
    }
}
