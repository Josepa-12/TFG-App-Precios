using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public enum EstadoAlta { Creada, EnCola, Invalida, TopeAlcanzado, NoPermitido, Fallo }

    public sealed class ResultadoAlta
    {
        public EstadoAlta Estado { get; }
        /// <summary>Los campos que están mal (solo con Invalida).</summary>
        public IReadOnlyList<ErrorAlta> Errores { get; }
        /// <summary>El id del local nuevo (con Creada o EnCola).</summary>
        public string Id { get; }
        public string Error { get; }
        public ResultadoAlta(EstadoAlta estado, IReadOnlyList<ErrorAlta> errores = null, string id = null, string error = null)
        { Estado = estado; Errores = errores ?? Array.Empty<ErrorAlta>(); Id = id; Error = error; }
    }

    /// <summary>
    /// Alta de un local nuevo por una cuenta de negocio (historia 8.2a, FR44): valida, escribe el lote y mantiene en
    /// <see cref="ServicioLugares"/> los locales dados de alta (lectura de <c>lugares</c> en tiempo real, con sesión). Un negocio
    /// puede dar de alta uno solo; el límite lo ponen las reglas de Firestore y aquí se comprueba antes de escribir.
    /// </summary>
    public sealed class ServicioAltas : IDisposable
    {
        /// <summary>Segundos hasta volver a pedir la lectura de <c>lugares</c> tras un fallo.</summary>
        public const int ReintentoSegundos = 10;
        /// <summary>Colección de Firestore de los lugares dados de alta.</summary>
        public const string Coleccion = "lugares";

        readonly ServicioCuentas cuentas;
        readonly IAltas altas;
        readonly ServicioLugares lugares;
        readonly Func<int, Task> esperar;
        IDisposable escucha;
        string uidEscuchado;
        string enCursoUid;   // la cuenta que tiene un alta sin resolver (en curso o en cola)
        int sesion;
        bool cerrado;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();

        /// <summary>Todos los locales dados de alta que se ven (los míos y los de otros).</summary>
        public IReadOnlyList<LugarAlta> Todas { get; private set; } = Array.Empty<LugarAlta>();
        public event Action Cambiado;
        /// <summary>El servidor rechazó un alta que se había dejado en cola (sin conexión); ya no está en el mapa.</summary>
        public event Action<string> Rechazada;

        public ServicioAltas(ServicioCuentas cuentas, IAltas altas, ServicioLugares lugares, Func<int, Task> esperar = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.altas = altas ?? throw new ArgumentNullException(nameof(altas));
            this.lugares = lugares ?? throw new ArgumentNullException(nameof(lugares));
            this.esperar = esperar ?? Task.Delay;
            cuentas.Altas = this;
            cuentas.SesionCambiada += Seguir;
            Seguir();
        }

        /// <summary>Hay sesión de una cuenta de negocio y no se está borrando.</summary>
        public bool Puede => !cerrado && cuentas.Usuario != null && cuentas.Tipo == TipoCuenta.Negocio && !cuentas.Borrando;

        /// <summary>Esta cuenta ya dio de alta su local (incluido uno en cola sin conexión).</summary>
        public bool YaDioDeAlta => cuentas.Usuario != null && (enCursoUid == cuentas.Usuario.Uid || Todas.Any(a => a.Dueno == cuentas.Usuario.Uid));

        /// <summary>El alta de esa cuenta, o null.</summary>
        public LugarAlta Mia => cuentas.Usuario == null ? null : Todas.FirstOrDefault(a => a.Dueno == cuentas.Usuario.Uid);

        /// <summary>Los documentos de <c>lugares</c> que se borran con la cuenta (su local dado de alta).</summary>
        public IReadOnlyList<string> Documentos => cuentas.Usuario == null ? Array.Empty<string>()
            : Todas.Where(a => a.Dueno == cuentas.Usuario.Uid).Select(a => Coleccion + "/" + a.Lugar.Id).ToArray();

        /// <summary>Espera a la primera lectura de los locales (el borrado de la cuenta necesita saber cuál es el suyo).</summary>
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;

        public async Task<ResultadoAlta> Crear(string nombre, string tipo, Coordenada posicion, string direccion, string correo)
        {
            if (!Puede) return new ResultadoAlta(EstadoAlta.NoPermitido);
            var errores = ReglaAlta.Validar(nombre, tipo, posicion, direccion, correo);
            if (errores.Count > 0) return new ResultadoAlta(EstadoAlta.Invalida, errores);
            if (YaDioDeAlta) return new ResultadoAlta(EstadoAlta.TopeAlcanzado);
            var uid = cuentas.Usuario.Uid;
            int actual = sesion;
            bool Sigue() => !cerrado && actual == sesion && cuentas.Usuario?.Uid == uid;
            var id = ReglaAlta.NuevoId();
            var lugar = new Lugar(id, nombre.Trim(), tipo, ReglaAlta.PlantillaDe(tipo).Value, posicion, (direccion ?? "").Trim());
            enCursoUid = uid;
            void Liberar() { if (enCursoUid == uid) enCursoUid = null; }
            Task<Resultado<bool>> envio;
            try { envio = altas.Crear(uid, new LugarAlta(lugar, uid), correo.Trim()); }
            catch { Liberar(); return new ResultadoAlta(EstadoAlta.Fallo, error: ErroresServidor.Desconocido); }
            try
            {
                var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
                if (primero != envio)
                {
                    // Sin conexión: se queda en cola y ya se ve en el mapa (la escucha trae lo que aún no se envió).
                    // Hasta que el servidor responda sigue contando como alta hecha.
                    _ = Vigilar(envio, uid, Sigue, Liberar);
                    return new ResultadoAlta(EstadoAlta.EnCola, id: id);
                }
                var r = await envio;
                Liberar();
                // Si la sesión cambió mientras tanto, el resultado no es de quien mira ahora
                return Sigue() ? Resolver(r, id) : new ResultadoAlta(EstadoAlta.NoPermitido);
            }
            catch { Liberar(); return new ResultadoAlta(EstadoAlta.Fallo, error: ErroresServidor.Desconocido); }
        }

        static ResultadoAlta Resolver(Resultado<bool> r, string id)
        {
            if (r.Ok) return new ResultadoAlta(EstadoAlta.Creada, id: id);
            // Con el formulario ya validado, lo único que las reglas pueden negar es que la cuenta ya tenga su local
            return r.Error == ErroresServidor.SinPermiso ? new ResultadoAlta(EstadoAlta.TopeAlcanzado, error: r.Error)
                : new ResultadoAlta(EstadoAlta.Fallo, error: r.Error);
        }

        async Task Vigilar(Task<Resultado<bool>> envio, string uid, Func<bool> sigue, Action liberar)
        {
            try
            {
                var r = await envio;
                liberar();
                if (!r.Ok && sigue()) Rechazada?.Invoke(r.Error);
            }
            catch { liberar(); if (sigue()) Rechazada?.Invoke(ErroresServidor.Desconocido); }
        }

        void Seguir()
        {
            if (cerrado) return;
            var uid = cuentas.Usuario?.Uid;
            if (uid == uidEscuchado && (uid == null || escucha != null)) return;
            escucha?.Dispose(); escucha = null;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            lectura = new TaskCompletionSource<Resultado<bool>>();
            uidEscuchado = uid; sesion++;
            if (uid == null) { Poner(Array.Empty<LugarAlta>()); lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); return; }
            Empezar();
        }

        void Empezar()
        {
            int actual = sesion;
            try
            {
                var nueva = altas.Escuchar(r =>
                {
                    if (actual != sesion || cerrado) return;
                    if (!r.Ok || r.Valor == null)
                    {
                        // Tras un fallo la escucha ya no avisa: se vuelve a pedir pasado un rato, con lo último que se vio
                        lectura.TrySetResult(Resultado<bool>.Fallo(r.Error ?? ErroresServidor.Desconocido));
                        _ = Reintentar(actual);
                        return;
                    }
                    lectura.TrySetResult(Resultado<bool>.Exito(true));
                    Poner(r.Valor);
                });
                if (actual == sesion && !cerrado) { escucha?.Dispose(); escucha = nueva; } else nueva?.Dispose();
            }
            catch
            {
                lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
                _ = Reintentar(actual);
            }
        }

        async Task Reintentar(int actual)
        {
            try { await esperar(ReintentoSegundos * 1000); } catch { return; }
            if (cerrado || actual != sesion) return;
            escucha?.Dispose(); escucha = null;
            if (lectura.Task.IsCompleted && !lectura.Task.Result.Ok) lectura = new TaskCompletionSource<Resultado<bool>>();
            Empezar();
        }

        void Poner(IReadOnlyList<LugarAlta> nuevas)
        {
            Todas = nuevas;
            lugares.PonerAltas(nuevas.Select(a => a.Lugar));
            Cambiado?.Invoke();
        }

        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true; sesion++; escucha?.Dispose(); escucha = null;
            cuentas.SesionCambiada -= Seguir;
            if (cuentas.Altas == this) cuentas.Altas = null;
            Todas = Array.Empty<LugarAlta>();
            lugares.PonerAltas(null);
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
        }
    }
}
