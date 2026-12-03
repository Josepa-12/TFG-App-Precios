using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public enum EstadoOferta { Publicada, EnCola, Invalida, Demasiadas, NoPermitido, Fallo }

    public sealed class ResultadoOferta
    {
        public EstadoOferta Estado { get; }
        public IReadOnlyList<ErrorOferta> Errores { get; }
        public string Error { get; }
        public string Id { get; }
        public ResultadoOferta(EstadoOferta estado, IReadOnlyList<ErrorOferta> errores = null, string error = null, string id = null)
        { Estado = estado; Errores = errores ?? Array.Empty<ErrorOferta>(); Error = error; Id = id; }
        public bool Ok => Estado == EstadoOferta.Publicada || Estado == EstadoOferta.EnCola;
    }

    /// <summary>
    /// Ofertas del negocio (historia 8.4, FR46): escucha las de la ficha y de los lugares que le indique
    /// <see cref="ServicioAportesLugares"/> (los mismos que los aportes), y, de los que tienen alguna, también sus avisos
    /// públicos para decidir con <see cref="ReglaOferta"/> cuáles siguen vigentes (al leer; nada se guarda, AD-3). Publica y
    /// borra las de un local propio verificado (las reglas de Firestore lo exigen). Un fallo de lectura deja el lugar sin
    /// ofertas y se reintenta pasado un tiempo.
    /// </summary>
    public sealed class ServicioOfertas
    {
        static readonly IReadOnlyList<Oferta> Ninguna = Array.Empty<Oferta>();
        static readonly IReadOnlyList<Aviso> SinAvisos = Array.Empty<Aviso>();

        readonly IOfertas ofertas;
        readonly IAvisosPublicos avisos;
        readonly ServicioCuentas cuentas;
        readonly Func<DateTime> reloj;
        readonly Func<int, Task> esperar;
        readonly Dictionary<string, Escucha> escuchas = new Dictionary<string, Escucha>(StringComparer.Ordinal);
        readonly HashSet<string> deseados = new HashSet<string>(StringComparer.Ordinal);
        string retenido;
        double ultimoTiempo;

        /// <summary>Han cambiado las ofertas (o sus avisos) de ese lugar.</summary>
        public event Action<string> Cambiado;
        /// <summary>Cambió el estado de la lectura de ese lugar (llegó la primera vez, falló o se reintenta).</summary>
        public event Action<string> EstadoCambiado;
        /// <summary>Una escritura que quedó en cola (sin conexión) fue rechazada después.</summary>
        public event Action<string> Rechazada;

        /// <param name="avisos">Avisos públicos de un lugar (7.2); sin él, ninguna oferta se quita por avisos.</param>
        /// <param name="cuentas">Si se da, solo escribe una cuenta de negocio con sesión; lo enlaza como <see cref="ServicioCuentas.Ofertas"/>.</param>
        /// <param name="reloj">«Ahora» en UTC (AD-12); por defecto, el del sistema.</param>
        public ServicioOfertas(IOfertas ofertas, IAvisosPublicos avisos = null, ServicioCuentas cuentas = null, Func<DateTime> reloj = null,
            Func<int, Task> esperar = null)
        {
            this.ofertas = ofertas ?? throw new ArgumentNullException(nameof(ofertas));
            this.avisos = avisos;
            this.cuentas = cuentas;
            this.reloj = reloj ?? (() => DateTime.UtcNow);
            this.esperar = esperar ?? Task.Delay;
            if (cuentas != null) cuentas.Ofertas = this;
        }

        /// <summary>Hay sesión de una cuenta de negocio y no se está borrando (sin cuentas, se deja a las reglas).</summary>
        public bool Puede => cuentas == null || (cuentas.Usuario != null && cuentas.Tipo == TipoCuenta.Negocio && !cuentas.Borrando);

        /// <summary>Las ofertas vigentes de ese lugar ahora (la más reciente primero); vacío si no se escucha o no hay.</summary>
        public IReadOnlyList<Oferta> Vigentes(string lugarId) =>
            lugarId != null && escuchas.TryGetValue(lugarId, out var e) ? ReglaOferta.Vigentes(e.Ofertas, e.Avisos, reloj()) : Ninguna;

        /// <summary>«Ahora» en UTC del servicio (el que decide qué oferta vale).</summary>
        public DateTime Ahora => reloj();

        public bool Hay(string lugarId) => Vigentes(lugarId).Count > 0;

        /// <summary>Las que el dueño ve y puede borrar: las que no han llegado a su fin (aunque los avisos ya las quiten del mapa).</summary>
        public IReadOnlyList<Oferta> Publicadas(string lugarId)
        {
            if (lugarId == null || !escuchas.TryGetValue(lugarId, out var e) || e.Ofertas.Count == 0) return Ninguna;
            var ahora = reloj();
            var lista = new List<Oferta>();
            foreach (var o in e.Ofertas) if (ahora < o.Fin) lista.Add(o);
            lista.Sort((a, b) => { int c = b.Creado.CompareTo(a.Creado); return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id); });
            return lista;
        }

        /// <summary>Todas las ofertas leídas de ese lugar, también las que ya caducaron (el panel del negocio, historia 8.5); la más reciente primero.</summary>
        public IReadOnlyList<Oferta> Todas(string lugarId)
        {
            if (lugarId == null || !escuchas.TryGetValue(lugarId, out var e) || e.Ofertas.Count == 0) return Ninguna;
            var lista = new List<Oferta>(e.Ofertas);
            lista.Sort((a, b) => { int c = b.Creado.CompareTo(a.Creado); return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id); });
            return lista;
        }

        /// <summary>
        /// Avisa con <see cref="Cambiado"/> de los lugares escuchados cuyo número de ofertas vigentes ha cambiado solo por el paso
        /// del tiempo (una oferta que llega a su fin con la app abierta). Se llama cada cierto tiempo desde <c>Arranque</c>.
        /// </summary>
        public void Refrescar()
        {
            List<string> cambiados = null;
            foreach (var par in escuchas)
            {
                int n = Vigentes(par.Key).Count;
                if (n == par.Value.Contadas) continue;
                par.Value.Contadas = n;
                (cambiados ??= new List<string>()).Add(par.Key);
            }
            if (cambiados != null) foreach (var id in cambiados) Cambiado?.Invoke(id);
        }

        /// <summary>Cuántos avisos «ya no está vigente» lleva esa oferta.</summary>
        public int Caducadas(string lugarId, Oferta oferta) =>
            lugarId != null && oferta != null && escuchas.TryGetValue(lugarId, out var e) ? ReglaOferta.Caducadas(oferta, e.Avisos) : 0;

        public EstadoLectura Estado(string lugarId) =>
            lugarId == null || !escuchas.TryGetValue(lugarId, out var e) ? EstadoLectura.NoEscuchada
            : e.Fallida ? EstadoLectura.Fallida : e.Cargada ? EstadoLectura.Cargada : EstadoLectura.Cargando;

        /// <summary>Mantiene escuchado ese lugar aunque la ficha ya no lo pida (el editor de precios lo necesita); null lo suelta.</summary>
        public void Retener(string lugarId)
        {
            retenido = string.IsNullOrWhiteSpace(lugarId) ? null : lugarId;
            if (retenido != null && !escuchas.ContainsKey(retenido)) { Empezar(retenido); EstadoCambiado?.Invoke(retenido); }
        }

        /// <summary>Vuelve a leer ese lugar tras un fallo (ya, sin esperar el reintento).</summary>
        public void Reintentar(string lugarId)
        {
            if (lugarId == null || (escuchas.TryGetValue(lugarId, out var e) && !e.Fallida)) return;
            Empezar(lugarId);
            EstadoCambiado?.Invoke(lugarId);
        }

        /// <summary>
        /// Escucha exactamente esos lugares (los que salen se olvidan; los que fallaron se reintentan pasados
        /// <see cref="ParametrosNegocio.AportesSegundosReintento"/>).
        /// </summary>
        /// <param name="tiempo">Segundos de un reloj que avanza.</param>
        public void Fijar(IReadOnlyList<string> ids, double tiempo)
        {
            ultimoTiempo = tiempo;
            deseados.Clear();
            if (ids != null) foreach (var id in ids) if (!string.IsNullOrWhiteSpace(id)) deseados.Add(id);
            if (retenido != null) deseados.Add(retenido);

            List<string> salen = null;
            foreach (var id in escuchas.Keys) if (!deseados.Contains(id)) (salen ??= new List<string>()).Add(id);
            if (salen != null)
                foreach (var id in salen)
                {
                    var e = escuchas[id];
                    escuchas.Remove(id);
                    e.Parar();
                    if (e.Ofertas.Count > 0) Cambiado?.Invoke(id);
                }

            foreach (var id in deseados)
            {
                if (escuchas.TryGetValue(id, out var e) && !(e.Fallida && tiempo >= e.Reintento))
                {
                    if (e.Cargada && e.Ofertas.Count > 0 && !e.AvisosEmpezados && tiempo >= e.ReintentoAvisos) EscucharAvisos(id, e);
                    continue;
                }
                Empezar(id);
                EstadoCambiado?.Invoke(id);
            }
        }

        void Empezar(string id)
        {
            if (escuchas.TryGetValue(id, out var vieja)) vieja.Parar();
            var e = new Escucha();
            escuchas[id] = e;
            IDisposable registro = null;
            try { registro = ofertas.Escuchar(id, r => AlCambiar(id, e, r)); }
            catch (Exception) { AlCambiar(id, e, Resultado<IReadOnlyList<Oferta>>.Fallo(ErroresServidor.Desconocido)); }
            if (e.Parada) registro?.Dispose(); else e.Registro = registro;
        }

        void AlCambiar(string id, Escucha e, Resultado<IReadOnlyList<Oferta>> r)
        {
            if (e.Parada || !escuchas.TryGetValue(id, out var actual) || actual != e) return;
            bool tenia = e.Ofertas.Count > 0, estaba = e.Cargada;
            if (r.Ok)
            {
                e.Ofertas = r.Valor ?? Ninguna;
                e.Cargada = true;
                // Los avisos solo importan si hay alguna oferta: sin ofertas no se escuchan
                if (e.Ofertas.Count > 0) EscucharAvisos(id, e); else PararAvisos(e, true);
                e.Contadas = Vigentes(id).Count;
                if (tenia || e.Ofertas.Count > 0) Cambiado?.Invoke(id);
                if (!estaba) EstadoCambiado?.Invoke(id);
                return;
            }
            e.Parar();
            e.Fallida = true; e.Cargada = false;
            e.Reintento = ultimoTiempo + ParametrosNegocio.AportesSegundosReintento;
            e.Ofertas = Ninguna; e.Avisos = SinAvisos;
            if (tenia) Cambiado?.Invoke(id);
            EstadoCambiado?.Invoke(id);
        }

        void EscucharAvisos(string id, Escucha e)
        {
            if (avisos == null || e.RegistroAvisos != null || e.AvisosEmpezados) return;
            e.AvisosEmpezados = true;
            IDisposable registro = null;
            try { registro = avisos.Escuchar(id, r => AlCambiarAvisos(id, e, r)); }
            catch (Exception) { return; } // sin avisos, las ofertas siguen hasta su fin
            if (e.Parada) registro?.Dispose(); else e.RegistroAvisos = registro;
        }

        void AlCambiarAvisos(string id, Escucha e, Resultado<IReadOnlyList<Aviso>> r)
        {
            if (e.Parada || !escuchas.TryGetValue(id, out var actual) || actual != e) return;
            if (!r.Ok)
            {
                // Se conservan los últimos avisos buenos (si no, reaparecerían ofertas ya quitadas) y se reintenta pasado un tiempo
                PararAvisos(e, false);
                e.ReintentoAvisos = ultimoTiempo + ParametrosNegocio.AportesSegundosReintento;
                return;
            }
            e.Avisos = r.Valor ?? SinAvisos;
            e.Contadas = Vigentes(id).Count;
            if (e.Ofertas.Count > 0) Cambiado?.Invoke(id);
        }

        static void PararAvisos(Escucha e, bool olvidar)
        {
            try { e.RegistroAvisos?.Dispose(); } catch (Exception) { }
            e.RegistroAvisos = null; e.AvisosEmpezados = false;
            if (olvidar) e.Avisos = SinAvisos;
        }

        /// <summary>Deja de escuchar todo y olvida lo leído (al cerrar la pantalla).</summary>
        public void Parar()
        {
            var ids = new List<string>(escuchas.Keys);
            foreach (var id in ids)
            {
                var e = escuchas[id];
                escuchas.Remove(id);
                e.Parar();
                if (e.Ofertas.Count > 0) Cambiado?.Invoke(id);
            }
            deseados.Clear();
            retenido = null;
        }

        /// <summary>
        /// Valida y publica una oferta del local. <paramref name="diaFin"/> es el último día (fecha local). Con
        /// <see cref="ReglaOferta.VigentesMaximo"/> vigentes ya, se rechaza. Sin confirmación del servidor en
        /// <see cref="ParametrosNegocio.DeclaracionEsperaSegundos"/> (sin conexión), queda en cola.
        /// </summary>
        public async Task<ResultadoOferta> Publicar(string lugarId, string texto, int? precioCent, DateTime diaFin)
        {
            if (!Puede) return new ResultadoOferta(EstadoOferta.NoPermitido);
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
                return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.NoValido);
            var ahora = reloj();
            var errores = ReglaOferta.Validar(texto, precioCent, diaFin, ahora.ToLocalTime());
            if (errores.Count > 0) return new ResultadoOferta(EstadoOferta.Invalida, errores);
            // Sin las ofertas leídas no se sabe cuántas hay: el tope de 3 no se podría vigilar
            if (Estado(lugarId) != EstadoLectura.Cargada) return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.NoDisponible);
            if (Vigentes(lugarId).Count >= ReglaOferta.VigentesMaximo) return new ResultadoOferta(EstadoOferta.Demasiadas);
            var oferta = new Oferta(ReglaOferta.NuevoId(), (texto ?? "").Trim(), precioCent, ReglaOferta.FinDelDia(diaFin), ahora);
            Task<Resultado<bool>> envio;
            try { envio = ofertas.Publicar(lugarId, oferta); }
            catch { return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.Desconocido); }
            return await Esperar(envio, oferta.Id);
        }

        /// <summary>Borra una oferta del local.</summary>
        public async Task<ResultadoOferta> Borrar(string lugarId, string ofertaId)
        {
            if (!Puede) return new ResultadoOferta(EstadoOferta.NoPermitido);
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || !ReglaOferta.IdValido(ofertaId))
                return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.NoValido);
            Task<Resultado<bool>> envio;
            try { envio = ofertas.Borrar(lugarId, ofertaId); }
            catch { return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.Desconocido); }
            return await Esperar(envio, ofertaId);
        }

        async Task<ResultadoOferta> Esperar(Task<Resultado<bool>> envio, string id)
        {
            try
            {
                var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.DeclaracionEsperaSegundos * 1000));
                if (primero != envio) { _ = SeguirEnCola(envio); return new ResultadoOferta(EstadoOferta.EnCola, id: id); }
                var r = await envio;
                if (r.Ok) return new ResultadoOferta(EstadoOferta.Publicada, id: id);
                return new ResultadoOferta(r.Error == ErroresServidor.SinPermiso ? EstadoOferta.NoPermitido : EstadoOferta.Fallo, error: r.Error);
            }
            catch { return new ResultadoOferta(EstadoOferta.Fallo, error: ErroresServidor.Desconocido); }
        }

        async Task SeguirEnCola(Task<Resultado<bool>> envio)
        {
            try { var r = await envio; if (!r.Ok) Rechazada?.Invoke(r.Error); }
            catch { Rechazada?.Invoke(ErroresServidor.Desconocido); }
        }

        sealed class Escucha
        {
            public IDisposable Registro, RegistroAvisos;
            public IReadOnlyList<Oferta> Ofertas = Ninguna;
            public IReadOnlyList<Aviso> Avisos = SinAvisos;
            public bool Parada, Fallida, Cargada, AvisosEmpezados;
            public double Reintento, ReintentoAvisos;
            public int Contadas;

            public void Parar()
            {
                if (Parada) return;
                Parada = true;
                try { Registro?.Dispose(); } catch (Exception) { }
                try { RegistroAvisos?.Dispose(); } catch (Exception) { }
                Registro = RegistroAvisos = null;
            }
        }
    }
}
