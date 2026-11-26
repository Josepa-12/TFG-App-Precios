using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public sealed class ServicioVisitas : IDisposable
    {
        public const string ClavePendiente = "visitas.pendiente";
        readonly ServicioNavegacion navegacion;
        readonly ServicioCuentas cuentas;
        readonly IVisitas visitas;
        readonly IPreferencias preferencias;
        readonly Func<DateTime> reloj;
        readonly HashSet<string> enviando = new HashSet<string>();
        bool creada, cerrado;
        IDisposable escucha;
        string uid;
        string uidBorrando;
        int sesion;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();
        public IReadOnlyList<string> Documentos { get; private set; } = Array.Empty<string>();
        public Task<Resultado<bool>> EsperarLectura() => lectura.Task;
        public static string Coleccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/visitas";
        public event Action<Visita> VisitaCreada;

        public ServicioVisitas(ServicioNavegacion navegacion, ServicioCuentas cuentas, IVisitas visitas,
            IPreferencias preferencias, Func<DateTime> reloj = null)
        {
            this.navegacion = navegacion; this.cuentas = cuentas; this.visitas = visitas;
            this.preferencias = preferencias; this.reloj = reloj ?? (() => DateTime.UtcNow);
            navegacion.RutaIniciada += Empezar;
            navegacion.TiempoRestanteCambiado += Evaluar;
            navegacion.RutaTerminada += Terminar;
            navegacion.HaLlegado += AlLlegar;
            cuentas.SesionCambiada += Seguir;
            cuentas.Visitas = this;
            cuentas.TipoCambiado += AlCambiarCuenta;
            cuentas.BorradoCambiado += AlBorrar;
            cuentas.CuentaBorrada += LimpiarPendientes;
            Seguir();
        }
        void Seguir()
        {
            if (uid != cuentas.Usuario?.Uid)
            {
                escucha?.Dispose(); escucha = null;
                lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                lectura = new TaskCompletionSource<Resultado<bool>>();
                uid = cuentas.Usuario?.Uid; sesion++;
                Documentos = Array.Empty<string>();
                if (uid != null)
                {
                    int actual = sesion;
                    var nueva = visitas.Escuchar(uid, r =>
                    {
                        if (cerrado || actual != sesion) return;
                        if (lectura.Task.IsCompleted) lectura = new TaskCompletionSource<Resultado<bool>>();
                        if (!r.Ok) { lectura.TrySetResult(Resultado<bool>.Fallo(r.Error)); return; }
                        Documentos = r.Valor.Select(d => d.Id).ToArray();
                        lectura.TrySetResult(Resultado<bool>.Exito(true));
                    });
                    if (!cerrado && actual == sesion) escucha = nueva; else nueva.Dispose();
                }
            }
            AlCambiarCuenta();
        }
        void AlCambiarCuenta()
        {
            Reintentar();
            if (navegacion.Activa) Evaluar(navegacion.SegundosRestantes);
        }
        void AlBorrar() { if (cuentas.Borrando) uidBorrando = cuentas.Usuario?.Uid; }
        void LimpiarPendientes()
        {
            if (uidBorrando == null) return;
            Guardar(Pendientes().Where(r => Uri.UnescapeDataString(r.Split('|')[0]) != uidBorrando).ToList());
            uidBorrando = null;
        }
        void Empezar(string _) { creada = false; Evaluar(navegacion.SegundosRestantes); }
        void Terminar(MotivoFinRuta _) { creada = false; }
        // La llegada puede saltar directamente desde > 5 min y no emite el cambio de minuto.
        void AlLlegar(string _) => Evaluar(navegacion.SegundosRestantes);
        void Evaluar(double segundos)
        {
            if (cerrado || cuentas.Borrando || !navegacion.Activa || !ReglaVisita.PuedeCrear(navegacion.LugarDestino,
                cuentas.Usuario != null && cuentas.EsCliente, segundos, creada)) return;
            creada = true;
            var visita = new Visita(navegacion.LugarDestino.Id, reloj());
            string registro = Uri.EscapeDataString(cuentas.Usuario.Uid) + "|" + Uri.EscapeDataString(visita.LugarId) + "|" + visita.Fecha;
            var pendientes = Pendientes();
            if (!pendientes.Contains(registro)) { pendientes.Add(registro); Guardar(pendientes); }
            Reintentar();
        }
        // Varias rutas sin conexión no deben sobrescribir el pendiente anterior.
        List<string> Pendientes() => (preferencias.Leer(ClavePendiente) ?? "").Split('\n')
            .Where(s => s.Length > 0).ToList();
        void Guardar(List<string> pendientes)
        {
            if (pendientes.Count == 0) preferencias.Borrar(ClavePendiente);
            else preferencias.Guardar(ClavePendiente, string.Join("\n", pendientes));
        }
        void Reintentar()
        {
            if (cerrado || cuentas.Borrando || !cuentas.EsCliente || cuentas.Usuario == null) return;
            foreach (string registro in Pendientes())
            {
                var partes = registro.Split('|');
                if (partes.Length != 3 || Uri.UnescapeDataString(partes[0]) != cuentas.Usuario.Uid
                    || !DateTime.TryParseExact(partes[2], "yyyyMMdd", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var fecha)) continue;
                if (enviando.Add(registro)) _ = Enviar(registro, cuentas.Usuario.Uid,
                    new Visita(Uri.UnescapeDataString(partes[1]), fecha));
            }
        }
        async Task Enviar(string registro, string uid, Visita visita)
        {
            Resultado<bool> r;
            try { r = await visitas.Crear(uid, visita); }
            catch { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            enviando.Remove(registro);
            if (cerrado) return;
            if (r.Ok || r.Error == ErroresServidor.SinPermiso)
            {
                var pendientes = Pendientes(); pendientes.Remove(registro); Guardar(pendientes);
                if (r.Ok && r.Valor && cuentas.Usuario?.Uid == uid && cuentas.EsCliente && !cuentas.Borrando)
                    VisitaCreada?.Invoke(visita);
            }
        }
        public void Dispose()
        {
            cerrado = true;
            navegacion.RutaIniciada -= Empezar;
            navegacion.TiempoRestanteCambiado -= Evaluar;
            navegacion.RutaTerminada -= Terminar;
            navegacion.HaLlegado -= AlLlegar;
            cuentas.SesionCambiada -= Seguir;
            if (cuentas.Visitas == this) cuentas.Visitas = null;
            escucha?.Dispose(); escucha = null; sesion++;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            cuentas.TipoCambiado -= AlCambiarCuenta;
            cuentas.BorradoCambiado -= AlBorrar;
            cuentas.CuentaBorrada -= LimpiarPendientes;
        }
    }
}
