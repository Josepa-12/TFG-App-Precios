using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Precios en revisión (historia 7.2; FR35, AD-3): escucha los avisos públicos del lugar de la ficha abierta y del de la
    /// pregunta de llegada (no los de los marcadores visibles) y calcula con <see cref="ReglaRevision"/> qué está en revisión,
    /// al leer y sin guardar nada. Los avisos solo viven en memoria: al salir un lugar se deja de escuchar y se olvidan. Con un
    /// fallo (sin conexión y sin copia) no hay revisión y se reintenta pasado un tiempo.
    /// </summary>
    public sealed class ServicioRevision
    {
        static readonly IReadOnlyList<Aviso> Ninguno = Array.Empty<Aviso>();

        readonly IAvisosPublicos avisos;
        readonly Func<string, IReadOnlyList<AportePrecio>> aportes;
        readonly Func<DateTime> reloj;
        readonly Dictionary<string, Escucha> escuchas = new Dictionary<string, Escucha>(StringComparer.Ordinal);
        readonly List<string> deseados = new List<string>();
        string fichaActual, preguntaActual;
        double ultimoTiempo;

        /// <summary>Han cambiado los avisos de ese lugar (llegan, cambian o se olvidan).</summary>
        public event Action<string> Cambiado;

        /// <param name="aportesDe">Aportes públicos que ve la app de un lugar (<see cref="ServicioAportesLugares.De"/>); sin él, ninguno.</param>
        /// <param name="reloj">«Ahora» en UTC (AD-12); por defecto, el del sistema.</param>
        /// <param name="lugares">Si se da, se enlaza como <see cref="ServicioAportesLugares.Revisiones"/> y usa sus aportes.</param>
        public ServicioRevision(IAvisosPublicos avisos, ServicioAportesLugares lugares, Func<DateTime> reloj = null)
            : this(avisos, lugares == null ? null : (Func<string, IReadOnlyList<AportePrecio>>)lugares.De, reloj)
        {
            if (lugares != null) lugares.Revisiones = this;
        }

        public ServicioRevision(IAvisosPublicos avisos, Func<string, IReadOnlyList<AportePrecio>> aportesDe = null, Func<DateTime> reloj = null)
        {
            this.avisos = avisos ?? throw new ArgumentNullException(nameof(avisos));
            this.aportes = aportesDe;
            this.reloj = reloj ?? (() => DateTime.UtcNow);
        }

        /// <summary>Lugares escuchados ahora (también los que fallaron y esperan su reintento).</summary>
        public IReadOnlyList<string> Escuchados => deseados;

        /// <summary>Avisos de ese lugar que hay ahora en memoria (vacío si no se escucha o aún no han llegado).</summary>
        public IReadOnlyList<Aviso> AvisosDe(string lugarId) =>
            lugarId != null && escuchas.TryGetValue(lugarId, out var e) ? e.Avisos : Ninguno;

        /// <summary>Qué está en revisión en ese lugar ahora (nada si no se escucha o no hay avisos).</summary>
        public Revision De(string lugarId)
        {
            var suyos = AvisosDe(lugarId);
            if (suyos.Count == 0) return Revision.Ninguna;
            IReadOnlyList<AportePrecio> ap = null;
            try { ap = aportes?.Invoke(lugarId); }
            catch (Exception) { ap = null; }
            return ReglaRevision.Calcular(suyos, ap, reloj());
        }

        /// <summary>
        /// Rehace la lista de lugares escuchados: la ficha abierta y la pregunta abierta (null = ninguna). Se llama cada
        /// fotograma: sin cambios no hace nada salvo reintentar los fallos pasado su tiempo.
        /// </summary>
        /// <param name="tiempo">Segundos de un reloj que avanza.</param>
        public void Actualizar(string fichaId, string preguntaId, double tiempo)
        {
            ultimoTiempo = tiempo;
            bool igual = string.Equals(fichaId, fichaActual, StringComparison.Ordinal)
                && string.Equals(preguntaId, preguntaActual, StringComparison.Ordinal);
            if (igual && !HayQueReintentar(tiempo)) return;
            fichaActual = fichaId;
            preguntaActual = preguntaId;

            deseados.Clear();
            Anadir(fichaId);
            Anadir(preguntaId);

            List<string> salen = null;
            foreach (var id in escuchas.Keys) if (!deseados.Contains(id)) (salen ??= new List<string>()).Add(id);
            if (salen != null)
                foreach (var id in salen)
                {
                    var e = escuchas[id];
                    escuchas.Remove(id);
                    e.Parar();
                    if (e.Avisos.Count > 0) Cambiado?.Invoke(id);
                }

            foreach (var id in deseados)
            {
                if (escuchas.TryGetValue(id, out var e) && !(e.Fallida && tiempo >= e.Reintento)) continue;
                Empezar(id);
            }
        }

        bool HayQueReintentar(double tiempo)
        {
            foreach (var e in escuchas.Values) if (e.Fallida && tiempo >= e.Reintento) return true;
            return false;
        }

        void Anadir(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || deseados.Contains(id)) return;
            deseados.Add(id);
        }

        void Empezar(string id)
        {
            var e = new Escucha();
            escuchas[id] = e;
            IDisposable registro = null;
            try { registro = avisos.Escuchar(id, r => AlCambiar(id, e, r)); }
            catch (Exception) { AlCambiar(id, e, Resultado<IReadOnlyList<Aviso>>.Fallo(ErroresServidor.Desconocido)); }
            if (e.Parada) registro?.Dispose(); else e.Registro = registro;
        }

        void AlCambiar(string id, Escucha e, Resultado<IReadOnlyList<Aviso>> r)
        {
            if (e.Parada || !escuchas.TryGetValue(id, out var actual) || actual != e) return;
            bool teniaAvisos = e.Avisos.Count > 0;
            if (r.Ok)
            {
                e.Avisos = r.Valor ?? Ninguno;
                if (teniaAvisos || e.Avisos.Count > 0) Cambiado?.Invoke(id);
                return;
            }
            e.Parar();
            e.Fallida = true;
            e.Reintento = ultimoTiempo + ParametrosNegocio.AportesSegundosReintento;
            e.Avisos = Ninguno;
            if (teniaAvisos) Cambiado?.Invoke(id);
        }

        /// <summary>Deja de escuchar todo y olvida los avisos (al cerrar la pantalla).</summary>
        public void Parar()
        {
            var ids = new List<string>(escuchas.Keys);
            foreach (var id in ids)
            {
                var e = escuchas[id];
                escuchas.Remove(id);
                e.Parar();
                if (e.Avisos.Count > 0) Cambiado?.Invoke(id);
            }
            deseados.Clear();
            fichaActual = preguntaActual = null;
        }

        sealed class Escucha
        {
            public IDisposable Registro;
            public IReadOnlyList<Aviso> Avisos = Ninguno;
            public bool Parada, Fallida;
            public double Reintento;

            public void Parar()
            {
                if (Parada) return;
                Parada = true;
                try { Registro?.Dispose(); } catch (Exception) { }
                Registro = null;
            }
        }
    }
}
