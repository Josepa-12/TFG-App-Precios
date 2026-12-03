using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Plan de tarde del cliente (historia 9.1; FR54, AD-18): dueño de «usuarios/&lt;uid&gt;.plan». Solo con sesión de cliente
    /// (un negocio no tiene plan). Escucha el documento y aplica lo que llega sin volver a subirlo (varios móviles); cada
    /// cambio del usuario sube el plan entero. Un cambio pedido antes de la primera lectura espera a ella, para no pisar el
    /// plan de otro móvil. Sin conexión, los cambios se quedan en la cola de Firestore.
    /// </summary>
    public sealed class ServicioPlan : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly IPlan puerto;
        readonly Action<string> registrar;
        readonly List<(Action ejecutar, Action<ResultadoPlan> alTerminar)> esperando = new List<(Action, Action<ResultadoPlan>)>(); // cambios pedidos antes de la primera lectura

        IDisposable escucha;
        string uid;
        int sesion;
        bool leido;

        /// <summary>El plan de ahora (vacío sin sesión de cliente o sin leer).</summary>
        public Plan Plan { get; private set; } = Plan.Vacio;

        /// <summary>El plan cambió (por el usuario o por otro móvil).</summary>
        public event Action Cambiado;

        /// <summary>No se pudo leer o guardar (código de ErroresServidor).</summary>
        public event Action<string> Fallo;

        public ServicioPlan(ServicioCuentas cuentas, IPlan puerto, Action<string> registrar = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.puerto = puerto ?? throw new ArgumentNullException(nameof(puerto));
            if (cuentas.Plan != null) throw new InvalidOperationException("Ya hay un plan sobre estas cuentas.");
            this.registrar = registrar;
            cuentas.SesionCambiada += Seguir;
            cuentas.TipoCambiado += Seguir;
            cuentas.Plan = this;
            Seguir();
        }

        /// <summary>Hay sesión de cliente y se está siguiendo su documento.</summary>
        public bool Activo => uid != null;
        /// <summary>Ya llegó la primera lectura del documento (hasta entonces el plan está vacío aunque haya paradas guardadas).</summary>
        public bool Leido => leido;
        public bool Hay => Plan.Cuenta > 0;
        public int Cuenta => Plan.Cuenta;
        public bool EsDeLugar(string lugarId) => ReglaPlan.IndiceDeLugar(Plan, lugarId) >= 0;

        void Seguir()
        {
            string nuevo = cuentas.Usuario != null && cuentas.EsCliente ? cuentas.Usuario.Uid : null;
            if (nuevo == uid) return;
            escucha?.Dispose();
            escucha = null;
            VaciarEspera(ResultadoPlan.NoValido);
            uid = nuevo;
            sesion++;
            leido = false;
            bool habia = Plan.Cuenta > 0 || Plan.Personas != ParametrosNegocio.PlanPersonasMinimo;
            Plan = Plan.Vacio;
            if (habia) Cambiado?.Invoke();
            if (uid == null) return;
            int actual = sesion;
            var nueva = puerto.Escuchar(uid, r => AlLeer(actual, r));
            if (actual == sesion) escucha = nueva; else nueva?.Dispose();
        }

        void AlLeer(int actual, Resultado<Plan> r)
        {
            if (actual != sesion) return;
            if (!r.Ok)
            {
                registrar?.Invoke($"PriceMap: no se pudo leer el plan ({r.Error}).");
                Fallo?.Invoke(r.Error);
                if (!leido) VaciarEspera(ResultadoPlan.Error); // lo pedido antes de leer no se pierde en silencio
                return;
            }
            Plan = r.Valor ?? Plan.Vacio;
            bool primera = !leido;
            leido = true;
            Cambiado?.Invoke();
            if (!primera) return;
            var cola = esperando.ToArray();
            esperando.Clear();
            foreach (var (ejecutar, _) in cola) ejecutar();
        }

        /// <summary>Descarta lo que esperaba la primera lectura avisando a cada petición del resultado.</summary>
        void VaciarEspera(ResultadoPlan resultado)
        {
            var cola = esperando.ToArray();
            esperando.Clear();
            foreach (var (_, alTerminar) in cola) alTerminar?.Invoke(resultado);
        }

        /// <summary>
        /// Añade una parada. Sin cuenta abre la hoja y lo hace al entrar. <paramref name="alTerminar"/> recibe el resultado
        /// (NoValido si la cuenta no es de cliente).
        /// </summary>
        public void Anadir(Parada parada, Action<ResultadoPlan> alTerminar = null) =>
            Pedir(plan => { var r = ReglaPlan.Anadir(plan, parada, out var nuevo); return (r, nuevo); }, alTerminar);

        /// <summary>Quita la parada con ese id (lugar o punto).</summary>
        public void Quitar(string id, Action<ResultadoPlan> alTerminar = null) =>
            Pedir(plan =>
            {
                int i = ReglaPlan.IndiceDe(plan, id);
                return i < 0 ? (ResultadoPlan.NoValido, plan) : (ResultadoPlan.Hecho, ReglaPlan.Quitar(plan, i));
            }, alTerminar);

        // Las paradas se piden por su id, no por su posición: si otro móvil cambia el plan mientras se arrastra, no se mueve otra.
        public void Subir(string id) => CambiarEn(id, (plan, i) => ReglaPlan.Subir(plan, i));
        public void Bajar(string id) => CambiarEn(id, (plan, i) => ReglaPlan.Bajar(plan, i));
        /// <summary>Lleva la parada con ese id a la posición <paramref name="a"/> (0…).</summary>
        public void Mover(string id, int a) => CambiarEn(id, (plan, i) => ReglaPlan.Mover(plan, i, a));
        public void Personas(int personas) => Cambiar(plan => ReglaPlan.Personas(plan, personas));
        public void AlternarConcepto(string id, string conceptoId) => CambiarEn(id, (plan, i) => ReglaPlan.AlternarConcepto(plan, i, conceptoId));
        public void Renombrar(string id, string nombre) => CambiarEn(id, (plan, i) => ReglaPlan.Renombrar(plan, i, nombre));

        void CambiarEn(string id, Func<Plan, int, Plan> cambio) =>
            Cambiar(plan => { int i = ReglaPlan.IndiceDe(plan, id); return i < 0 ? plan : cambio(plan, i); });

        /// <summary>Quita todas las paradas (las personas se quedan).</summary>
        public void Vaciar() => Cambiar(plan => new Plan(plan.Personas, Array.Empty<Parada>()));

        void Cambiar(Func<Plan, Plan> cambio) =>
            Pedir(plan => (ResultadoPlan.Hecho, cambio(plan)), null, exigirCuenta: false);

        void Pedir(Func<Plan, (ResultadoPlan resultado, Plan nuevo)> cambio, Action<ResultadoPlan> alTerminar, bool exigirCuenta = true)
        {
            if (exigirCuenta) cuentas.ExigirCuenta(() => Ejecutar(cambio, alTerminar));
            else Ejecutar(cambio, alTerminar);
        }

        void Ejecutar(Func<Plan, (ResultadoPlan resultado, Plan nuevo)> cambio, Action<ResultadoPlan> alTerminar)
        {
            if (uid == null || cuentas.Borrando) { alTerminar?.Invoke(ResultadoPlan.NoValido); return; }
            if (!leido) { esperando.Add((() => Ejecutar(cambio, alTerminar), alTerminar)); return; }
            var (resultado, nuevo) = cambio(Plan);
            if (resultado == ResultadoPlan.Hecho && !ReferenceEquals(nuevo, Plan))
            {
                Plan = nuevo;
                Cambiado?.Invoke();
                _ = Subir(sesion, nuevo);
            }
            alTerminar?.Invoke(resultado);
        }

        async Task Subir(int actual, Plan plan)
        {
            Resultado<bool> r;
            try { r = await puerto.Guardar(uid, plan); }
            catch (Exception) { r = Resultado<bool>.Fallo(ErroresServidor.Desconocido); }
            if (actual != sesion || r.Ok) return;
            registrar?.Invoke($"PriceMap: no se pudo guardar el plan ({r.Error}).");
            Fallo?.Invoke(r.Error);
        }

        public void Dispose()
        {
            cuentas.SesionCambiada -= Seguir;
            cuentas.TipoCambiado -= Seguir;
            if (cuentas.Plan == this) cuentas.Plan = null;
            escucha?.Dispose();
            escucha = null;
            sesion++;
        }
    }
}
