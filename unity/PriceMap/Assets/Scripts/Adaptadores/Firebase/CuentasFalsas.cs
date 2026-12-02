using System;
using System.Threading;
using System.Threading.Tasks;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Cuentas de mentira (PC, editor y captura de pruebas): nunca tocan Firebase ni guardan la sesión. Se entra siempre como
    /// Ana o con el correo escrito, salvo que se cambie Responder o ResponderCorreo; la contraseña no se mira ni se guarda.
    /// </summary>
    public sealed class CuentasFalsas : ICuentas
    {
        public static readonly UsuarioCuenta Ana = new UsuarioCuenta("falsa", "Ana García", "ana@example.com", conGoogle: true);

        /// <summary>Lo que contesta Google a cada petición.</summary>
        public Func<CancellationToken, Task<Resultado<UsuarioCuenta>>> Responder { get; set; } =
            _ => Task.FromResult(Resultado<UsuarioCuenta>.Exito(Ana));

        /// <summary>Lo que contesta al crear una cuenta y al entrar con correo (correo, contraseña).</summary>
        public Func<string, string, CancellationToken, Task<Resultado<UsuarioCuenta>>> ResponderCorreo { get; set; } =
            (correo, _, __) => Task.FromResult(Resultado<UsuarioCuenta>.Exito(new UsuarioCuenta("falsa", null, correo)));

        /// <summary>Lo que contesta al pedir el enlace de la contraseña.</summary>
        public Func<string, CancellationToken, Task<Resultado<bool>>> ResponderContrasena { get; set; } =
            (_, __) => Task.FromResult(Resultado<bool>.Exito(true));

        /// <summary>Peticiones hechas.</summary>
        public int Peticiones { get; private set; }

        /// <summary>El método de la última petición (nameof), sin sus datos; null si ninguna.</summary>
        public string Ultima { get; private set; }

        public UsuarioCuenta Usuario { get; private set; }
        public event Action Cambiado;

        public Task<Resultado<UsuarioCuenta>> EntrarConGoogle(CancellationToken ct) => Entrar(nameof(EntrarConGoogle), Responder, ct);

        public Task<Resultado<UsuarioCuenta>> CrearConCorreo(string correo, string contrasena, CancellationToken ct) =>
            Entrar(nameof(CrearConCorreo), t => ResponderCorreo(correo, contrasena, t), ct);

        public Task<Resultado<UsuarioCuenta>> EntrarConCorreo(string correo, string contrasena, CancellationToken ct) =>
            Entrar(nameof(EntrarConCorreo), t => ResponderCorreo(correo, contrasena, t), ct);

        public async Task<Resultado<bool>> EnviarContrasena(string correo, CancellationToken ct)
        {
            Peticiones++;
            Ultima = nameof(EnviarContrasena);
            var r = await ResponderContrasena(correo, ct);
            return ct.IsCancellationRequested ? Resultado<bool>.Fallo(ErroresCuenta.Cancelado) : r;
        }

        async Task<Resultado<UsuarioCuenta>> Entrar(string que, Func<CancellationToken, Task<Resultado<UsuarioCuenta>>> responder, CancellationToken ct)
        {
            Peticiones++;
            Ultima = que;
            var r = await responder(ct);
            if (ct.IsCancellationRequested) return Resultado<UsuarioCuenta>.Fallo(ErroresCuenta.Cancelado);
            if (r.Ok) Poner(r.Valor);
            return r;
        }

        /// <summary>Lo que contesta al confirmar la cuenta antes de borrarla (contraseña; null con Google).</summary>
        public Func<string, CancellationToken, Task<Resultado<bool>>> ResponderConfirmar { get; set; } =
            (_, __) => Task.FromResult(Resultado<bool>.Exito(true));

        /// <summary>Lo que contesta al borrar la cuenta; si sale bien, sin sesión.</summary>
        public Func<CancellationToken, Task<Resultado<bool>>> ResponderBorrar { get; set; } =
            _ => Task.FromResult(Resultado<bool>.Exito(true));

        /// <summary>Confirmaciones pedidas y cuentas borradas.</summary>
        public int Confirmaciones { get; private set; }
        public int Borradas { get; private set; }

        public async Task<Resultado<bool>> Confirmar(string contrasena, CancellationToken ct)
        {
            Confirmaciones++;
            Ultima = nameof(Confirmar);
            var r = await ResponderConfirmar(contrasena, ct);
            return ct.IsCancellationRequested ? Resultado<bool>.Fallo(ErroresCuenta.Cancelado) : r;
        }

        public async Task<Resultado<bool>> Borrar(CancellationToken ct)
        {
            Ultima = nameof(Borrar);
            var r = await ResponderBorrar(ct);
            if (!r.Ok) return r;
            Borradas++;
            if (Usuario != null) Poner(null);
            return r;
        }

        /// <summary>Veces que se ha llamado a Salir.</summary>
        public int Salidas { get; private set; }

        public Func<string, CancellationToken, Task<Resultado<bool>>> ResponderVerificacion { get; set; } =
            (_, __) => Task.FromResult(Resultado<bool>.Exito(true));
        public Func<UsuarioCuenta, UsuarioCuenta> AlRecargar { get; set; } = u => u;
        /// <summary>Si no es null, Recargar falla con este código (sin tocar al usuario).</summary>
        public string FalloRecarga { get; set; }
        public Task<Resultado<bool>> EnviarVerificacion(CancellationToken ct) => Verificar(nameof(EnviarVerificacion), Usuario?.Correo, ct);
        public Task<Resultado<bool>> CambiarCorreo(string nuevo, CancellationToken ct) => Verificar(nameof(CambiarCorreo), nuevo, ct);
        async Task<Resultado<bool>> Verificar(string que, string correo, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Resultado<bool>.Fallo(ErroresCuenta.Cancelado);
            if (Usuario == null) return Resultado<bool>.Fallo(ErroresCuenta.Desconocido);
            Ultima = que; Peticiones++;
            var r = await ResponderVerificacion(correo, ct);
            return ct.IsCancellationRequested ? Resultado<bool>.Fallo(ErroresCuenta.Cancelado) : r;
        }
        public Task<Resultado<bool>> Recargar(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado));
            if (Usuario == null) return Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.Desconocido));
            if (FalloRecarga != null) return Task.FromResult(Resultado<bool>.Fallo(FalloRecarga));
            Ultima = nameof(Recargar); Peticiones++; Poner(AlRecargar(Usuario));
            return Task.FromResult(Resultado<bool>.Exito(true));
        }

        public void Salir()
        {
            Salidas++;
            if (Usuario != null) Poner(null);
        }

        /// <summary>Cambia la sesión, como al recuperar la guardada (null: sin sesión).</summary>
        public void Poner(UsuarioCuenta usuario)
        {
            Usuario = usuario;
            Cambiado?.Invoke();
        }
    }
}
