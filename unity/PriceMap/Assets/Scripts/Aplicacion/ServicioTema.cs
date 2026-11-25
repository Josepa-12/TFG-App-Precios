using System;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Estado del tema de la app (AD-15): el mapa y la interfaz lo observan y cambian a la vez. La preferencia (Ajustes,
    /// historia 3.5, parte 2) es Sistema, Claro u Oscuro; con Sistema se vuelve a leer el del móvil al volver a la app.
    /// </summary>
    public class ServicioTema
    {
        public const string ClavePreferencia = "tema";

        readonly IPreferencias preferencias;
        readonly ITemaSistema sistema;
        bool iniciado;

        public Tema Actual { get; private set; }

        /// <summary>Lo elegido en Ajustes (o con el botón sol/luna, que fuerza Claro u Oscuro).</summary>
        public PreferenciaTema Preferencia { get; private set; }

        /// <summary>Se lanza al iniciar y en cada cambio, con el tema nuevo.</summary>
        public event Action<Tema> Cambiado;

        /// <summary>Ha cambiado la preferencia (aunque el tema que se ve siga igual).</summary>
        public event Action PreferenciaCambiada;

        public ServicioTema(IPreferencias preferencias, ITemaSistema sistema)
        {
            this.preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
            this.sistema = sistema ?? throw new ArgumentNullException(nameof(sistema));
        }

        /// <summary>Calcula el tema inicial (guardado o del sistema) y lo anuncia.</summary>
        public void Iniciar()
        {
            Preferencia = ReglaTema.Preferencia(preferencias.Leer(ClavePreferencia));
            Actual = ReglaTema.Aplicar(Preferencia, sistema.EsOscuro);
            iniciado = true;
            Cambiado?.Invoke(Actual);
        }

        /// <summary>El botón sol/luna: fuerza el contrario del tema que se ve, lo guarda y lo anuncia.</summary>
        public void Alternar() =>
            Elegir(ReglaTema.Contrario(Actual) == Tema.Oscuro ? PreferenciaTema.Oscuro : PreferenciaTema.Claro);

        /// <summary>Ajustes ▸ Tema: guarda la preferencia y, si el tema que se ve cambia, lo anuncia.</summary>
        public void Elegir(PreferenciaTema preferencia)
        {
            bool otra = preferencia != Preferencia;
            Preferencia = preferencia;
            preferencias.Guardar(ClavePreferencia, ReglaTema.AClave(preferencia));
            if (otra) PreferenciaCambiada?.Invoke();
            Poner(ReglaTema.Aplicar(preferencia, sistema.EsOscuro));
        }

        /// <summary>
        /// Al volver a la app (lo llama la pantalla, junto con la accesibilidad del sistema): con Sistema, si el móvil ha
        /// cambiado de modo, el tema cambia con él.
        /// </summary>
        public void ReleerSistema()
        {
            if (!iniciado || Preferencia != PreferenciaTema.Sistema) return;
            Poner(ReglaTema.Aplicar(Preferencia, sistema.EsOscuro));
        }

        void Poner(Tema nuevo)
        {
            if (nuevo == Actual) return;
            Actual = nuevo;
            Cambiado?.Invoke(Actual);
        }
    }
}
