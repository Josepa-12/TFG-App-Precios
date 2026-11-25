using System;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>«Reducir animaciones» de Ajustes (historia 3.5, parte 2): seguir al sistema, siempre o nunca.</summary>
    public enum ReducirAnimaciones { Sistema, Si, No }

    /// <summary>
    /// Ajustes de la app que no tienen servicio propio (historia 3.5, parte 2): el modo de viaje por defecto (la ficha y
    /// «Cómo llegar» se abren con él) y «Reducir animaciones». Se guardan en IPreferencias (a la nube, en la 3.6). El tema
    /// es de ServicioTema y la voz, de ServicioVoz.
    /// </summary>
    public sealed class ServicioAjustes
    {
        public const string ClaveModoViaje = "viaje.modo";
        public const string ClaveReducirAnimaciones = "animaciones.reducir";
        const string Coche = "coche", APie = "pie";
        const string Sistema = "sistema", Si = "si", No = "no";

        readonly IPreferencias preferencias;

        public ServicioAjustes(IPreferencias preferencias)
        {
            this.preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
            ModoViaje = preferencias.Leer(ClaveModoViaje) == APie ? ModoViaje.APie : ModoViaje.Coche;
            string reducir = preferencias.Leer(ClaveReducirAnimaciones);
            Reducir = reducir == Si ? ReducirAnimaciones.Si : reducir == No ? ReducirAnimaciones.No : ReducirAnimaciones.Sistema;
        }

        /// <summary>Con el que se abren la ficha y «Cómo llegar»; la primera vez, en coche.</summary>
        public ModoViaje ModoViaje { get; private set; }

        public ReducirAnimaciones Reducir { get; private set; }

        /// <summary>Ha cambiado algún ajuste.</summary>
        public event Action Cambiado;

        public void ElegirModoViaje(ModoViaje modo)
        {
            if (modo == ModoViaje) return;
            ModoViaje = modo;
            preferencias.Guardar(ClaveModoViaje, modo == ModoViaje.APie ? APie : Coche);
            Cambiado?.Invoke();
        }

        public void ElegirReducir(ReducirAnimaciones reducir)
        {
            if (reducir == Reducir) return;
            Reducir = reducir;
            preferencias.Guardar(ClaveReducirAnimaciones,
                reducir == ReducirAnimaciones.Si ? Si : reducir == ReducirAnimaciones.No ? No : Sistema);
            Cambiado?.Invoke();
        }

        /// <summary>Si se quitan las animaciones: «Sí», o «Sistema» con las del móvil quitadas.</summary>
        public bool AnimacionesQuitadas(bool sistemaSinAnimaciones) =>
            Reducir == ReducirAnimaciones.Si || (Reducir == ReducirAnimaciones.Sistema && sistemaSinAnimaciones);
    }
}
