using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Aportes públicos en tiempo real (historia 4.10, parte 2; FR36): escucha los de la ficha abierta y, después, los de
    /// los lugares visibles más cercanos al centro de la pantalla, hasta <see cref="ParametrosNegocio.AportesEscuchasMaximo"/>.
    /// Los aportes solo viven en memoria: al salir un lugar de la lista se deja de escuchar y se olvidan. El lugar se rehace
    /// con ellos al leerlo (<see cref="ConAportes"/>); nada se guarda (AD-3). Un fallo deja el lugar con lo empaquetado.
    /// </summary>
    public sealed class ServicioAportesLugares
    {
        static readonly IReadOnlyList<AportePrecio> Ninguno = Array.Empty<AportePrecio>();

        readonly IAportesPublicos aportes;
        readonly ICatalogoConceptos catalogo;
        readonly ServicioDeclaraciones declaraciones;
        readonly ServicioOfertas ofertas;
        readonly ServicioLugares servicioLugares;
        readonly Func<string> nombreGasto, unidadGasto;
        readonly Func<DateTime> reloj;
        readonly Dictionary<string, Escucha> escuchas = new Dictionary<string, Escucha>(StringComparer.Ordinal);
        readonly List<string> deseados = new List<string>();
        readonly HashSet<string> enLista = new HashSet<string>(StringComparer.Ordinal);
        string fichaActual, preguntaActual;
        double siguienteLista = double.NegativeInfinity, ultimoTiempo;

        /// <summary>Han cambiado los aportes de ese lugar (llegan, cambian o se olvidan).</summary>
        public event Action<string> Cambiado;

        /// <param name="lugares">Si se da, su resumen (<see cref="ServicioLugares.Resumen"/>) usa el lugar con aportes.</param>
        /// <param name="catalogo">Conceptos sugeridos (historia 4.7) para las filas nuevas; sin él, no las hay.</param>
        /// <param name="nombreGasto">«Gasto por persona» (texto de la UI); sin él, el id del concepto.</param>
        /// <param name="unidadGasto">«persona»; sin él, vacía.</param>
        /// <param name="reloj">"Ahora" en UTC (AD-12) para la ventana de las filas nuevas; por defecto, el del sistema.</param>
        /// <param name="declaraciones">
        /// Historia 8.3: lo que declara el negocio. Se escucha en los mismos lugares que los aportes y se mezcla antes que ellos
        /// (con el mismo gancho de <see cref="ServicioLugares.UsarAportes"/>); sus cambios también salen por <see cref="Cambiado"/>.
        /// </param>
        /// <param name="ofertas">Historia 8.4: las ofertas del negocio, que se escuchan en los mismos lugares (sus cambios salen por <see cref="Cambiado"/>).</param>
        public ServicioAportesLugares(IAportesPublicos aportes, ServicioLugares lugares = null, ICatalogoConceptos catalogo = null,
            Func<string> nombreGasto = null, Func<string> unidadGasto = null, Func<DateTime> reloj = null,
            ServicioDeclaraciones declaraciones = null, ServicioOfertas ofertas = null)
        {
            this.declaraciones = declaraciones;
            this.ofertas = ofertas;
            if (ofertas != null) ofertas.Cambiado += id => Cambiado?.Invoke(id);
            servicioLugares = lugares;
            if (declaraciones != null) declaraciones.Cambiado += id => Cambiado?.Invoke(id);
            this.aportes = aportes ?? throw new ArgumentNullException(nameof(aportes));
            this.catalogo = catalogo;
            this.nombreGasto = nombreGasto ?? (() => TramoGasto.ConceptoGasto);
            this.unidadGasto = unidadGasto ?? (() => "");
            this.reloj = reloj ?? (() => DateTime.UtcNow);
            lugares?.UsarAportes(ConAportes);
        }

        /// <summary>
        /// Historia 7.2: los avisos del lugar de la ficha y de la pregunta, para marcar los precios en revisión. Lo enlaza
        /// <see cref="ServicioRevision"/> al crearse; null sin él (nada en revisión). <see cref="Parar"/> también lo para.
        /// </summary>
        public ServicioRevision Revisiones { get; set; }

        /// <summary>Lee los aportes del lugar una vez, del servidor (historia 7.3); sin conexión, un fallo.</summary>
        public System.Threading.Tasks.Task<Resultado<IReadOnlyList<AportePrecio>>> LeerDelServidor(string lugarId) =>
            aportes.LeerDelServidor(lugarId);

        /// <summary>Lugares escuchados ahora (también los que fallaron y esperan su reintento), en el orden de la lista.</summary>
        public IReadOnlyList<string> Escuchados => deseados;

        /// <summary>Aportes de ese lugar que hay ahora en memoria (vacío si no se escucha o aún no han llegado).</summary>
        public IReadOnlyList<AportePrecio> De(string lugarId) =>
            lugarId != null && escuchas.TryGetValue(lugarId, out var e) ? e.Aportes : Ninguno;

        /// <summary>El lugar rehecho con sus aportes (el mismo si no tiene ninguno). Nunca lanza con un lugar.</summary>
        public Lugar ConAportes(Lugar lugar) => lugar == null ? null : ConAportes(lugar, De(lugar.Id));

        /// <summary>Lo mismo con los aportes que se den (los que acaba de leer «Avísame si cambia», historia 7.3).</summary>
        public Lugar ConAportes(Lugar lugar, IReadOnlyList<AportePrecio> suyos)
        {
            if (lugar == null) return null;
            lugar = declaraciones?.ConDeclaraciones(lugar) ?? lugar; // lo declarado va antes que los aportes (8.3)
            if (suyos == null || suyos.Count == 0) return lugar;
            IReadOnlyList<ConceptoSugerido> sugeridos = null;
            try { sugeridos = catalogo?.Sugeridos(lugar.Tipo, lugar.Plantilla); }
            catch (Exception) { sugeridos = null; } // un catálogo roto no deja sin los demás precios
            return ReglaAportesLugar.Mezclar(lugar, suyos, sugeridos, nombreGasto(), unidadGasto(), reloj());
        }

        /// <summary>
        /// Rehace la lista de lugares escuchados: la ficha abierta (si la hay) y, después, los visibles en orden de cercanía
        /// al centro hasta el máximo. Con la misma ficha, como mucho una vez cada <see cref="ParametrosNegocio.AportesSegundosLista"/>
        /// (los visibles solo se piden entonces); al cambiar la ficha, al momento. Devuelve si la ha rehecho.
        /// </summary>
        /// <param name="tiempo">Segundos de un reloj que avanza (p. ej. desde que arrancó la app).</param>
        /// <param name="preguntaId">
        /// Lugar de la pregunta de llegada abierta (historia 4.10, parte 3): se escucha tras la ficha y antes de los
        /// visibles, aunque no se vea en el mapa; al cambiarlo, la lista se rehace al momento, como con la ficha.
        /// </param>
        public bool Actualizar(string fichaId, Func<IEnumerable<string>> visiblesPorCercania, double tiempo, string preguntaId = null,
            IEnumerable<string> extra = null)
        {
            ultimoTiempo = tiempo;
            if (string.Equals(fichaId, fichaActual, StringComparison.Ordinal)
                && string.Equals(preguntaId, preguntaActual, StringComparison.Ordinal) && tiempo < siguienteLista) return false;
            fichaActual = fichaId;
            preguntaActual = preguntaId;
            siguienteLista = tiempo + ParametrosNegocio.AportesSegundosLista;

            deseados.Clear();
            enLista.Clear();
            Anadir(fichaId);
            Anadir(preguntaId);
            // Lugares que se necesitan aunque no se vean (paradas del plan, 9.2)
            if (extra != null) foreach (var id in extra) Anadir(id);
            if (visiblesPorCercania != null)
                foreach (var id in visiblesPorCercania())
                {
                    if (deseados.Count >= ParametrosNegocio.AportesEscuchasMaximo) break;
                    Anadir(id);
                }

            // Los que salen: se deja de escuchar y se olvidan sus aportes
            List<string> salen = null;
            foreach (var id in escuchas.Keys) if (!enLista.Contains(id)) (salen ??= new List<string>()).Add(id);
            if (salen != null)
                foreach (var id in salen)
                {
                    var e = escuchas[id];
                    escuchas.Remove(id);
                    e.Parar();
                    if (e.Aportes.Count > 0) Cambiado?.Invoke(id);
                }

            // Los que entran, y los que fallaron si ya toca reintentarlo
            foreach (var id in deseados)
            {
                if (escuchas.TryGetValue(id, out var e) && !(e.Fallida && tiempo >= e.Reintento)) continue;
                Empezar(id);
            }
            // Los mismos lugares, también para lo declarado, salvo los públicos (parques…): nunca tienen declaraciones (8.3)
            if (declaraciones != null)
                declaraciones.Fijar(servicioLugares == null ? deseados : deseados.FindAll(id => servicioLugares.Buscar(id)?.Publico != true), tiempo);
            // Las ofertas, en los mismos lugares que lo declarado (8.4)
            if (ofertas != null)
                ofertas.Fijar(servicioLugares == null ? deseados : deseados.FindAll(id => servicioLugares.Buscar(id)?.Publico != true), tiempo);
            return true;
        }

        void Anadir(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || !enLista.Add(id)) return;
            deseados.Add(id);
        }

        void Empezar(string id)
        {
            var e = new Escucha();
            escuchas[id] = e;
            IDisposable registro = null;
            try
            {
                registro = aportes.Escuchar(id, r => AlCambiar(id, e, r));
            }
            catch (Exception) { AlCambiar(id, e, Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.Desconocido)); }
            // Un fallo inmediato pudo llegar antes de devolver: entonces ya está parada
            if (e.Parada) registro?.Dispose(); else e.Registro = registro;
        }

        void AlCambiar(string id, Escucha e, Resultado<IReadOnlyList<AportePrecio>> r)
        {
            if (e.Parada || !escuchas.TryGetValue(id, out var actual) || actual != e) return;
            bool teniaAportes = e.Aportes.Count > 0;
            if (r.Ok)
            {
                e.Aportes = r.Valor ?? Ninguno;
                if (teniaAportes || e.Aportes.Count > 0) Cambiado?.Invoke(id);
                return;
            }
            // Fallo: se ve lo empaquetado y se reintenta más tarde si el lugar sigue en la lista
            e.Parar();
            e.Fallida = true;
            e.Reintento = ultimoTiempo + ParametrosNegocio.AportesSegundosReintento;
            e.Aportes = Ninguno;
            if (teniaAportes) Cambiado?.Invoke(id);
        }

        /// <summary>Deja de escuchar todo y olvida los aportes (al cerrar la pantalla).</summary>
        public void Parar()
        {
            Revisiones?.Parar();
            declaraciones?.Parar();
            ofertas?.Parar();
            var ids = new List<string>(escuchas.Keys);
            foreach (var id in ids)
            {
                var e = escuchas[id];
                escuchas.Remove(id);
                e.Parar();
                if (e.Aportes.Count > 0) Cambiado?.Invoke(id);
            }
            deseados.Clear();
            enLista.Clear();
            fichaActual = preguntaActual = null;
            siguienteLista = double.NegativeInfinity;
        }

        sealed class Escucha
        {
            public IDisposable Registro;
            public IReadOnlyList<AportePrecio> Aportes = Ninguno;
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
