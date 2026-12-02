using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de los aportes públicos de un lugar (historia 4.10, parte 2): <c>lugares/&lt;id&gt;/aportes</c>, sin autor. Solo
    /// lee: nunca escribe nada (AD-3). La lectura es pública: no hace falta usuario ni sesión.
    /// </summary>
    public interface IAportesPublicos
    {
        /// <summary>
        /// Avisa con los aportes del lugar (los documentos ilegibles no llegan) y con cada cambio, en el hilo principal,
        /// hasta Dispose. Tras un fallo ya no avisa más. Puede avisar antes de devolver.
        /// </summary>
        IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar);

        /// <summary>
        /// Lee una sola vez los aportes del lugar, preguntando al servidor (nunca la copia del móvil; sin conexión, un fallo
        /// <see cref="ErroresServidor.SinConexion"/>): lo que usa «Avísame si cambia» al volver a la app (historia 7.3).
        /// Por defecto no está disponible.
        /// </summary>
        System.Threading.Tasks.Task<Resultado<IReadOnlyList<AportePrecio>>> LeerDelServidor(string lugarId) =>
            System.Threading.Tasks.Task.FromResult(Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.NoDisponible));
    }
}
