using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public sealed class ServicioFavoritos : IDisposable
    {
        readonly IAlmacen almacen;
        readonly ServicioCuentas cuentas;
        readonly Dictionary<string, Favorito> favoritos = new Dictionary<string, Favorito>();
        public IReadOnlyList<string> Documentos { get; private set; } = Array.Empty<string>();
        IDisposable escucha;
        string uid;
        int sesion;
        bool leidos;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;
        Favorito pendiente;
        public IReadOnlyList<Favorito> Favoritos => favoritos.Values.ToArray();
        public event Action Cambiados;
        public event Action<string> Fallo;
        public event Action<Action> Quitado;
        public ServicioFavoritos(IAlmacen almacen, ServicioCuentas cuentas)
        {
            this.almacen = almacen;
            this.cuentas = cuentas;
            cuentas.SesionCambiada += Seguir;
            cuentas.Favoritos = this;
            Seguir();
        }
        public bool Es(string id) => id != null && favoritos.ContainsKey(id);
        public static string Coleccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/favoritos";
        void Seguir()
        {
            if (uid == cuentas.Usuario?.Uid) return;
            escucha?.Dispose(); escucha = null;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            lectura = new TaskCompletionSource<Resultado<bool>>();
            uid = cuentas.Usuario?.Uid; sesion++; leidos = false; pendiente = null;
            Documentos = Array.Empty<string>();
            favoritos.Clear(); Cambiados?.Invoke();
            if (uid == null) return;
            int actual = sesion;
            var nueva = almacen.EscucharColeccion(Coleccion(uid), r =>
            {
                if (actual != sesion) return;
                if (!r.Ok) { pendiente = null; lectura.TrySetResult(Resultado<bool>.Fallo(r.Error)); Fallo?.Invoke(r.Error); return; }
                Documentos = r.Valor.Select(d => d.Id).ToArray();
                favoritos.Clear();
                foreach (var d in r.Valor)
                {
                    var c = d.Documento.Campos;
                    if (!c.TryGetValue("creado", out var creado) || !(creado is DateTime fecha)
                        || !c.TryGetValue("tipo", out var tipo)) continue;
                    if (tipo as string == "lugar" && c.Count == 3 && c.TryGetValue("lugarId", out var id) && id as string == d.Id)
                        favoritos[d.Id] = new Favorito(d.Id, fecha);
                    else if (tipo as string == "punto" && c.Count == 6 && d.Id.StartsWith("punto:")
                        && c.TryGetValue("nombre", out var n) && n is string nombre && nombre.Trim().Length >= 1 && nombre.Length <= 40
                        && c.TryGetValue("direccion", out var dir) && dir is string direccion && direccion.Length <= 200
                        && c.TryGetValue("lat", out var lat) && Numero(lat, -90, 90, out var latitud)
                        && c.TryGetValue("lon", out var lon) && Numero(lon, -180, 180, out var longitud))
                        favoritos[d.Id] = new Favorito(d.Id, fecha, nombre, new Coordenada(latitud, longitud), direccion);
                }
                leidos = true;
                lectura.TrySetResult(Resultado<bool>.Exito(true));
                Cambiados?.Invoke();
                var guardar = pendiente; pendiente = null;
                if (guardar != null) GuardarConCuenta(guardar);
            });
            if (actual == sesion) escucha = nueva; else nueva.Dispose();
        }
        public void Guardar(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Contains("/")) return;
            cuentas.ExigirCuenta(() => GuardarConCuenta(new Favorito(id, default)));
        }
        static bool Numero(object valor, double minimo, double maximo, out double numero)
        {
            numero = 0;
            if (!(valor is double || valor is float || valor is long || valor is int)) return false;
            numero = Convert.ToDouble(valor);
            return numero >= minimo && numero <= maximo;
        }
        public string GuardarPunto(string nombre, Coordenada posicion, string direccion)
        {
            nombre = nombre?.Trim(); direccion = direccion ?? "";
            if (string.IsNullOrEmpty(nombre) || nombre.Length > 40 || direccion.Length > 200
                || !Numero(posicion.Latitud, -90, 90, out _) || !Numero(posicion.Longitud, -180, 180, out _)) return null;
            const string letras = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var bytes = new byte[1]; var caracteres = new char[20];
            using (var azar = System.Security.Cryptography.RandomNumberGenerator.Create())
                for (int i = 0; i < caracteres.Length; i++)
                { do { azar.GetBytes(bytes); } while (bytes[0] >= 248); caracteres[i] = letras[bytes[0] % letras.Length]; }
            var favorito = new Favorito("punto:" + new string(caracteres), default, nombre, posicion, direccion);
            cuentas.ExigirCuenta(() => GuardarConCuenta(favorito));
            return favorito.Id;
        }
        void GuardarConCuenta(Favorito favorito)
        {
            if (uid == null || cuentas.Borrando) return;
            if (!leidos) { pendiente = favorito; return; }
            if (Es(favorito.Id)) return;
            _ = Escribir(favorito, HoraServidor.Ahora);
        }
        async Task Escribir(Favorito favorito, object creado)
        {
            int actual = sesion;
            var campos = favorito.EsPunto
                ? new Dictionary<string, object> { ["tipo"] = "punto", ["nombre"] = favorito.Nombre,
                    ["lat"] = favorito.Posicion.Latitud, ["lon"] = favorito.Posicion.Longitud, ["direccion"] = favorito.Direccion, ["creado"] = creado }
                : new Dictionary<string, object> { ["tipo"] = "lugar", ["lugarId"] = favorito.Id, ["creado"] = creado };
            var r = await almacen.Escribir(Coleccion(uid) + "/" + favorito.Id, campos);
            if (actual == sesion && !r.Ok) Fallo?.Invoke(r.Error);
        }
        public void Quitar(string id)
        {
            if (uid == null || cuentas.Borrando || !favoritos.TryGetValue(id, out var favorito)) return;
            int actual = sesion;
            var tarea = almacen.Borrar(Coleccion(uid) + "/" + id);
            var vence = DateTime.UtcNow.AddSeconds(3);
            bool usado = false;
            Quitado?.Invoke(() =>
            {
                if (usado || actual != sesion || DateTime.UtcNow > vence || cuentas.Borrando) return;
                usado = true;
                Deshacer(favorito);
            });
            _ = Comprobar(tarea, actual);
        }
        public void Deshacer(Favorito favorito)
        {
            if (uid != null && !cuentas.Borrando && !Es(favorito.LugarId))
                _ = Escribir(favorito, favorito.Creado);
        }
        async Task Comprobar(Task<Resultado<bool>> tarea, int actual)
        {
            var r = await tarea;
            if (actual == sesion && !r.Ok) Fallo?.Invoke(r.Error);
        }
        public void Dispose()
        {
            cuentas.SesionCambiada -= Seguir;
            if (cuentas.Favoritos == this) cuentas.Favoritos = null;
            escucha?.Dispose(); escucha = null; sesion++;
        }
    }
}
