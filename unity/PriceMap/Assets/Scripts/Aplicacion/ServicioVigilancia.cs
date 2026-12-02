using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Un precio que cambió en un lugar vigilado (historia 7.3).</summary>
    public sealed class CambioPrecio
    {
        public string LugarId { get; }
        public string Nombre { get; }
        /// <summary>Antes no tenía precio y ahora sí («X ya tiene precio»).</summary>
        public bool YaTienePrecio { get; }
        public CambioPrecio(string lugarId, string nombre, bool yaTienePrecio) { LugarId = lugarId; Nombre = nombre; YaTienePrecio = yaTienePrecio; }
    }

    /// <summary>
    /// «Avísame si cambia» (historia 7.3; FR12, FR10, FR57). Guarda en <c>usuarios/&lt;uid&gt;/vigilados/&lt;lugarId&gt;</c> la
    /// huella del precio que se ve (<see cref="HuellaPrecio"/>, con los aportes de los clientes). Al abrir y al volver a la
    /// app, <see cref="Comprobar"/> lee del servidor los aportes de cada lugar vigilado (como mucho
    /// <see cref="ParametrosNegocio.VigilanciaMaximo"/>, una vez cada <see cref="ParametrosNegocio.VigilanciaMinutosEntreComprobaciones"/>
    /// minutos; sin conexión no comprueba), recalcula la huella y, si cambió, muestra una notificación local que abre la
    /// ficha y pone al día la huella guardada. Sin permiso de notificaciones avisa con <see cref="CambiosSinPermiso"/> y deja
    /// <see cref="CambiosSinAvisar"/> para el punto de «Tu actividad». Nunca comprueba en segundo plano (AD-7).
    /// Solo con sesión de cliente.
    /// </summary>
    public sealed class ServicioVigilancia : IDisposable
    {
        public const int Maximo = ParametrosNegocio.VigilanciaMaximo;
        public static readonly TimeSpan EntreComprobaciones = TimeSpan.FromMinutes(ParametrosNegocio.VigilanciaMinutosEntreComprobaciones);
        const string Prefijo = "vigilancia";
        const int PlazoEscritura = 10000;

        readonly IVigilados vigilados;
        readonly ServicioCuentas cuentas;
        readonly ServicioLugares lugares;
        readonly ServicioAportesLugares aportes;
        readonly INotificaciones notificaciones;
        readonly Func<DateTime> reloj;
        readonly Func<string, string> tituloCambio, tituloNuevo;
        readonly Func<string> cuerpo;
        readonly Dictionary<string, Vigilado> actuales = new Dictionary<string, Vigilado>(StringComparer.Ordinal);
        readonly HashSet<string> sinAvisar = new HashSet<string>(StringComparer.Ordinal);
        IDisposable escucha;
        string uid, lugarPendiente;
        int sesion;
        bool leidos, cerrado, comprobando, quiereComprobar;
        DateTime? ultima;
        Lugar activarPendiente;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();

        /// <summary>Cambió algo de los vigilados o de los cambios sin avisar.</summary>
        public event Action Cambiado;
        /// <summary>Falló guardar o quitar un aviso (código de <see cref="ErroresServidor"/>).</summary>
        public event Action<string> Fallo;
        /// <summary>Se intentó vigilar un lugar más allá de <see cref="Maximo"/>.</summary>
        public event Action LimiteAlcanzado;
        /// <summary>Hubo cambios de precio pero no hay permiso de notificaciones (toast al volver).</summary>
        public event Action<IReadOnlyList<CambioPrecio>> CambiosSinPermiso;
        /// <summary>Se tocó una notificación de un lugar: abrir su ficha.</summary>
        public event Action<string> AbrirLugar;

        /// <param name='aportes'>Los aportes de la ficha: para recalcular el precio tal como se ve.</param>
        /// <param name="tituloCambio">«Cambió el precio en X»; sin él, un texto por defecto.</param>
        /// <param name="tituloNuevo">«X ya tiene precio»; sin él, un texto por defecto.</param>
        /// <param name="cuerpo">Texto bajo el título de la notificación.</param>
        public ServicioVigilancia(ServicioCuentas cuentas, IVigilados vigilados, ServicioLugares lugares, ServicioAportesLugares aportes,
            INotificaciones notificaciones = null, Func<DateTime> reloj = null, Func<string, string> tituloCambio = null,
            Func<string, string> tituloNuevo = null, Func<string> cuerpo = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.vigilados = vigilados ?? throw new ArgumentNullException(nameof(vigilados));
            this.lugares = lugares ?? throw new ArgumentNullException(nameof(lugares));
            this.aportes = aportes;
            this.notificaciones = notificaciones;
            this.reloj = reloj ?? (() => DateTime.UtcNow);
            this.tituloCambio = tituloCambio ?? (n => "Cambió el precio en " + n);
            this.tituloNuevo = tituloNuevo ?? (n => n + " ya tiene precio");
            this.cuerpo = cuerpo ?? (() => "");
            cuentas.Vigilancia = this;
            cuentas.SesionCambiada += AlCambiarSesion;
            cuentas.TipoCambiado += AlCambiarSesion;
            Seguir();
        }

        public static string Coleccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/vigilados";

        /// <summary>Ids de todos los documentos de vigilados de la sesión (para borrar la cuenta).</summary>
        public IReadOnlyList<string> Documentos { get; private set; } = Array.Empty<string>();

        /// <summary>Hay sesión de cliente y no se está borrando la cuenta.</summary>
        public bool Activo => !cerrado && cuentas.Usuario != null && cuentas.EsCliente && !cuentas.Borrando;

        /// <summary>Ya llegó la primera lectura de los vigilados.</summary>
        public bool Leido => leidos;

        /// <summary>Los lugares vigilados, los más recientes primero.</summary>
        public IReadOnlyList<Vigilado> Vigilados => actuales.Values
            .OrderByDescending(v => v.Creado ?? DateTime.MaxValue).ThenBy(v => v.Nombre, StringComparer.Ordinal).ToArray();

        /// <summary>Se está vigilando ese lugar.</summary>
        public bool Esta(string lugarId) => lugarId != null && actuales.ContainsKey(lugarId);

        /// <summary>Lugares con un cambio de precio que no se pudo avisar por falta de permiso, hasta <see cref="VerCambios"/>.</summary>
        public int CambiosSinAvisar => sinAvisar.Count;

        /// <summary>Espera a la primera lectura (para borrar la cuenta); falla si cambia la sesión antes.</summary>
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;

        // ───────────────────────── Activar y desactivar ─────────────────────────

        /// <summary>
        /// Activa el aviso de ese lugar. Sin cuenta la pide y sigue al entrar; una cuenta de negocio, un lugar público o uno
        /// ya vigilado no hacen nada; el 21.º dispara <see cref="LimiteAlcanzado"/>.
        /// </summary>
        public void Activar(Lugar lugar)
        {
            if (cerrado || lugar == null || lugar.Publico) return;
            cuentas.ExigirCuenta(() => ActivarConCuenta(lugar));
        }

        void ActivarConCuenta(Lugar lugar)
        {
            if (!Activo || uid == null) return;
            if (!leidos) { activarPendiente = lugar; return; }
            if (Esta(lugar.Id)) return;
            if (actuales.Count >= Maximo) { LimiteAlcanzado?.Invoke(); return; }
            var huella = HuellaPrecio.De(lugares.BuscarConAportes(lugar.Id) ?? lugar, reloj());
            _ = Escribir(new Vigilado(lugar.Id, huella, lugar.Nombre));
        }

        async Task Escribir(Vigilado vigilado)
        {
            int actual = sesion;
            Resultado<bool> r;
            try { r = await vigilados.Guardar(uid, vigilado); }
            catch { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (actual == sesion && !r.Ok) Fallo?.Invoke(r.Error);
        }

        /// <summary>Desactiva el aviso de ese lugar y quita su notificación. Sin él, nada.</summary>
        public void Desactivar(string lugarId)
        {
            if (cerrado || uid == null || cuentas.Borrando || !Esta(lugarId)) return;
            notificaciones?.Cancelar(IdNotificacion(uid, lugarId));
            if (sinAvisar.Remove(lugarId)) Cambiado?.Invoke();
            _ = Quitar(lugarId);
        }

        async Task Quitar(string lugarId)
        {
            int actual = sesion;
            Resultado<bool> r;
            try { r = await vigilados.Quitar(uid, lugarId); }
            catch { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (actual == sesion && !r.Ok) Fallo?.Invoke(r.Error);
        }

        /// <summary>«Tu actividad» abierta: ya se han visto los cambios sin avisar (se quita el punto).</summary>
        public void VerCambios()
        {
            if (sinAvisar.Count == 0) return;
            sinAvisar.Clear();
            Cambiado?.Invoke();
        }

        // ───────────────────────── Comprobar ─────────────────────────

        /// <summary>
        /// Al arrancar y al volver delante (lo llama Arranque): mira los lugares vigilados si ya pasaron
        /// <see cref="EntreComprobaciones"/> desde la última. Sin sesión de cliente o antes de leer los vigilados, queda
        /// pedida para cuando estén. Devuelve la tarea para las pruebas; la app no la espera.
        /// </summary>
        public async Task Comprobar()
        {
            if (cerrado) return;
            if (!Activo || !leidos) { quiereComprobar = true; return; }
            if (comprobando || actuales.Count == 0) return;
            var ahora = reloj();
            if (ultima.HasValue && ahora - ultima.Value < EntreComprobaciones) return;
            quiereComprobar = false;
            comprobando = true;
            ultima = ahora;
            int actual = sesion;
            try
            {
                var objetivos = Vigilados.Take(Maximo).ToArray();
                var lecturas = await Task.WhenAll(objetivos.Select(v => Mirar(v, actual)));
                if (actual != sesion || cerrado) return;
                // Si ninguna lectura llegó (sin conexión), no cuenta: la próxima vez que se vuelva se intenta otra vez
                if (lecturas.Length > 0 && lecturas.All(l => l == ResultadoMirada.SinConexion)) ultima = null;
                AvisarDeCambios(lecturas, objetivos);
            }
            finally { comprobando = false; }
        }

        enum ResultadoMirada { Igual, Cambio, CambioConPrecio, SinConexion, Otro }

        async Task<ResultadoMirada> Mirar(Vigilado v, int actual)
        {
            try
            {
                var lugar = lugares.Buscar(v.LugarId);
                if (lugar == null || aportes == null) return ResultadoMirada.Otro;
                var leida = await aportes.LeerDelServidor(v.LugarId);
                if (actual != sesion || cerrado) return ResultadoMirada.Otro;
                if (!leida.Ok) return leida.Error == ErroresServidor.SinConexion ? ResultadoMirada.SinConexion : ResultadoMirada.Otro;
                var huella = HuellaPrecio.De(aportes.ConAportes(lugar, leida.Valor), reloj());
                if (huella == v.Huella) return ResultadoMirada.Igual;
                // Se pone al día antes de avisar: si falla guardarla, se vuelve a avisar la próxima vez (aceptado)
                if (actuales.ContainsKey(v.LugarId))
                {
                    // Sin conexión a mitad, la escritura no acaba hasta que vuelve: no se espera más de 10 s (se avisa igual)
                    var escritura = vigilados.PonerHuella(uid, v.LugarId, huella);
                    if (await Task.WhenAny(escritura, Task.Delay(PlazoEscritura)) == escritura)
                    {
                        var r = await escritura;
                        if (actual != sesion || cerrado) return ResultadoMirada.Otro;
                        if (!r.Ok) Fallo?.Invoke(r.Error);
                    }
                    else if (actual != sesion || cerrado) return ResultadoMirada.Otro;
                }
                return v.Huella.Length == 0 && huella.Length > 0 ? ResultadoMirada.CambioConPrecio : ResultadoMirada.Cambio;
            }
            catch { return ResultadoMirada.Otro; }
        }

        void AvisarDeCambios(ResultadoMirada[] resultados, Vigilado[] objetivos)
        {
            var cambios = new List<CambioPrecio>();
            for (int i = 0; i < resultados.Length; i++)
            {
                if (resultados[i] != ResultadoMirada.Cambio && resultados[i] != ResultadoMirada.CambioConPrecio) continue;
                var lugar = lugares.Buscar(objetivos[i].LugarId);
                cambios.Add(new CambioPrecio(objetivos[i].LugarId, lugar?.Nombre ?? objetivos[i].Nombre, resultados[i] == ResultadoMirada.CambioConPrecio));
            }
            if (cambios.Count == 0) return;
            if (notificaciones == null) return;
            if (notificaciones.Estado == EstadoNotificaciones.Concedido)
            {
                foreach (var c in cambios)
                    notificaciones.Mostrar(IdNotificacion(uid, c.LugarId), c.YaTienePrecio ? tituloNuevo(c.Nombre) : tituloCambio(c.Nombre),
                        cuerpo(), Datos(uid, c.LugarId));
                return;
            }
            foreach (var c in cambios) sinAvisar.Add(c.LugarId);
            Cambiado?.Invoke();
            CambiosSinPermiso?.Invoke(cambios);
        }

        // ───────────────────────── Notificación tocada ─────────────────────────

        /// <summary>Id de la notificación de un lugar vigilado (dos cuentas en el mismo móvil).</summary>
        public static string IdNotificacion(string uid, string lugarId) => Prefijo + ":" + uid + "/" + lugarId;

        /// <summary>Datos que lleva la notificación: la cuenta y el lugar.</summary>
        public static string Datos(string uid, string lugarId) =>
            Prefijo + "|" + Uri.EscapeDataString(uid) + "|" + Uri.EscapeDataString(lugarId);

        static (string uid, string lugarId) Partir(string datos)
        {
            var partes = (datos ?? "").Split('|');
            if (partes.Length != 3 || partes[0] != Prefijo) return (null, null);
            return (Uri.UnescapeDataString(partes[1]), Uri.UnescapeDataString(partes[2]));
        }

        /// <summary>
        /// Al arrancar y al volver delante (lo llama Arranque, antes que ServicioVisitas.Revisar): toma la notificación
        /// tocada. Si es de un lugar vigilado de esta cuenta, avisa con <see cref="AbrirLugar"/> (o la deja en
        /// <see cref="TomarLugar"/> hasta que la pantalla escuche); si es de otra cosa, se la pasa a las visitas.
        /// </summary>
        public void Revisar()
        {
            if (cerrado) return;
            var datos = notificaciones?.TomarAbierta();
            if (datos == null) return;
            var (deUid, lugarId) = Partir(datos);
            if (lugarId == null) { cuentas.Visitas?.Tocada(datos); return; }
            // Con la app cerrada, la sesión guardada puede llegar después de abrir: se espera a ella
            tocadaDe = (deUid, lugarId);
            ResolverTocada();
        }

        (string uid, string lugarId)? tocadaDe;

        void ResolverTocada()
        {
            if (tocadaDe == null) return;
            var actual = cuentas.Usuario?.Uid;
            if (actual == null) return;
            var (deUid, lugarId) = tocadaDe.Value;
            tocadaDe = null;
            if (deUid != actual) return;
            if (AbrirLugar != null) AbrirLugar(lugarId); else lugarPendiente = lugarId;
        }

        void AlCambiarSesion() { Seguir(); ResolverTocada(); }

        /// <summary>El lugar de una notificación tocada que aún nadie ha abierto, una sola vez; null si no hay.</summary>
        public string TomarLugar()
        {
            var id = lugarPendiente;
            lugarPendiente = null;
            return id;
        }

        // ───────────────────────── Sesión y lectura ─────────────────────────

        void Seguir()
        {
            if (cerrado) return;
            // Solo cuentas de cliente leen sus vigilados; con otra cuenta o sin ella, nada (negocio no vigila)
            var nuevo = cuentas.Usuario != null && cuentas.EsCliente ? cuentas.Usuario.Uid : null;
            if (nuevo == uid && (nuevo == null || escucha != null)) { if (leidos && quiereComprobar) _ = Comprobar(); return; }
            escucha?.Dispose(); escucha = null;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            lectura = new TaskCompletionSource<Resultado<bool>>();
            uid = nuevo; sesion++; leidos = false; activarPendiente = null; ultima = null;
            Documentos = Array.Empty<string>();
            bool habia = actuales.Count > 0 || sinAvisar.Count > 0;
            actuales.Clear(); sinAvisar.Clear();
            if (habia) Cambiado?.Invoke();
            if (uid == null) return;
            int mio = sesion;
            IDisposable nueva = null;
            try { nueva = vigilados.Escuchar(uid, r => Llega(mio, r)); }
            catch { nueva = null; }
            if (mio == sesion) escucha = nueva; else nueva?.Dispose();
        }

        void Llega(int mio, Resultado<LecturaVigilados> r)
        {
            if (mio != sesion || cerrado) return;
            if (!r.Ok)
            {
                lectura.TrySetResult(Resultado<bool>.Fallo(r.Error));
                Fallo?.Invoke(r.Error);
                return;
            }
            Documentos = r.Valor.Ids.ToArray();
            actuales.Clear();
            foreach (var v in r.Valor.Vigilados) actuales[v.LugarId] = v;
            sinAvisar.RemoveWhere(id => !actuales.ContainsKey(id));
            leidos = true;
            lectura.TrySetResult(Resultado<bool>.Exito(true));
            Cambiado?.Invoke();
            var pendiente = activarPendiente; activarPendiente = null;
            if (pendiente != null) ActivarConCuenta(pendiente);
            if (quiereComprobar) _ = Comprobar();
        }

        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true;
            cuentas.SesionCambiada -= AlCambiarSesion;
            cuentas.TipoCambiado -= AlCambiarSesion;
            if (cuentas.Vigilancia == this) cuentas.Vigilancia = null;
            escucha?.Dispose(); escucha = null; sesion++;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
        }
    }
}
