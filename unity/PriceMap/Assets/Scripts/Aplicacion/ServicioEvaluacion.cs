using System;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Consentimiento local y traducción de eventos; no depende de la identidad de la cuenta.</summary>
    public sealed class ServicioEvaluacion : IDisposable
    {
        public const string ClaveId = "evaluacion.id", ClaveConsentimiento = "evaluacion.consentimiento";
        readonly IPreferencias preferencias;
        readonly IRegistroEventos registro;
        readonly IRegistroEventos nulo = new RegistroNulo();
        readonly ServicioVisitas visitas;
        readonly ServicioAportes aportes;
        readonly ServicioProgreso progreso;
        readonly Func<string, Lugar> buscar;
        bool cerrado;
        public bool Participa => preferencias.Leer(ClaveConsentimiento) == "si";
        public event Action Cambiado;

        public ServicioEvaluacion(IPreferencias preferencias, IRegistroEventos registro,
            ServicioVisitas visitas = null, ServicioAportes aportes = null, ServicioProgreso progreso = null,
            Func<string, Lugar> buscar = null)
        {
            this.preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
            this.registro = registro ?? new RegistroNulo(); this.visitas = visitas; this.aportes = aportes;
            this.progreso = progreso; this.buscar = buscar;
            if (visitas != null) visitas.VisitaCreada += VisitaCreada;
            if (aportes != null)
            {
                aportes.PreguntaRespondida += Respondida; aportes.PreguntaAplazada += Aplazada;
                aportes.AporteCreado += AporteCreado;
            }
            if (progreso != null) progreso.Comprado += Comprado;
        }
        public void Elegir(bool participa)
        {
            if (cerrado) return;
            if (participa && !Guid.TryParse(preferencias.Leer(ClaveId), out _))
                preferencias.Guardar(ClaveId, Guid.NewGuid().ToString("D"));
            preferencias.Guardar(ClaveConsentimiento, participa ? "si" : "no");
            Cambiado?.Invoke();
        }
        void VisitaCreada(Visita visita) => DeLugar(NombreEventoEvaluacion.VisitaVerificada, visita.LugarId);
        void Respondida(Visita visita) => DeLugar(NombreEventoEvaluacion.PreguntaRespondida, visita.LugarId);
        void Aplazada(Visita visita) => DeLugar(NombreEventoEvaluacion.PreguntaAplazada, visita.LugarId);
        void DeLugar(NombreEventoEvaluacion nombre, string lugarId)
        {
            if (cerrado || !Participa) return;
            var lugar = buscar?.Invoke(lugarId);
            if (lugar != null) Enviar(new EventoEvaluacion(nombre, lugar.Plantilla));
        }
        void AporteCreado(Aporte aporte)
        {
            if (cerrado || !Participa) return;
            var lugar = buscar?.Invoke(aporte.LugarId);
            if (lugar == null) return;
            var frescura = aportes.FrescuraUltimoAporte;
            Enviar(new EventoEvaluacion(NombreEventoEvaluacion.AporteCreado, lugar.Plantilla, frescura, aporte.Tipo));
            if (aporte.Tipo == "confirmacion") Enviar(new EventoEvaluacion(NombreEventoEvaluacion.Confirmacion, lugar.Plantilla, frescura));
        }
        void Comprado(string id) => Enviar(new EventoEvaluacion(NombreEventoEvaluacion.CompraTienda, cosmeticoId: id));
        async void Enviar(EventoEvaluacion evento)
        {
            if (cerrado) return;
            var destino = Participa ? registro : nulo;
            var id = preferencias.Leer(ClaveId);
            if (Participa && !Guid.TryParse(id, out _)) return;
            // Una avería en la evaluación no interrumpe visitas, aportes ni compras. Sin reintento propio:
            // lo entregado a Firestore ya está en su cola, incluso si después se retira el consentimiento.
            try { await destino.Registrar(id, evento); } catch { }
        }
        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true;
            if (visitas != null) visitas.VisitaCreada -= VisitaCreada;
            if (aportes != null)
            {
                aportes.PreguntaRespondida -= Respondida; aportes.PreguntaAplazada -= Aplazada;
                aportes.AporteCreado -= AporteCreado;
            }
            if (progreso != null) progreso.Comprado -= Comprado;
        }
    }
}
