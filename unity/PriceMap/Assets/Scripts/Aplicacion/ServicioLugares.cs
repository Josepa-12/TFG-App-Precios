using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Lugares de Sanlúcar que puede tener la app y el resumen de su precio. El resumen se calcula
    /// cada vez que se pide (AD-3): nada de lo calculado se guarda.
    /// </summary>
    public class ServicioLugares
    {
        static readonly IReadOnlyList<Lugar> Ninguno = Array.Empty<Lugar>();

        readonly IRepositorioLugares repositorio;
        readonly Dictionary<string, Lugar> porId = new Dictionary<string, Lugar>();

        /// <summary>Lugares cargados; vacío antes de Cargar() o si la carga falló.</summary>
        public IReadOnlyList<Lugar> Lugares { get; private set; } = Ninguno;

        public ServicioLugares(IRepositorioLugares repositorio)
        {
            this.repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        }

        readonly List<Lugar> baseLista = new List<Lugar>();
        readonly List<Lugar> altas = new List<Lugar>();
        readonly List<Lugar> altasVistas = new List<Lugar>();

        /// <summary>Los locales dados de alta por sus dueños (historia 8.2) que se suman a los empaquetados (sin los de id repetido).</summary>
        public IReadOnlyList<Lugar> Altas => altasVistas;

        /// <summary>Avisa cuando cambian los locales dados de alta (los marcadores se rehacen).</summary>
        public event Action AltasCambiadas;

        /// <summary>Lee los lugares del repositorio. Si falla, la lista queda vacía y se devuelve el error.</summary>
        public Resultado<IReadOnlyList<Lugar>> Cargar()
        {
            var r = repositorio.Cargar();
            baseLista.Clear();
            if (!r.Ok || r.Valor == null)
            {
                Reconstruir();
                return Resultado<IReadOnlyList<Lugar>>.Fallo(string.IsNullOrEmpty(r.Error) ? "El repositorio no devolvió lugares." : r.Error, Ninguno);
            }
            foreach (var l in r.Valor) if (l != null) baseLista.Add(l);
            Reconstruir();
            return Resultado<IReadOnlyList<Lugar>>.Exito(Lugares);
        }

        /// <summary>
        /// Historia 8.2: sustituye los locales dados de alta que se suman a los empaquetados (los de los datos ganan si un id
        /// se repite). Avisa con <see cref="AltasCambiadas"/> si cambia alguno.
        /// </summary>
        public void PonerAltas(IEnumerable<Lugar> nuevos)
        {
            var lista = new List<Lugar>();
            if (nuevos != null) foreach (var l in nuevos) if (l != null) lista.Add(l);
            bool igual = lista.Count == altas.Count;
            for (int i = 0; igual && i < lista.Count; i++) igual = ReferenceEquals(lista[i], altas[i]) || Igual(lista[i], altas[i]);
            if (igual) return;
            altas.Clear(); altas.AddRange(lista);
            Reconstruir();
            AltasCambiadas?.Invoke();
        }

        readonly Dictionary<string, EstadoSitio> estadosSitios = new Dictionary<string, EstadoSitio>();
        public bool SinConfirmar(string id) => id != null && estadosSitios.TryGetValue(id, out var estado) && estado == EstadoSitio.SinConfirmar;
        public void PonerSitios(IEnumerable<Sitio> sitios)
        {
            var anteriores = new Dictionary<string, EstadoSitio>(estadosSitios);
            estadosSitios.Clear();
            var visibles = new List<Lugar>();
            if (sitios != null) foreach (var s in sitios) {
                estadosSitios[s.Lugar.Id] = s.Estado;
                if (s.Estado != EstadoSitio.Oculto) visibles.Add(s.Lugar);
            }
            bool mismaLista = visibles.Count == altas.Count && visibles.Select((l, i) => Igual(l, altas[i])).All(igual => igual);
            bool cambiaEstado = anteriores.Count != estadosSitios.Count || anteriores.Any(p => !estadosSitios.TryGetValue(p.Key, out var e) || p.Value != e);
            PonerAltas(visibles);
            if (mismaLista && cambiaEstado) AltasCambiadas?.Invoke();
        }

        static bool Igual(Lugar a, Lugar b) => a.Id == b.Id && a.Nombre == b.Nombre && a.Tipo == b.Tipo && a.Plantilla == b.Plantilla
            && a.Posicion == b.Posicion && a.Direccion == b.Direccion;

        void Reconstruir()
        {
            // Lugares y Buscar ven lo mismo: sin nulos y con la primera aparición de cada id (primero los empaquetados)
            porId.Clear();
            var filtrados = new List<Lugar>(baseLista.Count + altas.Count);
            foreach (var l in baseLista) if (!porId.ContainsKey(l.Id)) { porId.Add(l.Id, l); filtrados.Add(l); }
            altasVistas.Clear();
            foreach (var l in altas) if (!porId.ContainsKey(l.Id)) { porId.Add(l.Id, l); filtrados.Add(l); altasVistas.Add(l); }
            Lugares = filtrados.Count == 0 ? Ninguno : filtrados.AsReadOnly();
        }

        /// <summary>El lugar con ese id (tal como se cargó, sin aportes), o null si no existe.</summary>
        public Lugar Buscar(string id) => id != null && porId.TryGetValue(id, out var l) ? l : null;

        Func<Lugar, Lugar> conAportes;

        /// <summary>
        /// Historia 4.10, parte 2: desde ahora el resumen se calcula con el lugar rehecho con los aportes de sus clientes
        /// (<see cref="ServicioAportesLugares.ConAportes"/>). Null: con el lugar tal como se cargó.
        /// </summary>
        public void UsarAportes(Func<Lugar, Lugar> conAportes) => this.conAportes = conAportes;

        /// <summary>El lugar con ese id y los aportes que haya ahora en memoria, o null si no existe.</summary>
        public Lugar BuscarConAportes(string id)
        {
            var lugar = Buscar(id);
            return lugar == null || conAportes == null ? lugar : conAportes(lugar) ?? lugar;
        }

        /// <summary>Si el lugar tiene precio y el que se anuncia, calculado en este momento.</summary>
        public Resultado<ResumenLugar> Resumen(string id, DateTime ahora)
        {
            var lugar = BuscarConAportes(id);
            if (lugar == null) return Resultado<ResumenLugar>.Fallo($"No hay ningún lugar con id '{id}'.", ResumenLugar.SinPrecio);
            return Resultado<ResumenLugar>.Exito(ReglaResumen.Resumir(lugar, ahora));
        }
    }
}
