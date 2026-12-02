using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Monedas, XP y nivel del cliente con sesión (historia 4.11; FR48, FR49), leídos de «usuarios/&lt;uid&gt;». Es el saldo
    /// del servidor: una foto con escrituras del móvil aún por enviar (un lote en la cola) no cuenta hasta que se confirma.
    /// Sin sesión o con una cuenta de negocio, todo a 0 y sin escucha.
    /// </summary>
    public sealed class ServicioProgreso : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly IAlmacen almacen;
        IDisposable escucha;
        string escuchado;
        int turno;
        bool cerrado, vistoServidor;

        public long Monedas { get; private set; }
        public long Xp { get; private set; }
        public Nivel Nivel => Nivel.De(Xp);
        /// <summary>XP dentro del nivel (de <see cref="ParametrosNegocio.XpPorNivel"/>).</summary>
        public int Progreso => Nivel.Progreso;
        /// <summary>Han cambiado las monedas o la XP.</summary>
        public event Action Cambiado;

        public ServicioProgreso(ServicioCuentas cuentas, IAlmacen almacen = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.almacen = almacen ?? cuentas.Almacen;
            cuentas.Progreso = this;
            cuentas.SesionCambiada += Seguir;
            cuentas.TipoCambiado += Seguir;
            Seguir();
        }

        void Seguir()
        {
            var uid = !cerrado && almacen != null && cuentas.EsCliente ? cuentas.Usuario?.Uid : null;
            if (uid != null && uid == escuchado) return;
            Parar();
            Poner(0, 0);
            if (uid == null) return;
            escuchado = uid;
            vistoServidor = false;
            int este = ++turno;
            IDisposable nueva = null;
            try { nueva = almacen.Escuchar(ServicioCuentas.RutaUsuario(uid), r => AlCambiar(este, r)); }
            catch { nueva = null; }
            // Un fallo al momento ya paró la escucha (AlCambiar cambió el turno)
            if (este == turno) escucha = nueva; else nueva?.Dispose();
        }

        void AlCambiar(int este, Resultado<Documento> r)
        {
            if (cerrado || este != turno) return;
            if (!r.Ok || r.Valor == null)
            {
                // Tras un fallo ya no avisa: se queda con lo último y el siguiente cambio de sesión o de tipo vuelve a escuchar
                turno++; escucha?.Dispose(); escucha = null; escuchado = null;
                return;
            }
            var doc = r.Valor;
            // El lote sigue en la cola: el servidor aún no lo ha sumado. Sin ninguna foto del servidor aún en esta
            // escucha (abrir con algo en cola), se enseña lo que hay antes que dejarlo a 0
            if (doc.PorEnviar && vistoServidor) return;
            if (!doc.PorEnviar) vistoServidor = true;
            if (!doc.Existe) { if (!doc.DelMovil) Poner(0, 0); return; }
            Poner(Numero(doc.Campos, "monedas"), Numero(doc.Campos, "xp"));
        }

        void Poner(long monedas, long xp)
        {
            if (monedas == Monedas && xp == Xp) return;
            Monedas = monedas; Xp = xp;
            Cambiado?.Invoke();
        }

        static long Numero(IReadOnlyDictionary<string, object> campos, string clave)
        {
            if (!campos.TryGetValue(clave, out var v)) return 0;
            switch (v)
            {
                case long n: return Math.Max(0, n);
                case int i: return Math.Max(0, i);
                case double d when !double.IsNaN(d) && !double.IsInfinity(d): return Math.Max(0, (long)Math.Floor(d));
                default: return 0;
            }
        }

        void Parar()
        {
            turno++;
            escucha?.Dispose(); escucha = null; escuchado = null;
        }

        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true;
            Parar();
            cuentas.SesionCambiada -= Seguir; cuentas.TipoCambiado -= Seguir;
            if (cuentas.Progreso == this) cuentas.Progreso = null;
        }
    }
}
