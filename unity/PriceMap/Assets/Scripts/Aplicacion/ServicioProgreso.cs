using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Monedas, XP, nivel y aportes (reputación, historia 5.4) del cliente con sesión (historia 4.11; FR48, FR49), leídos de «usuarios/&lt;uid&gt;». Es el saldo
    /// del servidor: una foto con escrituras del móvil aún por enviar (un lote en la cola) no cuenta hasta que se confirma.
    /// Sin sesión o con una cuenta de negocio, todo a 0 y sin escucha.
    /// Historia 5.1: también lo comprado («compras», mapa id → hora del servidor) y lo equipado («equipados», tipo → id);
    /// compra (resta el precio y añade el cosmético en una sola escritura) y equipa. Lo que se compra o equipa se ve al
    /// momento (encima de lo del servidor) y se deshace si el servidor lo rechaza.
    /// </summary>
    public sealed class ServicioProgreso : IDisposable
    {
        readonly ServicioCuentas cuentas;
        readonly IAlmacen almacen;
        IDisposable escucha;
        string escuchado, uidSesion;
        int turno, sesion, numeroEquipar;
        bool cerrado, vistoServidor;

        // Lo último del servidor
        long monedasServidor, xpServidor, aportesServidor;
        readonly HashSet<string> comprasServidor = new HashSet<string>();
        readonly Dictionary<TipoCosmetico, string> equipadosServidor = new Dictionary<TipoCosmetico, string>();
        // Lo del móvil que el servidor aún no ha visto (confirmado: ya respondió bien; se quita con la siguiente foto)
        readonly Dictionary<string, (int precio, bool confirmado)> comprasPendientes = new Dictionary<string, (int, bool)>();
        readonly Dictionary<TipoCosmetico, (string id, int numero, bool confirmado)> equiposPendientes =
            new Dictionary<TipoCosmetico, (string, int, bool)>();
        string publicado = "";

        public long Monedas { get; private set; }
        public long Xp { get; private set; }
        public Nivel Nivel => Nivel.De(Xp);
        /// <summary>
        /// Aportes de precio del cliente (historia 5.4): el contador «aportes» de «usuarios/&lt;uid&gt;», que sube de uno en
        /// uno en el lote de cada aporte (las valoraciones no cuentan). Como el saldo, es lo que dice el servidor.
        /// </summary>
        public long Aportes { get; private set; }
        /// <summary>Nueva, Fiable o Experta según los aportes; nunca baja.</summary>
        public Reputacion Reputacion => ReglaReputacion.De(Aportes);
        /// <summary>XP dentro del nivel (de <see cref="ParametrosNegocio.XpPorNivel"/>).</summary>
        public int Progreso => Nivel.Progreso;
        /// <summary>Ids de lo comprado (sin las clásicas, que son de todos), con lo que está por confirmar.</summary>
        public IReadOnlyCollection<string> Compras { get; private set; } = Array.Empty<string>();
        /// <summary>Lo equipado de cada tipo (siempre los dos; por defecto, la clásica).</summary>
        public IReadOnlyDictionary<TipoCosmetico, string> Equipados { get; private set; } = Clasicas();
        /// <summary>Han cambiado las monedas, la XP, lo comprado o lo equipado.</summary>
        public event Action Cambiado;
        /// <summary>El servidor ha confirmado la compra de ese cosmético (para la evaluación, historia 6.2).</summary>
        public event Action<string> Comprado;
        /// <summary>El servidor ha rechazado la compra de ese cosmético: saldo y estado ya han vuelto.</summary>
        public event Action<string> CompraRechazada;

        public ServicioProgreso(ServicioCuentas cuentas, IAlmacen almacen = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.almacen = almacen ?? cuentas.Almacen;
            cuentas.Progreso = this;
            cuentas.SesionCambiada += Seguir;
            cuentas.TipoCambiado += Seguir;
            Seguir();
        }

        /// <summary>Estado del cosmético en la tienda (Equipado, Equipar, Comprar o Faltan N); null si no está en el catálogo.</summary>
        public EstadoCosmetico? Estado(string id)
        {
            var c = CatalogoCosmeticos.De(id);
            if (c == null) return null;
            return ReglaTienda.Estado(c, Monedas, Compras.ToArray(), Equipados);
        }

        /// <summary>
        /// Compra el cosmético: resta su precio y lo añade a «compras» en una sola escritura. No escribe nada (false) sin
        /// sesión de cliente, si no está en el catálogo, si es gratis o ya es suyo, o si no le alcanzan las monedas.
        /// </summary>
        public bool Comprar(string id)
        {
            var c = CatalogoCosmeticos.De(id);
            if (!PuedeEscribir() || c == null || c.Gratis) return false;
            if (ReglaTienda.EsSuyo(c, Compras.ToArray()) || Monedas < c.Precio) return false;
            var campos = new Dictionary<string, object>
            {
                ["monedas"] = new Incremento(-c.Precio),
                ["compras"] = new Dictionary<string, object> { [c.Id] = HoraServidor.Ahora },
            };
            comprasPendientes[c.Id] = (c.Precio, false);
            Publicar();
            Esperar(Escribir(campos), sesion, ok => AlComprar(c.Id, ok));
            return true;
        }

        /// <summary>
        /// Equipa el cosmético (gratis o comprado). No escribe nada (false) sin sesión de cliente, si no está en el catálogo,
        /// si no es suyo o si ya lo lleva puesto.
        /// </summary>
        public bool Equipar(string id)
        {
            var c = CatalogoCosmeticos.De(id);
            if (!PuedeEscribir() || c == null || !ReglaTienda.EsSuyo(c, Compras.ToArray())) return false;
            if (Equipados[c.Tipo] == c.Id) return false;
            var campos = new Dictionary<string, object>
            {
                ["equipados"] = new Dictionary<string, object> { [CatalogoCosmeticos.Clave(c.Tipo)] = c.Id },
            };
            int numero = ++numeroEquipar;
            equiposPendientes[c.Tipo] = (c.Id, numero, false);
            Publicar();
            Esperar(Escribir(campos), sesion, ok => AlEquipar(c.Tipo, c.Id, numero, ok));
            return true;
        }

        bool PuedeEscribir() => !cerrado && uidSesion != null && cuentas.EsCliente && cuentas.Usuario?.Uid == uidSesion;

        Task<Resultado<bool>> Escribir(Dictionary<string, object> campos)
        {
            try { return almacen.Escribir(ServicioCuentas.RutaUsuario(uidSesion), campos); }
            catch { return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido)); }
        }

        async void Esperar(Task<Resultado<bool>> tarea, int deSesion, Action<bool> alAcabar)
        {
            bool ok;
            try { ok = (await tarea).Ok; }
            catch { ok = false; }
            if (cerrado || deSesion != sesion) return;
            alAcabar(ok);
        }

        void AlComprar(string id, bool ok)
        {
            if (!ok)
            {
                comprasPendientes.Remove(id);
                Publicar();
                CompraRechazada?.Invoke(id);
                return;
            }
            // Si la foto del servidor ya la trae (o ya la quitó), sobra; si no, hasta la siguiente
            if (comprasPendientes.TryGetValue(id, out var p))
            {
                if (comprasServidor.Contains(id)) comprasPendientes.Remove(id);
                else comprasPendientes[id] = (p.precio, true);
                Publicar();
            }
            Comprado?.Invoke(id);
        }

        void AlEquipar(TipoCosmetico tipo, string id, int numero, bool ok)
        {
            if (!equiposPendientes.TryGetValue(tipo, out var p) || p.numero != numero) return;
            if (!ok || (equipadosServidor.TryGetValue(tipo, out var s) && s == id)) equiposPendientes.Remove(tipo);
            else equiposPendientes[tipo] = (p.id, p.numero, true);
            Publicar();
        }

        void Seguir()
        {
            var uid = !cerrado && almacen != null && cuentas.EsCliente ? cuentas.Usuario?.Uid : null;
            if (uid != null && uid == escuchado) return;
            Parar();
            Vaciar();
            if (uid == null) return;
            uidSesion = uid;
            escuchado = uid;
            vistoServidor = false;
            int este = ++turno;
            IDisposable nueva = null;
            try { nueva = almacen.Escuchar(ServicioCuentas.RutaUsuario(uid), r => AlCambiar(este, r)); }
            catch { nueva = null; }
            // Un fallo al momento ya paró la escucha (AlCambiar cambió el turno)
            if (este == turno) escucha = nueva; else nueva?.Dispose();
        }

        // Todo a cero (sin sesión, negocio u otra cuenta); lo que estuviera por responder ya no cuenta
        void Vaciar()
        {
            sesion++;
            uidSesion = null;
            monedasServidor = 0; xpServidor = 0; aportesServidor = 0;
            comprasServidor.Clear(); equipadosServidor.Clear();
            comprasPendientes.Clear(); equiposPendientes.Clear();
            Publicar();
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
            if (!doc.Existe)
            {
                if (doc.DelMovil) return;
                monedasServidor = 0; xpServidor = 0; aportesServidor = 0; comprasServidor.Clear(); equipadosServidor.Clear();
            }
            else
            {
                monedasServidor = Numero(doc.Campos, "monedas");
                xpServidor = Numero(doc.Campos, "xp");
                aportesServidor = Numero(doc.Campos, "aportes");
                LeerCompras(doc.Campos);
                LeerEquipados(doc.Campos);
            }
            if (!doc.PorEnviar) Limpiar();
            Publicar();
        }

        // Con una foto del servidor: fuera lo pendiente que ya trae y lo que ya se confirmó
        void Limpiar()
        {
            foreach (var id in comprasPendientes.Keys.ToArray())
                if (comprasServidor.Contains(id) || comprasPendientes[id].confirmado) comprasPendientes.Remove(id);
            foreach (var tipo in equiposPendientes.Keys.ToArray())
            {
                var p = equiposPendientes[tipo];
                if (p.confirmado || (equipadosServidor.TryGetValue(tipo, out var s) && s == p.id)) equiposPendientes.Remove(tipo);
            }
        }

        void LeerCompras(IReadOnlyDictionary<string, object> campos)
        {
            comprasServidor.Clear();
            if (!campos.TryGetValue("compras", out var v) || !(v is IReadOnlyDictionary<string, object> mapa)) return;
            foreach (var id in mapa.Keys)
            {
                var c = CatalogoCosmeticos.De(id);
                if (c != null && !c.Gratis) comprasServidor.Add(c.Id);
            }
        }

        void LeerEquipados(IReadOnlyDictionary<string, object> campos)
        {
            equipadosServidor.Clear();
            if (!campos.TryGetValue("equipados", out var v) || !(v is IReadOnlyDictionary<string, object> mapa)) return;
            foreach (TipoCosmetico tipo in Enum.GetValues(typeof(TipoCosmetico)))
                if (mapa.TryGetValue(CatalogoCosmeticos.Clave(tipo), out var id) && id is string texto)
                    equipadosServidor[tipo] = texto;
        }

        // Calcula lo que se ve (servidor + pendiente) y avisa si ha cambiado algo
        void Publicar()
        {
            long gastado = comprasPendientes.Where(p => !comprasServidor.Contains(p.Key)).Sum(p => (long)p.Value.precio);
            var compras = new HashSet<string>(comprasServidor);
            compras.UnionWith(comprasPendientes.Keys);
            var elegidos = new Dictionary<TipoCosmetico, string>(equipadosServidor);
            foreach (var p in equiposPendientes) elegidos[p.Key] = p.Value.id;
            var equipados = new Dictionary<TipoCosmetico, string>();
            foreach (TipoCosmetico tipo in Enum.GetValues(typeof(TipoCosmetico)))
                equipados[tipo] = ReglaTienda.Equipado(tipo, compras, elegidos);

            long monedas = Math.Max(0, monedasServidor - gastado);
            var ordenadas = compras.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            var firma = monedas + "|" + xpServidor + "|" + aportesServidor + "|" + string.Join(",", ordenadas) + "|"
                + string.Join(",", equipados.OrderBy(e => e.Key).Select(e => e.Value));
            Monedas = monedas; Xp = xpServidor; Aportes = aportesServidor;
            Compras = ordenadas; Equipados = equipados;
            if (firma == publicado) return;
            publicado = firma;
            Cambiado?.Invoke();
        }

        static IReadOnlyDictionary<TipoCosmetico, string> Clasicas() => new Dictionary<TipoCosmetico, string>
        {
            [TipoCosmetico.Posicion] = CatalogoCosmeticos.PosicionClasica,
            [TipoCosmetico.Ruta] = CatalogoCosmeticos.RutaClasica,
        };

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
