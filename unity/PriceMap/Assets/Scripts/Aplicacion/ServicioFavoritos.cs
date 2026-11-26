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
        string pendiente;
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
                    if (d.Documento.Campos.TryGetValue("tipo", out var tipo) && tipo as string == "lugar"
                        && d.Documento.Campos.TryGetValue("lugarId", out var id) && id as string == d.Id
                        && d.Documento.Campos.TryGetValue("creado", out var creado) && creado is DateTime fecha)
                        favoritos[d.Id] = new Favorito(d.Id, fecha);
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
            cuentas.ExigirCuenta(() => GuardarConCuenta(id));
        }
        void GuardarConCuenta(string id)
        {
            if (uid == null || cuentas.Borrando) return;
            if (!leidos) { pendiente = id; return; }
            if (Es(id)) return;
            _ = Escribir(id, HoraServidor.Ahora);
        }
        async Task Escribir(string id, object creado)
        {
            int actual = sesion;
            var r = await almacen.Escribir(Coleccion(uid) + "/" + id, new Dictionary<string, object>
                { ["tipo"] = "lugar", ["lugarId"] = id, ["creado"] = creado });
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
                _ = Escribir(favorito.LugarId, favorito.Creado);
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
