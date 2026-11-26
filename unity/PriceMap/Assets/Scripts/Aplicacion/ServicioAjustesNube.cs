using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Ajustes en la nube (historia 3.6, parte 3; FR17): con sesión y tipo de cuenta, cada ajuste que cambia en el móvil se
    /// guarda también en el mapa «ajustes» de «usuarios/&lt;uid&gt;» (solo esa clave, por campos), y el documento se escucha:
    /// lo que llega se aplica al momento a ServicioTema, ServicioVoz y ServicioAjustes (que lo guardan en el móvil) sin volver
    /// a subirlo; la nube manda. Una clave ausente o con un valor desconocido no cambia nada. Si el servidor dice que el
    /// documento tiene tipo pero le faltan claves, se suben las del móvil. Sin sesión (o sin tipo aún), todo queda en el móvil.
    /// Viajan el tema, la voz, el modo de viaje y «Reducir animaciones»; nada más.
    /// </summary>
    public sealed class ServicioAjustesNube
    {
        /// <summary>Campo del documento del usuario con los ajustes.</summary>
        public const string Campo = "ajustes";
        public const string ClaveTema = "tema";
        public const string ClaveVoz = "voz";
        public const string ClaveViajeModo = "viajeModo";
        public const string ClaveReducir = "animacionesReducir";

        static readonly string[] Claves = { ClaveTema, ClaveVoz, ClaveViajeModo, ClaveReducir };

        readonly ServicioCuentas cuentas;
        readonly IAlmacen almacen;
        readonly ServicioTema tema;
        readonly ServicioVoz voz;
        readonly ServicioAjustes ajustes;
        readonly Action<string> registrar;

        IDisposable escucha;   // la del documento del usuario; null sin sesión o sin tipo
        string uidEscuchado;   // de quién es la escucha
        bool aplicando;        // se está aplicando lo que llega de la nube: no se sube
        // Claves ya subidas como «faltan» en esta escucha: si el servidor las rechaza, no se insiste (sin bucle)
        readonly HashSet<string> rellenadas = new HashSet<string>();
        ModoViaje viajeVisto;  // los de ServicioAjustes antes de su último Cambiado, para saber cuál ha cambiado
        ReducirAnimaciones reducirVisto;

        /// <param name="tema">Null: el tema no viaja.</param>
        /// <param name="voz">Null: la voz no viaja.</param>
        /// <param name="registrar">Avisos para el registro (solo códigos, nunca el uid); null: ninguno.</param>
        public ServicioAjustesNube(ServicioCuentas cuentas, ServicioTema tema, ServicioVoz voz, ServicioAjustes ajustes,
            Action<string> registrar = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            if (cuentas.ConAjustesNube) throw new InvalidOperationException("Ya hay ajustes en la nube sobre estas cuentas.");
            this.ajustes = ajustes ?? throw new ArgumentNullException(nameof(ajustes));
            almacen = cuentas.Almacen ?? throw new ArgumentException("Las cuentas no tienen almacén.", nameof(cuentas));
            this.tema = tema;
            this.voz = voz;
            this.registrar = registrar;
            viajeVisto = ajustes.ModoViaje;
            reducirVisto = ajustes.Reducir;

            if (tema != null) tema.PreferenciaCambiada += () => Subir(ClaveTema, ReglaTema.AClave(tema.Preferencia));
            if (voz != null) voz.ModoCambiado += modo => Subir(ClaveVoz, ReglaVoz.AClave(modo));
            ajustes.Cambiado += AlCambiarAjustes;
            cuentas.SesionCambiada += Seguir;
            cuentas.TipoCambiado += Seguir;
            cuentas.AjustesDelMovil = DelMovil;
            Seguir(); // la sesión que ya hubiera
        }

        /// <summary>Se está escuchando el documento de la sesión (hay sesión y tipo).</summary>
        public bool Siguiendo => escucha != null;

        /// <summary>Los cuatro ajustes del móvil, tal como se guardan en la nube.</summary>
        public IReadOnlyDictionary<string, object> DelMovil()
        {
            var todos = new Dictionary<string, object>();
            foreach (var clave in Claves)
                if (Valor(clave) is string valor) todos[clave] = valor;
            return todos;
        }

        string Valor(string clave)
        {
            switch (clave)
            {
                case ClaveTema: return tema != null ? ReglaTema.AClave(tema.Preferencia) : null;
                case ClaveVoz: return voz != null ? ReglaVoz.AClave(voz.Modo) : null;
                case ClaveViajeModo: return ViajeATexto(ajustes.ModoViaje);
                case ClaveReducir: return ReducirATexto(ajustes.Reducir);
                default: return null;
            }
        }

        void AlCambiarAjustes()
        {
            var viaje = ajustes.ModoViaje;
            var reducir = ajustes.Reducir;
            bool otroViaje = viaje != viajeVisto, otroReducir = reducir != reducirVisto;
            viajeVisto = viaje;
            reducirVisto = reducir;
            if (otroViaje) Subir(ClaveViajeModo, ViajeATexto(viaje));
            if (otroReducir) Subir(ClaveReducir, ReducirATexto(reducir));
        }

        // Con sesión y tipo (el documento ya existe o se está creando con Elegir), solo esa clave
        void Subir(string clave, string valor)
        {
            if (aplicando || valor == null || cuentas.Usuario == null || cuentas.Tipo == null || cuentas.Borrando) return;
            _ = Escribir(cuentas.Usuario.Uid, new Dictionary<string, object> { [clave] = valor });
        }

        async Task Escribir(string uid, Dictionary<string, object> claves)
        {
            Resultado<bool> r;
            try { r = await almacen.Escribir(ServicioCuentas.RutaUsuario(uid), new Dictionary<string, object> { [Campo] = claves }); }
            catch (Exception) { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (!r.Ok) registrar?.Invoke($"PriceMap: no se pudieron guardar los ajustes en la nube ({r.Error}); siguen en el móvil.");
        }

        // Escucha el documento de la sesión de ahora en cuanto tiene tipo; sin sesión o sin tipo, nada
        void Seguir()
        {
            string uid = cuentas.Usuario != null && cuentas.Tipo != null ? cuentas.Usuario.Uid : null;
            if (uid == uidEscuchado) return;
            escucha?.Dispose();
            escucha = null;
            uidEscuchado = uid;
            rellenadas.Clear();
            if (uid == null) return;
            var nueva = almacen.Escuchar(ServicioCuentas.RutaUsuario(uid), r => AlLeer(uid, r));
            if (uid == uidEscuchado) escucha = nueva;
            else nueva.Dispose(); // otra sesión ha llegado en el aviso
        }

        void AlLeer(string uid, Resultado<Documento> r)
        {
            if (uid != uidEscuchado) return; // de una sesión anterior
            if (!r.Ok)
            {
                registrar?.Invoke($"PriceMap: no se pudieron leer los ajustes de la nube ({r.Error}); siguen los del móvil.");
                return;
            }
            var documento = r.Valor;
            documento.Campos.TryGetValue(Campo, out var campo);
            var nube = campo as IReadOnlyDictionary<string, object>;
            if (nube != null) Aplicar(nube);

            // El servidor (no la copia del móvil) confirma que el documento tiene tipo: se suben las claves que falten
            if (documento.DelMovil || !documento.Existe || !TieneTipo(documento) || cuentas.Borrando) return;
            Dictionary<string, object> faltan = null;
            foreach (var clave in Claves)
            {
                if (nube != null && nube.ContainsKey(clave)) continue;
                string valor = Valor(clave);
                if (valor == null || !rellenadas.Add(clave)) continue;
                faltan ??= new Dictionary<string, object>();
                faltan[clave] = valor;
            }
            if (faltan != null) _ = Escribir(uid, faltan);
        }

        static bool TieneTipo(Documento documento) =>
            documento.Campos.TryGetValue("tipo", out var tipo) && tipo is string texto && TiposCuenta.Leer(texto, out _);

        // Lo que llega de la nube: cada clave conocida con un valor de su lista; lo demás no cambia nada
        void Aplicar(IReadOnlyDictionary<string, object> nube)
        {
            aplicando = true;
            try
            {
                if (tema != null && Texto(nube, ClaveTema) is string t && LeerTema(t, out var preferencia)
                    && preferencia != tema.Preferencia)
                    tema.Elegir(preferencia);
                if (voz != null && Texto(nube, ClaveVoz) is string v && LeerVoz(v, out var modo) && modo != voz.Modo)
                    voz.Elegir(modo);
                if (Texto(nube, ClaveViajeModo) is string m && LeerViaje(m, out var viaje) && viaje != ajustes.ModoViaje)
                    ajustes.ElegirModoViaje(viaje);
                if (Texto(nube, ClaveReducir) is string a && LeerReducir(a, out var reducir) && reducir != ajustes.Reducir)
                    ajustes.ElegirReducir(reducir);
            }
            finally { aplicando = false; }
        }

        static string Texto(IReadOnlyDictionary<string, object> nube, string clave) =>
            nube.TryGetValue(clave, out var valor) ? valor as string : null;

        static bool LeerTema(string texto, out PreferenciaTema preferencia)
        {
            preferencia = ReglaTema.Preferencia(texto);
            return texto == "sistema" || texto == "claro" || texto == "oscuro";
        }

        static bool LeerVoz(string texto, out ModoVoz modo)
        {
            modo = ReglaVoz.DeClave(texto);
            return texto == "todo" || texto == "importante" || texto == "nada";
        }

        static bool LeerViaje(string texto, out ModoViaje modo)
        {
            modo = texto == "pie" ? ModoViaje.APie : ModoViaje.Coche;
            return texto == "pie" || texto == "coche";
        }

        static bool LeerReducir(string texto, out ReducirAnimaciones reducir)
        {
            reducir = texto == "si" ? ReducirAnimaciones.Si : texto == "no" ? ReducirAnimaciones.No : ReducirAnimaciones.Sistema;
            return texto == "si" || texto == "no" || texto == "sistema";
        }

        static string ViajeATexto(ModoViaje modo) => modo == ModoViaje.APie ? "pie" : "coche";

        static string ReducirATexto(ReducirAnimaciones reducir) =>
            reducir == ReducirAnimaciones.Si ? "si" : reducir == ReducirAnimaciones.No ? "no" : "sistema";
    }
}
