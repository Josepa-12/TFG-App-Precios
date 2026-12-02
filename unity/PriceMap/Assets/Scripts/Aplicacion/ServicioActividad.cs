using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Un aporte de «Tu actividad» (historia 6.1): la copia privada con el nombre del lugar y del concepto ya buscados.
    /// Sin textos: la pantalla pone el formato (valor, fecha, tipo).
    /// </summary>
    public sealed class ActividadAporte
    {
        public string Id { get; }
        public Aporte Aporte { get; }
        /// <summary>Nombre del lugar; el id si ya no se conoce.</summary>
        public string NombreLugar { get; }
        /// <summary>Nombre del concepto si se conoce (del lugar o de los sugeridos); null si no (el gasto por persona lo nombra la pantalla).</summary>
        public string NombreConcepto { get; }
        /// <summary>Unidad del concepto («sesión»); vacía si no se conoce.</summary>
        public string Unidad { get; }
        /// <summary>Cuándo se creó (UTC); null mientras el servidor no la ha confirmado (va la primera).</summary>
        public DateTime? Creado { get; }
        /// <summary>Sigue en la cola de Firestore (sin conexión).</summary>
        public bool PorEnviar { get; }

        public ActividadAporte(string id, Aporte aporte, string nombreLugar, string nombreConcepto, string unidad, DateTime? creado, bool porEnviar)
        {
            Id = id; Aporte = aporte; NombreLugar = nombreLugar; NombreConcepto = nombreConcepto; Unidad = unidad ?? ""; Creado = creado; PorEnviar = porEnviar;
        }
    }

    /// <summary>
    /// «Tu actividad» (historia 6.1; FR57): junta, solo para leer, las visitas pendientes (ServicioVisitas), los aportes (la copia
    /// privada de <c>usuarios/&lt;uid&gt;/aportes</c>, más recientes primero) y los favoritos (ServicioFavoritos). La escucha trae
    /// todos los aportes (también los de la caché sin conexión) y se enseñan <see cref="Pagina"/> y otros tantos por cada
    /// «Ver más». Solo con sesión de cliente; con otra cuenta o sin ella, todo vacío y sin escucha. No sabe de Firestore (AD-15)
    /// ni borra nada (AD-4).
    /// </summary>
    public sealed class ServicioActividad : IDisposable
    {
        /// <summary>Aportes que se enseñan de una vez.</summary>
        public const int Pagina = 20;

        readonly ServicioCuentas cuentas;
        readonly IAportes aportes;
        readonly Func<string, Lugar> buscar;
        readonly ICatalogoConceptos catalogo;
        IDisposable escucha;
        string escuchado;
        int turno, visibles = Pagina;
        bool cerrado;
        ServicioVisitas visitasSeguidas;
        ServicioFavoritos favoritosSeguidos;
        ServicioVigilancia vigilanciaSeguida;
        List<ActividadAporte> todos = new List<ActividadAporte>();

        /// <summary>Han cambiado los pendientes, los aportes o los favoritos.</summary>
        public event Action Cambiado;

        /// <param name="buscar">Lugar por id (ServicioLugares.Buscar); sin él, solo se ve el id.</param>
        /// <param name="catalogo">Conceptos sugeridos para dar nombre a los que el lugar no tiene (opcional).</param>
        public ServicioActividad(ServicioCuentas cuentas, IAportes aportes, Func<string, Lugar> buscar = null, ICatalogoConceptos catalogo = null)
        {
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.aportes = aportes ?? throw new ArgumentNullException(nameof(aportes));
            this.buscar = buscar; this.catalogo = catalogo;
            cuentas.Actividad = this;
            cuentas.SesionCambiada += Sesion;
            cuentas.TipoCambiado += Sesion;
            Sesion();
        }

        /// <summary>Hay una sesión de cliente: solo entonces hay actividad.</summary>
        public bool Disponible => !cerrado && cuentas.Usuario != null && cuentas.EsCliente;

        /// <summary>Visitas con la pregunta por contestar, como las ve ServicioVisitas; vacío si no hay.</summary>
        public IReadOnlyList<Visita> Pendientes => Disponible && cuentas.Visitas != null ? cuentas.Visitas.Pendientes : Array.Empty<Visita>();

        /// <summary>Favoritos guardados; vacío si no hay.</summary>
        public IReadOnlyList<Favorito> Favoritos => Disponible && cuentas.Favoritos != null ? cuentas.Favoritos.Favoritos : Array.Empty<Favorito>();

        /// <summary>Lugares con «Avísame si cambia» activado (historia 7.3), los más recientes primero; vacío si no hay.</summary>
        public IReadOnlyList<Vigilado> Vigilados => Disponible && cuentas.Vigilancia != null ? cuentas.Vigilancia.Vigilados : Array.Empty<Vigilado>();

        /// <summary>Desactiva el aviso de ese lugar (historia 7.3).</summary>
        public void DesactivarAviso(string lugarId) => cuentas.Vigilancia?.Desactivar(lugarId);

        /// <summary>Los aportes que se enseñan: los <see cref="Visibles"/> más recientes.</summary>
        public IReadOnlyList<ActividadAporte> Aportes => todos.Take(visibles).ToArray();

        /// <summary>Todos los aportes de la copia privada.</summary>
        public int TotalAportes => todos.Count;

        /// <summary>Cuántos se enseñan ahora (de 20 en 20).</summary>
        public int Visibles => Math.Min(visibles, todos.Count);

        /// <summary>Quedan aportes por enseñar («Ver más»).</summary>
        public bool HayMas => todos.Count > visibles;

        /// <summary>Ya ha llegado la primera lectura de los aportes (aunque esté vacía).</summary>
        public bool Leido { get; private set; }

        /// <summary>«Ver más»: otros 20.</summary>
        public void VerMas()
        {
            if (!HayMas) return;
            visibles += Pagina;
            Cambiado?.Invoke();
        }

        // Cambia la sesión o el tipo: se vuelve a escuchar solo si es otro cliente
        void Sesion()
        {
            SeguirOtros();
            var uid = !cerrado && cuentas.EsCliente ? cuentas.Usuario?.Uid : null;
            if (uid != null && uid == escuchado) { Cambiado?.Invoke(); return; }
            Parar();
            bool habia = todos.Count > 0 || Leido;
            todos = new List<ActividadAporte>(); visibles = Pagina; Leido = false;
            if (uid != null)
            {
                escuchado = uid;
                int mio = ++turno;
                IDisposable nueva = null;
                try { nueva = aportes.EscucharPendientes(uid, r => Llegan(mio, r)); }
                catch { nueva = null; }
                if (mio == turno) escucha = nueva; else nueva?.Dispose();
            }
            if (habia || uid == null) Cambiado?.Invoke();
        }

        void Parar()
        {
            turno++;
            escucha?.Dispose(); escucha = null; escuchado = null;
        }

        // Visitas y favoritos los crea Arranque; pueden llegar después de este servicio
        void SeguirOtros()
        {
            if (cuentas.Visitas != visitasSeguidas)
            {
                if (visitasSeguidas != null) visitasSeguidas.PendientesCambiadas -= AlCambiarOtros;
                visitasSeguidas = cuentas.Visitas;
                if (visitasSeguidas != null) visitasSeguidas.PendientesCambiadas += AlCambiarOtros;
            }
            if (cuentas.Vigilancia != vigilanciaSeguida)
            {
                if (vigilanciaSeguida != null) vigilanciaSeguida.Cambiado -= AlCambiarOtros;
                vigilanciaSeguida = cuentas.Vigilancia;
                if (vigilanciaSeguida != null) vigilanciaSeguida.Cambiado += AlCambiarOtros;
            }
            if (cuentas.Favoritos != favoritosSeguidos)
            {
                if (favoritosSeguidos != null) favoritosSeguidos.Cambiados -= AlCambiarOtros;
                favoritosSeguidos = cuentas.Favoritos;
                if (favoritosSeguidos != null) favoritosSeguidos.Cambiados += AlCambiarOtros;
            }
        }

        void AlCambiarOtros() { if (!cerrado) Cambiado?.Invoke(); }

        void Llegan(int mio, Resultado<IReadOnlyList<CopiaAporte>> r)
        {
            if (cerrado || mio != turno) return;
            // Un fallo no borra lo que ya se vio (caché); simplemente no hay lectura nueva
            if (!r.Ok || r.Valor == null) { if (!Leido) { Leido = true; Cambiado?.Invoke(); } return; }
            todos = r.Valor.Where(c => c?.Id != null && c.Aporte != null)
                .Select(Hacer)
                .OrderByDescending(a => a.Creado ?? DateTime.MaxValue) // los que esperan al servidor, arriba
                .ThenBy(a => a.Id, StringComparer.Ordinal)
                .ToList();
            Leido = true;
            Cambiado?.Invoke();
        }

        ActividadAporte Hacer(CopiaAporte c)
        {
            var a = c.Aporte;
            Lugar lugar = null;
            try { lugar = buscar?.Invoke(a.LugarId); } catch { lugar = null; }
            string nombre = null, unidad = null;
            if (!a.EsTramo)
            {
                string baseId = (a.ConceptoId ?? "").Split('@')[0];
                var concepto = lugar?.Conceptos?.FirstOrDefault(x => x != null && x.Id == baseId);
                if (concepto != null) { nombre = string.IsNullOrWhiteSpace(concepto.Nombre) ? null : concepto.Nombre; unidad = concepto.Unidad; }
                else if (lugar != null && catalogo != null)
                {
                    try
                    {
                        var sugerido = catalogo.Sugeridos(lugar.Tipo, lugar.Plantilla)?.FirstOrDefault(s => s != null && s.Id == baseId);
                        if (sugerido != null) { nombre = sugerido.Nombre; unidad = sugerido.Unidad; }
                    }
                    catch { /* el catálogo nunca debería lanzar: sin nombre, la pantalla enseña el id */ }
                }
            }
            return new ActividadAporte(c.Id, a, lugar?.Nombre ?? a.LugarId, nombre, unidad, c.Creado, c.PorEnviar);
        }

        public void Dispose()
        {
            if (cerrado) return;
            cerrado = true;
            Parar();
            cuentas.SesionCambiada -= Sesion;
            cuentas.TipoCambiado -= Sesion;
            if (visitasSeguidas != null) visitasSeguidas.PendientesCambiadas -= AlCambiarOtros;
            if (favoritosSeguidos != null) favoritosSeguidos.Cambiados -= AlCambiarOtros;
            if (vigilanciaSeguida != null) vigilanciaSeguida.Cambiado -= AlCambiarOtros;
            visitasSeguidas = null; favoritosSeguidos = null; vigilanciaSeguida = null;
            if (cuentas.Actividad == this) cuentas.Actividad = null;
        }
    }
}
