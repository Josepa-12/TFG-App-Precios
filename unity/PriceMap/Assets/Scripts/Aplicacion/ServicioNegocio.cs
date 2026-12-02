using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public sealed class ServicioNegocio : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly INegocio negocio;
        IDisposable escucha;
        string uid;
        int sesion;
        bool cerrado;
        TaskCompletionSource<Resultado<bool>> lectura = new TaskCompletionSource<Resultado<bool>>();
        public IReadOnlyList<string> Locales { get; private set; } = Array.Empty<string>();
        public IReadOnlyList<string> Documentos => Locales;
        public event Action Cambiado;
        public event Action<string> Fallo;
        public static string Coleccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/locales";
        readonly HashSet<Task> operaciones = new HashSet<Task>();
        public async Task<Resultado<bool>> EsperarLectura()
        {
            // Borrando impide nuevas reclamaciones; las que ya escribían deben acabar antes de enumerar los locales.
            await Task.WhenAll(operaciones.ToArray());
            return await lectura.Task;
        }
        public ServicioNegocio(ServicioCuentas cuentas, INegocio negocio)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.negocio = negocio ?? throw new ArgumentNullException(nameof(negocio));
            cuentas.Negocio = this;
            cuentas.SesionCambiada += Seguir;
            cuentas.TipoCambiado += Seguir;
            Seguir();
        }
        public bool Puede => !cerrado && cuentas.Usuario != null && cuentas.Tipo == TipoCuenta.Negocio && !cuentas.Borrando;
        static bool Valido(string id) => id != null && Regex.IsMatch(id, @"^[a-z0-9-]{1,60}\z");
        public bool Mia(Propiedad propiedad) => propiedad != null && propiedad.Uid == cuentas.Usuario?.Uid && propiedad.Estado == EstadoPropiedad.Verificada;
        public async Task<Resultado<Propiedad>> De(string lugarId)
        {
            if (cerrado || cuentas.Usuario == null) return Resultado<Propiedad>.Fallo(ErroresServidor.SinPermiso);
            if (!Valido(lugarId)) return Resultado<Propiedad>.Fallo(ErroresServidor.NoValido);
            int actual = sesion;
            var usuario = cuentas.Usuario.Uid;
            try
            {
                var r = await negocio.De(lugarId);
                return actual == sesion && !cerrado && cuentas.Usuario?.Uid == usuario ? r : Resultado<Propiedad>.Fallo(ErroresServidor.SinPermiso);
            }
            catch { return Resultado<Propiedad>.Fallo(ErroresServidor.Desconocido); }
        }
        public Task<ResultadoReclamo> Reclamar(string lugarId) => Ejecutar(lugarId, false);
        public Task<ResultadoReclamo> Promover(string lugarId) => Ejecutar(lugarId, true);
        async Task<ResultadoReclamo> Ejecutar(string lugarId, bool promover)
        {
            var operacion = Resolver(lugarId, promover);
            operaciones.Add(operacion);
            try { return await operacion; }
            finally { operaciones.Remove(operacion); }
        }
        static ResultadoReclamo Error(string codigo) => new ResultadoReclamo(EstadoReclamo.Fallo, error: codigo);
        async Task<ResultadoReclamo> Resolver(string lugarId, bool promover)
        {
            if (!Puede) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
            if (!Valido(lugarId)) return Error(ErroresServidor.NoValido);
            var usuario = cuentas.Usuario;
            int actual = sesion;
            bool Sigue() => Puede && actual == sesion && cuentas.Usuario.Uid == usuario.Uid;
            try
            {
                var propiedad = await negocio.De(lugarId);
                if (!Sigue()) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
                if (!propiedad.Ok) return Error(propiedad.Error);
                if (propiedad.Valor != null && propiedad.Valor.Uid != usuario.Uid) return new ResultadoReclamo(EstadoReclamo.YaReclamado);
                if (promover && propiedad.Valor == null) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
                if (propiedad.Valor?.Estado == EstadoPropiedad.Verificada) return new ResultadoReclamo(EstadoReclamo.Verificada);
                var contacto = await negocio.Contacto(lugarId);
                if (!Sigue()) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
                if (!contacto.Ok) return Error(contacto.Error);
                usuario = cuentas.Usuario;
                MotivoReclamo? motivo = string.IsNullOrWhiteSpace(contacto.Valor) ? MotivoReclamo.SinContacto
                    : !usuario.CorreoVerificado ? MotivoReclamo.CorreoSinVerificar
                    : !ReglaCorreo.Coincide(usuario.Correo, contacto.Valor) ? MotivoReclamo.CorreoNoCoincide : (MotivoReclamo?)null;
                var resultado = new ResultadoReclamo(motivo == null ? EstadoReclamo.Verificada : EstadoReclamo.Pendiente, motivo,
                    motivo == MotivoReclamo.CorreoNoCoincide ? ReglaCorreo.Enmascarar(contacto.Valor) : null);
                if (propiedad.Valor != null && motivo != null) return resultado;
                var escrito = propiedad.Valor == null
                    ? await negocio.Crear(usuario.Uid, lugarId, motivo == null ? EstadoPropiedad.Verificada : EstadoPropiedad.Pendiente)
                    : await negocio.Promover(lugarId);
                if (!Sigue()) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
                if (!escrito.Ok)
                {
                    // Una reclamación concurrente puede ganar entre la lectura y el lote.
                    if (escrito.Error == ErroresServidor.SinPermiso)
                    {
                        var ahora = await negocio.De(lugarId);
                        if (!Sigue()) return new ResultadoReclamo(EstadoReclamo.NoPermitido);
                        if (ahora.Ok && ahora.Valor != null)
                        {
                            if (ahora.Valor.Uid != usuario.Uid) return new ResultadoReclamo(EstadoReclamo.YaReclamado);
                            return ahora.Valor.Estado == EstadoPropiedad.Verificada
                                ? new ResultadoReclamo(EstadoReclamo.Verificada)
                                : new ResultadoReclamo(EstadoReclamo.Pendiente, motivo, resultado.ContactoEnmascarado);
                        }
                    }
                    return Error(escrito.Error);
                }
                return resultado;
            }
            catch { return Error(ErroresServidor.Desconocido); }
        }
        void Seguir()
        {
            if (cerrado) return;
            var nuevo = cuentas.Tipo == TipoCuenta.Negocio ? cuentas.Usuario?.Uid : null;
            if (nuevo == uid && (nuevo == null || escucha != null)) return;
            escucha?.Dispose(); escucha = null;
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            lectura = new TaskCompletionSource<Resultado<bool>>();
            uid = nuevo; int actual = ++sesion;
            Locales = Array.Empty<string>(); Cambiado?.Invoke();
            if (uid == null) return;
            try
            {
                var nueva = negocio.Escuchar(uid, r => {
                    if (actual != sesion || cerrado) return;
                    if (!r.Ok) { lectura.TrySetResult(Resultado<bool>.Fallo(r.Error)); Fallo?.Invoke(r.Error); return; }
                    Locales = r.Valor;
                    lectura.TrySetResult(Resultado<bool>.Exito(true)); Cambiado?.Invoke();
                });
                if (actual == sesion && !cerrado) escucha = nueva; else nueva?.Dispose();
            }
            catch { lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido)); }
        }
        public void Dispose()
        {
            cerrado = true; sesion++; escucha?.Dispose();
            cuentas.SesionCambiada -= Seguir; cuentas.TipoCambiado -= Seguir;
            if (cuentas.Negocio == this) cuentas.Negocio = null;
            Locales = Array.Empty<string>();
            lectura.TrySetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
        }
    }
}
