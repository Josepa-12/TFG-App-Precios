using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PriceMap.Dominio
{
    /// <summary>Estado de un precio en el panel del negocio (historia 8.5). «En revisión» manda sobre el origen.</summary>
    public enum EstadoPrecioPanel { Declarado, Clientes, Web, EnRevision, SinPrecio }

    /// <summary>Un concepto del panel: el precio que se muestra (el de la ficha), su estado y los puntos de revisión.</summary>
    public sealed class FilaPrecioPanel
    {
        public string ConceptoId { get; }
        public string Nombre { get; }
        public string Unidad { get; }
        public PrecioMostrado Precio { get; }
        public EstadoPrecioPanel Estado { get; }
        /// <summary>Puntos que lo tienen en revisión (0 si no lo está).</summary>
        public double Puntos { get; }

        public FilaPrecioPanel(string conceptoId, string nombre, string unidad, PrecioMostrado precio, EstadoPrecioPanel estado, double puntos)
        {
            ConceptoId = conceptoId; Nombre = nombre ?? ""; Unidad = unidad ?? ""; Precio = precio; Estado = estado; Puntos = puntos;
        }
    }

    /// <summary>Un aviso recibido, sin autor: motivo y cuándo.</summary>
    public sealed class AvisoPanel
    {
        public TipoAviso Tipo { get; }
        public DateTime Creado { get; }
        public AvisoPanel(TipoAviso tipo, DateTime creado) { Tipo = tipo; Creado = creado; }
    }

    /// <summary>Los avisos de un mismo concepto (o de todo el negocio, o de una oferta), el más reciente primero.</summary>
    public sealed class GrupoAvisosPanel
    {
        public string ConceptoId { get; }
        /// <summary>Nombre del concepto; null si es del negocio entero o de una oferta (la pantalla pone su texto).</summary>
        public string Nombre { get; }
        public bool EsDelNegocio { get; }
        public bool EsDeOferta { get; }
        public IReadOnlyList<AvisoPanel> Avisos { get; }

        public GrupoAvisosPanel(string conceptoId, string nombre, bool esDelNegocio, bool esDeOferta, IReadOnlyList<AvisoPanel> avisos)
        {
            ConceptoId = conceptoId; Nombre = nombre; EsDelNegocio = esDelNegocio; EsDeOferta = esDeOferta; Avisos = avisos;
        }
    }

    /// <summary>Cuánto hace de algo (hoy, ayer, días o meses).</summary>
    public enum UnidadAntiguedad { Hoy, Ayer, Dias, Meses }

    /// <summary>Reglas puras del panel del negocio (historia 8.5; FR47, AD-3): todo se calcula al leer y nada se guarda.</summary>
    public static class ReglaPanelNegocio
    {
        /// <summary>
        /// Los conceptos del lugar con su precio mostrado (como en la ficha) y su estado. <paramref name="lugar"/> ya lleva lo
        /// declarado y lo que dicen los clientes. Los puntos salen de <see cref="ReglaRevision.Puntos"/>.
        /// </summary>
        public static IReadOnlyList<FilaPrecioPanel> Precios(Lugar lugar, Revision revision, IReadOnlyDictionary<string, double> puntos, DateTime ahora)
        {
            var filas = new List<FilaPrecioPanel>();
            if (lugar == null) return filas;
            revision ??= Revision.Ninguna;
            puntos ??= new Dictionary<string, double>();
            puntos.TryGetValue(Aviso.TodoElNegocio, out var cierre);
            foreach (var c in lugar.Conceptos)
            {
                if (c == null) continue;
                var precio = CalculadoraPrecio.Calcular(c.Fuentes, ahora);
                bool hay = precio.TienePrecio || precio.EsConsultar;
                double propios = 0; puntos.TryGetValue(c.Id, out propios);
                bool enRevision = hay && revision.EnRevision(c.Id);
                if (enRevision) precio = precio.ConRevision(true, revision.PosibleCierre);
                EstadoPrecioPanel estado = !hay ? EstadoPrecioPanel.SinPrecio
                    : enRevision ? EstadoPrecioPanel.EnRevision
                    : precio.Origen.Tipo == TipoOrigen.Declarado ? EstadoPrecioPanel.Declarado
                    : precio.Origen.Tipo == TipoOrigen.Clientes ? EstadoPrecioPanel.Clientes
                    : precio.Origen.Tipo == TipoOrigen.Web ? EstadoPrecioPanel.Web : EstadoPrecioPanel.SinPrecio;
                filas.Add(new FilaPrecioPanel(c.Id, c.Nombre, c.Unidad, precio, estado,
                    enRevision ? Math.Max(propios, revision.PosibleCierre ? cierre : 0) : 0));
            }
            return filas;
        }

        /// <summary>
        /// Los avisos de los últimos <see cref="ParametrosNegocio.RevisionMeses"/> meses agrupados por concepto (la variante
        /// cuenta en su concepto), sin autor: el grupo con el aviso más reciente primero y, dentro, el más reciente primero.
        /// </summary>
        /// <param name="nombreConcepto">Nombre de un concepto por su id; null si no se conoce (se usa el id).</param>
        public static IReadOnlyList<GrupoAvisosPanel> Avisos(IEnumerable<Aviso> avisos, Func<string, string> nombreConcepto, DateTime ahora)
        {
            var grupos = new List<GrupoAvisosPanel>();
            if (avisos == null) return grupos;
            var ahoraUtc = ahora.Kind == DateTimeKind.Local ? ahora.ToUniversalTime() : ahora;
            var limite = ahoraUtc.AddMonths(-ParametrosNegocio.RevisionMeses);
            var porClave = new Dictionary<string, List<AvisoPanel>>(StringComparer.Ordinal);
            var orden = new List<string>();
            foreach (var a in avisos)
            {
                if (a == null) continue;
                var t = a.Creado > ahoraUtc ? ahoraUtc : a.Creado;
                if (t < limite) continue;
                string clave = a.ConceptoId == null || a.EsDelNegocio ? Aviso.TodoElNegocio : a.ConceptoId.Split('@')[0];
                if (!porClave.TryGetValue(clave, out var lista)) { lista = new List<AvisoPanel>(); porClave[clave] = lista; orden.Add(clave); }
                lista.Add(new AvisoPanel(a.Tipo, t));
            }
            foreach (var clave in orden)
            {
                var lista = porClave[clave].OrderByDescending(x => x.Creado).ToList();
                bool negocio = clave == Aviso.TodoElNegocio;
                bool oferta = clave.StartsWith("oferta-", StringComparison.Ordinal);
                string nombre = negocio || oferta ? null : (nombreConcepto?.Invoke(clave) is string n && n.Length > 0 ? n : clave);
                grupos.Add(new GrupoAvisosPanel(clave, nombre, negocio, oferta, lista));
            }
            return grupos.OrderByDescending(g => g.Avisos[0].Creado).ThenBy(g => g.ConceptoId, StringComparer.Ordinal).ToList();
        }

        /// <summary>Cuánto hace de <paramref name="creado"/>: hoy, ayer, días (hasta 29) o meses (30 días cada uno). Fechas futuras cuentan como hoy.</summary>
        public static (UnidadAntiguedad unidad, int n) Antiguedad(DateTime creado, DateTime ahora)
        {
            var c = creado.Kind == DateTimeKind.Local ? creado : creado.ToLocalTime();
            var a = ahora.Kind == DateTimeKind.Local ? ahora : ahora.ToLocalTime();
            int dias = (int)(a.Date - c.Date).TotalDays;
            if (dias <= 0) return (UnidadAntiguedad.Hoy, 0);
            if (dias == 1) return (UnidadAntiguedad.Ayer, 1);
            if (dias < 30) return (UnidadAntiguedad.Dias, dias);
            return (UnidadAntiguedad.Meses, dias / 30);
        }

        /// <summary>«3» o «3,5»: puntos con un decimal como mucho (coma, como el resto de la app).</summary>
        public static string TextoPuntos(double puntos) =>
            Math.Round(puntos, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
