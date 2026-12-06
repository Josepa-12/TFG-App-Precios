using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public enum ResultadoCrearSitio { Creado, EnCola, Invalido, FueraDeZona, TopeDiario, TopeTotal, NoPermitido, Fallo }
    public sealed class CreacionSitio
    {
        public ResultadoCrearSitio Estado { get; }
        public string Id { get; }
        public CreacionSitio(ResultadoCrearSitio estado, string id = null) { Estado = estado; Id = id; }
    }
    public sealed class ServicioSitios : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly ISitios sitios;
        readonly ServicioLugares lugares;
        readonly Func<DateTime> ahora;
        readonly Func<int, Task> esperar;
        readonly List<IDisposable> escuchas = new List<IDisposable>();
        readonly Dictionary<string, IReadOnlyList<DocumentoConId>> privados = new Dictionary<string, IReadOnlyList<DocumentoConId>>();
        readonly HashSet<string> leidos = new HashSet<string>();
        readonly HashSet<string> premiando = new HashSet<string>();
        readonly Dictionary<string, int> intentosPremio = new Dictionary<string, int>();
        const int IntentosPremioMaximo = 3;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();
        string uid; int sesion; bool cerrado, creando;
        long total, aportes;
        public IReadOnlyList<Sitio> Todos { get; private set; } = Array.Empty<Sitio>();
        public event Action Cambiado;
        public event Action<string> Rechazada;
        public ServicioSitios(ServicioCuentas cuentas, ISitios sitios, ServicioLugares lugares, Func<DateTime> ahora = null, Func<int, Task> esperar = null)
        {
            this.cuentas = cuentas; this.sitios = sitios; this.lugares = lugares;
            this.ahora = ahora ?? (() => DateTime.UtcNow); this.esperar = esperar ?? Task.Delay;
            cuentas.Sitios = this; cuentas.SesionCambiada += Seguir; Seguir();
        }
        string Dia => ahora().ToUniversalTime().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        public bool Puede => !cerrado && uid != null && !cuentas.Borrando && leidos.Contains("usuario") && !creando && total < ParametrosNegocio.SitiosTotal && RestantesHoy > 0;
        public int RestantesHoy => Math.Max(0, ParametrosNegocio.SitiosPorDia - (int)(privados.TryGetValue("sitiosDia", out var dias)
            ? Numero(dias.FirstOrDefault(d => d.Id == Dia)?.Documento, "n") : 0));
        /// <summary>Ya añadió el máximo de sitios de por vida (no depende del día).</summary>
        /// <summary>Tiene los aportes para que sus sitios nazcan confirmados (la misma cuenta que usa <see cref="Crear"/>).</summary>
        public bool EsFiable => aportes >= ParametrosNegocio.SitiosAportesConfirmado;
        public bool TopeTotalAlcanzado => total >= ParametrosNegocio.SitiosTotal;
        public EstadoSitio? Estado(string id) => Todos.FirstOrDefault(s => s.Lugar.Id == id)?.Estado;
        public IReadOnlyList<string> Documentos => uid == null ? Array.Empty<string>() : privados.SelectMany(p => p.Value.Select(d => ServicioCuentas.RutaUsuario(uid) + "/" + p.Key + "/" + d.Id)).ToArray();
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;
        public async Task<CreacionSitio> Crear(string nombre, string tipo, Coordenada posicion, string direccion)
        {
            if (cerrado || uid == null || cuentas.Borrando || creando || !leidos.Contains("usuario")) return new CreacionSitio(ResultadoCrearSitio.NoPermitido);
            if (total >= ParametrosNegocio.SitiosTotal) return new CreacionSitio(ResultadoCrearSitio.TopeTotal);
            if (RestantesHoy == 0) return new CreacionSitio(ResultadoCrearSitio.TopeDiario);
            var errores = ReglaSitio.Validar(nombre, tipo, posicion, direccion);
            if (errores.Count != 0) return new CreacionSitio(errores.Contains(ErrorAlta.FueraDeZona) ? ResultadoCrearSitio.FueraDeZona : ResultadoCrearSitio.Invalido);
            var id = ReglaAlta.NuevoId(); int actual = sesion; creando = true;
            try {
                var sitio = new Sitio(new Lugar(id, nombre.Trim(), tipo, ReglaAlta.PlantillaDe(tipo).Value, posicion, (direccion ?? "").Trim()), EsFiable);
                var envio = sitios.Crear(uid, sitio, Dia);
                if (await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000)) != envio)
                { _ = Vigilar(envio, actual); return new CreacionSitio(ResultadoCrearSitio.EnCola, id); }
                var r = await envio;
                if (actual == sesion) creando = false;
                return new CreacionSitio(actual != sesion ? ResultadoCrearSitio.NoPermitido : r.Ok ? ResultadoCrearSitio.Creado : ResultadoCrearSitio.Fallo, r.Ok ? id : null);
            } catch { if (actual == sesion) creando = false; return new CreacionSitio(ResultadoCrearSitio.Fallo); }
        }
        async Task Vigilar(Task<Resultado<bool>> envio, int actual)
        {
            string error = null;
            try { var r = await envio; if (!r.Ok) error = r.Error; } catch { error = ErroresServidor.Desconocido; }
            if (actual != sesion || cerrado) return;
            creando = false; if (error != null) Rechazada?.Invoke(error); Cambiado?.Invoke();
        }
        public Task<Resultado<bool>> Votar(string id, bool existe)
        {
            if (cerrado || uid == null || cuentas.Borrando || !ReglaAlta.EsIdAlta(id) || Estado(id) == null ||
                Contiene("sitios", id) || Contiene("votos", id) || Estado(id) == EstadoSitio.Oculto) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            return sitios.Votar(uid, id, existe);
        }
        bool Contiene(string coleccion, string id) => privados.TryGetValue(coleccion, out var docs) && docs.Any(d => d.Id == id);
        void Seguir()
        {
            var nuevo = cuentas.Usuario?.Uid;
            if (cerrado) return;
            if (nuevo == uid) {
                if (uid == null) lectura.TrySetResult(Resultado<bool>.Exito(true));
                return;
            }
            sesion++; foreach (var e in escuchas) e?.Dispose(); escuchas.Clear();
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); lectura = new TaskCompletionSource<Resultado<bool>>();
            uid = nuevo; creando = false; total = aportes = 0; privados.Clear(); premiando.Clear(); intentosPremio.Clear(); leidos.Clear(); Poner(Array.Empty<Sitio>());
            if (uid == null) { lectura.TrySetResult(Resultado<bool>.Exito(true)); return; }
            int actual = sesion;
            Escuchar<IReadOnlyList<Sitio>>("publicos", actual, aviso => sitios.Escuchar(aviso), r => Poner(r));
            Escuchar<Documento>("usuario", actual, aviso => cuentas.Almacen.Escuchar(ServicioCuentas.RutaUsuario(uid), aviso), doc => {
                total = Numero(doc, "sitios"); aportes = Numero(doc, "aportes"); Cambiado?.Invoke();
            });
            foreach (var coleccion in new[] { "sitios", "sitiosDia", "votos" })
            {
                var clave = coleccion;
                Escuchar<IReadOnlyList<DocumentoConId>>(clave, actual, aviso => cuentas.Almacen.EscucharColeccion(ServicioCuentas.RutaUsuario(uid) + "/" + clave, aviso), docs => {
                    privados[clave] = docs; Premiar(); Cambiado?.Invoke();
                });
            }
        }
        // Cada fuente se recupera por separado; una respuesta de otra sesión nunca modifica esta.
        void Escuchar<T>(string clave, int actual, Func<Action<Resultado<T>>, IDisposable> abrir, Action<T> recibir)
        {
            if (cerrado || actual != sesion) return;
            IDisposable escucha = null; bool fallo = false;
            void Fallar(string error)
            {
                if (fallo) return; fallo = true; leidos.Remove(clave);
                // Si la lectura ya había salido bien, deja de valer: BorrarCuenta no debe creerla completa
                if (lectura.Task.IsCompleted && lectura.Task.Result.Ok) lectura = new TaskCompletionSource<Resultado<bool>>();
                lectura.TrySetResult(Resultado<bool>.Fallo(error));
                _ = Reintentar();
            }
            async Task Reintentar()
            {
                await esperar(10000);
                if (cerrado || actual != sesion) return;
                escucha?.Dispose(); escuchas.Remove(escucha);
                if (lectura.Task.IsCompleted && !lectura.Task.Result.Ok) lectura = new TaskCompletionSource<Resultado<bool>>();
                Escuchar(clave, actual, abrir, recibir);
            }
            try {
                escucha = abrir(r => {
                    if (cerrado || actual != sesion || fallo) return;
                    if (!r.Ok || r.Valor == null) { Fallar(r.Error ?? ErroresServidor.Desconocido); return; }
                    leidos.Add(clave); recibir(r.Valor);
                    if (leidos.Count == 5) lectura.TrySetResult(Resultado<bool>.Exito(true));
                });
                if (cerrado || actual != sesion) escucha?.Dispose(); else escuchas.Add(escucha);
            } catch { Fallar(ErroresServidor.Desconocido); }
        }

        void Poner(IReadOnlyList<Sitio> lista) { Todos = lista; lugares.PonerSitios(lista); Premiar(); Cambiado?.Invoke(); }
        void Premiar()
        {
            if (uid == null || cuentas.Borrando || !privados.TryGetValue("sitios", out var propios)) return;
            foreach (var d in propios)
            {
                var sitio = Todos.FirstOrDefault(s => s.Lugar.Id == d.Id);
                if (sitio == null || sitio.Confirmado || sitio.Estado != EstadoSitio.Confirmado ||
                    d.Documento.PorEnviar || !d.Documento.Campos.TryGetValue("premiado", out var p) || !(p is bool cobrado) || cobrado || !premiando.Add(d.Id)) continue;
                _ = Cobrar(uid, d.Id, sesion);
            }
        }
        async Task Cobrar(string usuario, string id, int actual)
        {
            bool ok, definitivo = false;
            try { var r = await sitios.Premiar(usuario, id); ok = r.Ok; definitivo = !ok && r.Error == ErroresServidor.SinPermiso; } catch { ok = false; }
            if (!ok && !definitivo)
            {
                intentosPremio.TryGetValue(id, out var intentos); intentosPremio[id] = ++intentos;
                if (intentos >= IntentosPremioMaximo) definitivo = true;
                else await esperar(10000);
            }
            // La marca del servidor impide duplicados incluso entre dispositivos. Un fallo permanente (sin permiso o
            // tres intentos) deja el id en «premiando» hasta cambiar de sesión: no se reintenta sin fin.
            if (actual == sesion && !cerrado && !definitivo) { premiando.Remove(id); if (!ok) Premiar(); }
        }
        static long Numero(Documento d, string clave) => d != null && d.Campos.TryGetValue(clave, out var n) && (n is long || n is int) ? Convert.ToInt64(n) : 0;
        public void Dispose()
        {
            if (cerrado) return; cerrado = true; sesion++;
            foreach (var e in escuchas) e?.Dispose(); escuchas.Clear(); cuentas.SesionCambiada -= Seguir;
            if (cuentas.Sitios == this) cuentas.Sitios = null;
            lugares.PonerSitios(null); lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
        }
    }
}
