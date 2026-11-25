namespace PriceMap.Dominio
{
    /// <summary>Qué tema usar al arrancar y cómo se guarda la elección.</summary>
    public static class ReglaTema
    {
        const string ClaveClaro = "claro";
        const string ClaveOscuro = "oscuro";
        const string ClaveSistema = "sistema";

        /// <summary>
        /// Manda la elección guardada; si no hay ninguna (o no se reconoce), el tema del sistema (UX-DR22).
        /// </summary>
        public static Tema Inicial(string guardado, bool sistemaOscuro) => Aplicar(Preferencia(guardado), sistemaOscuro);

        /// <summary>La preferencia guardada: «claro», «oscuro» o, con «sistema», nada o un valor desconocido, Sistema.</summary>
        public static PreferenciaTema Preferencia(string guardado) =>
            guardado == ClaveOscuro ? PreferenciaTema.Oscuro
            : guardado == ClaveClaro ? PreferenciaTema.Claro
            : PreferenciaTema.Sistema;

        /// <summary>El tema que se ve con esa preferencia y el modo oscuro del sistema.</summary>
        public static Tema Aplicar(PreferenciaTema preferencia, bool sistemaOscuro) =>
            preferencia == PreferenciaTema.Oscuro ? Tema.Oscuro
            : preferencia == PreferenciaTema.Claro ? Tema.Claro
            : sistemaOscuro ? Tema.Oscuro : Tema.Claro;

        /// <summary>Texto con el que se guarda el tema en las preferencias.</summary>
        public static string AClave(Tema tema) => tema == Tema.Oscuro ? ClaveOscuro : ClaveClaro;

        /// <summary>Texto con el que se guarda la preferencia («sistema», «claro» u «oscuro»).</summary>
        public static string AClave(PreferenciaTema preferencia) =>
            preferencia == PreferenciaTema.Oscuro ? ClaveOscuro
            : preferencia == PreferenciaTema.Claro ? ClaveClaro
            : ClaveSistema;

        public static Tema Contrario(Tema tema) => tema == Tema.Oscuro ? Tema.Claro : Tema.Oscuro;
    }
}
