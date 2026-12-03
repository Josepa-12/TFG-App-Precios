using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Un local de la cuenta en el selector del panel: su nombre y si está verificado (null: aún no se sabe).</summary>
    public sealed class LocalPanel
    {
        public string Id { get; }
        public string Nombre { get; }
        public EstadoPropiedad? Estado { get; }
        public LocalPanel(string id, string nombre, EstadoPropiedad? estado) { Id = id; Nombre = nombre; Estado = estado; }
    }

    /// <summary>Una oferta del panel: vigente, o caducada (llegó a su fin) o retirada por los avisos de los clientes.</summary>
    public sealed class OfertaPanel
    {
        public Oferta Oferta { get; }
        public bool Vigente { get; }
        /// <summary>Ya llegó a su fin (si no y no es vigente, la quitaron los avisos).</summary>
        public bool Caducada { get; }
        public OfertaPanel(Oferta oferta, bool vigente, bool caducada) { Oferta = oferta; Vigente = vigente; Caducada = caducada; }
    }

    /// <summary>
    /// «Mi negocio» (historia 8.5; FR47, UX-DR16): lo que el dueño ve de sus locales, solo leyendo de los servicios (AD-15):
    /// el selector de locales con su estado, y de cada uno sus precios con el estado de cada concepto (Dominio), los avisos de
    /// los últimos seis meses sin autor y sus ofertas. Todo se calcula al pedirlo (AD-3). Avisa con <see cref="Cambiado"/> cuando
    /// algo de lo que lee cambia. Lo crea y lo suelta la pantalla; los avisos de un lugar solo llegan si alguien lo escucha
    /// (<see cref="ServicioRevision"/> escucha el del panel abierto).
    /// </summary>
    public sealed class ServicioPanelNegocio : IDisposable
    {
        public const string ClavePreferencia = "negocio.panel.ultimo";

        readonly ServicioCuentas cuentas;
        readonly ServicioLugares lugares;
        readonly ServicioAportesLugares aportes;
        readonly Func<DateTime> reloj;
        readonly Dictionary<string, EstadoPropiedad> estados = new Dictionary<string, EstadoPropiedad>(StringComparer.Ordinal);
        readonly HashSet<string> fallidos = new HashSet<string>(StringComparer.Ordinal);
        readonly string uid;
        readonly int esperaLocalesMs;
        ServicioRevision revisiones;
        bool cerrado;
        int lectura;

        /// <summary>Algo que se lee ha cambiado (locales, estados, precios, avisos u ofertas).</summary>
        public event Action Cambiado;

        /// <summary>El local que se ve; null sin ninguno.</summary>
        public string Elegido { get; private set; }

        /// <summary>Se están leyendo los estados de los locales (primera vez o al reintentar).</summary>
        public bool Leyendo { get; private set; }

        /// <summary>Ya se leyó la lista de locales y su estado al menos una vez (antes, «cargando» y no «sin local»).</summary>
        public bool Leido { get; private set; }

        /// <summary>No llegó la lista de locales (sin conexión y sin copia): se enseña el aviso con «Reintentar».</summary>
        public bool FalloLocales { get; private set; }

        /// <summary>Segundos que se espera la lista de locales antes de darla por fallida.</summary>
        public const int EsperaLocalesSegundos = 8;

        public ServicioPanelNegocio(ServicioCuentas cuentas, ServicioLugares lugares, ServicioAportesLugares aportes = null, Func<DateTime> reloj = null, int? esperaLocalesMs = null)
        {
            this.esperaLocalesMs = esperaLocalesMs ?? EsperaLocalesSegundos * 1000;
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.lugares = lugares;
            this.aportes = aportes;
            this.reloj = reloj ?? (() => DateTime.UtcNow);
            uid = cuentas.Usuario?.Uid;
            if (cuentas.Negocio != null) cuentas.Negocio.Cambiado += AlCambiarLocales;
            if (aportes != null) aportes.Cambiado += AlCambiarLugar;
            EnlazarRevisiones();
            if (cuentas.Declaraciones != null) { cuentas.Declaraciones.Cambiado += AlCambiarLugar; cuentas.Declaraciones.EstadoCambiado += AlCambiarLugar; }
            if (cuentas.Ofertas != null) { cuentas.Ofertas.Cambiado += AlCambiarLugar; cuentas.Ofertas.EstadoCambiado += AlCambiarLugar; }
            ElegirPorDefecto();
        }

        /// <summary>«Ahora» en UTC (el del reloj del servicio).</summary>
        public DateTime Ahora => reloj();

        /// <summary>La cuenta tiene sesión de negocio y se puede leer.</summary>
        public bool Disponible => !cerrado && cuentas.Usuario != null && cuentas.Usuario.Uid == uid && cuentas.Tipo == TipoCuenta.Negocio
            && cuentas.Negocio != null && !cuentas.Borrando;

        /// <summary>Los locales de la cuenta, con su estado si ya se leyó (null mientras tanto o si falló).</summary>
        public IReadOnlyList<LocalPanel> Locales =>
            (cuentas.Negocio?.Locales ?? (IReadOnlyList<string>)Array.Empty<string>())
                .Select(id => new LocalPanel(id, Nombre(id), estados.TryGetValue(id, out var e) ? e : (EstadoPropiedad?)null)).ToList();

        /// <summary>Ese local no se pudo leer (sin conexión): se enseña el aviso con «Reintentar».</summary>
        public bool Fallo(string id) => id != null && fallidos.Contains(id);

        public string Nombre(string id) => lugares?.Buscar(id)?.Nombre is string n && n.Length > 0 ? n : id;

        /// <summary>El lugar con lo declarado y lo que dicen los clientes; null si no se conoce.</summary>
        public Lugar LugarDe(string id) => lugares?.BuscarConAportes(id) ?? lugares?.Buscar(id);

        public EstadoPropiedad? Estado(string id) => id != null && estados.TryGetValue(id, out var e) ? e : (EstadoPropiedad?)null;

        /// <summary>Lee de una vez el estado de todos los locales (al abrir, al cambiar la lista y al reintentar).</summary>
        public async Task Leer()
        {
            var negocio = cuentas.Negocio;
            if (cerrado || negocio == null) return;
            int mia = ++lectura;
            Leyendo = true; FalloLocales = false; Cambiado?.Invoke();
            // La lista de locales llega del servidor o de la copia del móvil: sin ella no se sabe si «no hay local»
            var primera = negocio.EsperarLectura();
            var primero = await Task.WhenAny(primera, Task.Delay(esperaLocalesMs));
            if (cerrado || mia != lectura) return;
            bool llego = false;
            if (primero == primera)
            {
                try { llego = (await primera).Ok; } catch (Exception) { llego = false; }
            }
            if (!llego)
            {
                Leyendo = false; FalloLocales = true; Cambiado?.Invoke();
                return;
            }
            var ids = negocio.Locales.ToList();
            var tareas = ids.Select(async id =>
            {
                Resultado<Propiedad> r;
                try { r = await negocio.De(id); }
                catch { r = Resultado<Propiedad>.Fallo(ErroresServidor.Desconocido); }
                return (id, r);
            }).ToList();
            var todos = await Task.WhenAll(tareas);
            if (cerrado || mia != lectura) return;
            foreach (var (id, r) in todos)
            {
                if (r.Ok && r.Valor != null) { estados[id] = r.Valor.Estado; fallidos.Remove(id); }
                else if (r.Ok) { estados.Remove(id); fallidos.Remove(id); }
                else { estados.Remove(id); fallidos.Add(id); }
            }
            Leyendo = false; Leido = true;
            ElegirPorDefecto();
            Cambiado?.Invoke();
        }

        /// <summary>Elige el local que se ve y lo recuerda para la próxima vez.</summary>
        public void Elegir(string id)
        {
            if (id == null || id == Elegido || !(cuentas.Negocio?.Locales.Contains(id) ?? false)) return;
            Elegido = id;
            try { cuentas.Preferencias?.Guardar(ClavePreferencia, uid + "|" + id); } catch (Exception) { }
            Cambiado?.Invoke();
        }

        void ElegirPorDefecto()
        {
            var ids = cuentas.Negocio?.Locales ?? (IReadOnlyList<string>)Array.Empty<string>();
            if (Elegido != null && ids.Contains(Elegido)) return;
            string guardado = null;
            try { guardado = cuentas.Preferencias?.Leer(ClavePreferencia); } catch (Exception) { }
            string recordado = uid != null && guardado != null && guardado.StartsWith(uid + "|", StringComparison.Ordinal) ? guardado.Substring(uid.Length + 1) : null;
            Elegido = recordado != null && ids.Contains(recordado) ? recordado : ids.Count > 0 ? ids[0] : null;
        }

        // ---- Lo que se ve de un local ----

        /// <summary>Los conceptos del local con su precio mostrado, su estado y sus puntos de revisión.</summary>
        public IReadOnlyList<FilaPrecioPanel> Precios(string id)
        {
            var lugar = LugarDe(id);
            if (lugar == null) return Array.Empty<FilaPrecioPanel>();
            var avisos = revisiones?.AvisosDe(id) ?? (IReadOnlyList<Aviso>)Array.Empty<Aviso>();
            var suyos = aportes?.De(id);
            var ahora = reloj();
            var revision = ReglaRevision.Calcular(avisos, suyos, ahora);
            return ReglaPanelNegocio.Precios(lugar, revision, ReglaRevision.Puntos(avisos, suyos, ahora), ahora);
        }

        /// <summary>Los avisos de los últimos seis meses agrupados por concepto, sin autor.</summary>
        public IReadOnlyList<GrupoAvisosPanel> Avisos(string id)
        {
            var lugar = LugarDe(id);
            string NombreConcepto(string concepto) => lugar?.Conceptos.FirstOrDefault(c => c.Id == concepto)?.Nombre;
            return ReglaPanelNegocio.Avisos(revisiones?.AvisosDe(id), NombreConcepto, reloj());
        }

        /// <summary>Cuántos avisos hay (el número de la pestaña).</summary>
        public int NumeroAvisos(string id) => Avisos(id).Sum(g => g.Avisos.Count);

        /// <summary>Las ofertas del local, las vigentes primero y después las caducadas.</summary>
        public IReadOnlyList<OfertaPanel> Ofertas(string id)
        {
            var s = cuentas.Ofertas;
            if (s == null) return Array.Empty<OfertaPanel>();
            var ahora = reloj().ToUniversalTime();
            // Fuera de «Cargada» no se sabe qué avisos hay: solo cuenta la fecha, sin marcar nada como retirado
            bool cargada = s.Estado(id) == EstadoLectura.Cargada;
            var vigentes = new HashSet<string>(
                cargada ? s.Vigentes(id).Select(o => o.Id) : s.Todas(id).Where(o => ahora < o.Fin).Select(o => o.Id), StringComparer.Ordinal);
            var todas = s.Todas(id).Select(o => new OfertaPanel(o, vigentes.Contains(o.Id), !(ahora < o.Fin))).ToList();
            return todas.Where(o => o.Vigente).Concat(todas.Where(o => !o.Vigente)).ToList();
        }

        /// <summary>Cuántas ofertas vigentes hay (el número de la pestaña).</summary>
        public int NumeroOfertas(string id) => cuentas.Ofertas?.Vigentes(id).Count ?? 0;

        public EstadoLectura LecturaPrecios(string id) => cuentas.Declaraciones?.Estado(id) ?? EstadoLectura.Cargada;
        public EstadoLectura LecturaOfertas(string id) => cuentas.Ofertas?.Estado(id) ?? EstadoLectura.Cargada;

        public void ReintentarPrecios(string id) => cuentas.Declaraciones?.Reintentar(id);
        public void ReintentarOfertas(string id) => cuentas.Ofertas?.Reintentar(id);

        // ---- Escuchas ----

        void EnlazarRevisiones()
        {
            var actual = aportes?.Revisiones;
            if (ReferenceEquals(actual, revisiones)) return;
            if (revisiones != null) revisiones.Cambiado -= AlCambiarLugar;
            revisiones = actual;
            if (actual != null) actual.Cambiado += AlCambiarLugar;
        }

        void AlCambiarLocales()
        {
            if (cerrado) return;
            ElegirPorDefecto();
            Cambiado?.Invoke();
            _ = Leer();
        }

        void AlCambiarLugar(string lugarId)
        {
            if (cerrado) return;
            EnlazarRevisiones();
            if (lugarId == null || cuentas.Negocio?.Locales.Contains(lugarId) == true) Cambiado?.Invoke();
        }

        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true; lectura++;
            if (cuentas.Negocio != null) cuentas.Negocio.Cambiado -= AlCambiarLocales;
            if (aportes != null) aportes.Cambiado -= AlCambiarLugar;
            if (revisiones != null) revisiones.Cambiado -= AlCambiarLugar;
            if (cuentas.Declaraciones != null) { cuentas.Declaraciones.Cambiado -= AlCambiarLugar; cuentas.Declaraciones.EstadoCambiado -= AlCambiarLugar; }
            if (cuentas.Ofertas != null) { cuentas.Ofertas.Cambiado -= AlCambiarLugar; cuentas.Ofertas.EstadoCambiado -= AlCambiarLugar; }
        }
    }
}
