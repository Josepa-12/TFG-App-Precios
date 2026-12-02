using System;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Cómo acabó un aviso.</summary>
    public enum EstadoAviso
    {
        /// <summary>El servidor lo confirmó.</summary>
        Enviado,
        /// <summary>Venció la espera: sigue en la cola de Firestore y se enviará al volver la conexión.</summary>
        EnCola,
        /// <summary>Ese usuario ya avisó de ese concepto hoy («Ya avisaste hoy de este precio»).</summary>
        YaAvisado,
        /// <summary>Sin sesión, cuenta de negocio o borrando la cuenta: no se avisa (la pantalla pide cuenta antes).</summary>
        NoPermitido,
        /// <summary>Lugar, concepto o motivo que no valen.</summary>
        NoValido,
        /// <summary>Falló; <see cref="ResultadoAviso.Error"/> es un código de <see cref="ErroresServidor"/>.</summary>
        Fallo,
    }

    public sealed class ResultadoAviso
    {
        public EstadoAviso Estado { get; }
        public string Error { get; }
        public ResultadoAviso(EstadoAviso estado, string error = null) { Estado = estado; Error = error; }
        /// <summary>El aviso está dado (confirmado o en la cola): la pantalla dice «Gracias, lo revisaremos con otros avisos».</summary>
        public bool Dado => Estado == EstadoAviso.Enviado || Estado == EstadoAviso.EnCola;
    }

    /// <summary>
    /// Avisar de que un precio está mal (historia 7.1; FR34, FR10). Solo clientes (ExigirCuenta lo hace la pantalla); un
    /// aviso por usuario, concepto y día UTC; el peso sale de los aportes de precio del cliente (<see cref="ReglaPeso"/>).
    /// Sin conexión se queda en la cola de Firestore pasados <see cref="ParametrosNegocio.AporteEsperaSegundos"/>.
    /// </summary>
    public sealed class ServicioAvisos : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly IAvisos avisos;
        readonly Func<DateTime> reloj;
        readonly Func<int, Task> esperar;
        readonly Func<long> aportes;
        bool cerrado;

        /// <summary>Se ha dado un aviso (enviado o en la cola).</summary>
        public event Action<Aviso> AvisoDado;

        /// <param name="aportesCliente">Aportes de precio del cliente para el peso; por defecto, los de <see cref="ServicioProgreso"/> (0 sin él).</param>
        public ServicioAvisos(ServicioCuentas cuentas, IAvisos avisos, Func<DateTime> reloj = null, Func<int, Task> esperar = null,
            Func<long> aportesCliente = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.avisos = avisos ?? throw new ArgumentNullException(nameof(avisos));
            this.reloj = reloj ?? (() => DateTime.UtcNow);
            this.esperar = esperar ?? Task.Delay;
            this.aportes = aportesCliente ?? (() => cuentas.Progreso?.Aportes ?? 0);
            cuentas.Avisos = this;
        }

        /// <summary>Hay sesión de cliente y no se está borrando la cuenta.</summary>
        public bool Puede => !cerrado && cuentas.Usuario != null && cuentas.EsCliente && !cuentas.Borrando;

        /// <summary>
        /// Avisa. «cerrado» va siempre sobre todo el negocio (el concepto que llegue se ignora); los demás motivos piden un
        /// concepto del lugar.
        /// </summary>
        public async Task<ResultadoAviso> Avisar(string lugarId, string conceptoId, TipoAviso tipo)
        {
            if (!Puede) return new ResultadoAviso(EstadoAviso.NoPermitido);
            var uid = cuentas.Usuario.Uid;
            Aviso aviso;
            try
            {
                aviso = new Aviso(lugarId, tipo == TipoAviso.Cerrado ? Aviso.TodoElNegocio : conceptoId, tipo,
                    ReglaPeso.De(aportes()), reloj());
            }
            catch (ArgumentException) { return new ResultadoAviso(EstadoAviso.NoValido); }

            var envio = Enviar(uid, aviso);
            var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.AporteEsperaSegundos * 1000));
            var enCola = primero != envio;
            var r = enCola ? Resultado<bool>.Exito(true) : await envio;
            if (cerrado) return new ResultadoAviso(EstadoAviso.NoPermitido);
            if (!r.Ok) return new ResultadoAviso(r.Error == ErroresServidor.NoValido ? EstadoAviso.NoValido : EstadoAviso.Fallo, r.Error);
            if (!r.Valor && !enCola) return new ResultadoAviso(EstadoAviso.YaAvisado);
            AvisoDado?.Invoke(aviso);
            return new ResultadoAviso(enCola ? EstadoAviso.EnCola : EstadoAviso.Enviado);
        }

        async Task<Resultado<bool>> Enviar(string uid, Aviso aviso)
        {
            try { return await avisos.Crear(uid, aviso); }
            catch { return Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
        }

        public void Dispose()
        {
            cerrado = true;
            if (cuentas.Avisos == this) cuentas.Avisos = null;
        }
    }
}
