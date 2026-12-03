using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public enum EstadoGuardado { Guardada, EnCola, Invalida, NoPermitido, Fallo }

    /// <summary>Cómo va la lectura de las declaraciones de un lugar: sin ella, el editor no sabe si «no hay» o «no ha llegado».</summary>
    public enum EstadoLectura { NoEscuchada, Cargando, Cargada, Fallida }

    public sealed class ResultadoGuardado
    {
        public EstadoGuardado Estado { get; }
        /// <summary>Lo que está mal (solo con Invalida).</summary>
        public IReadOnlyList<FalloDeclaracion> Fallos { get; }
        public string Error { get; }
        /// <summary>El id con el que quedó el concepto (con Guardada o EnCola).</summary>
        public string Id { get; }
        /// <summary>Se renombró y el concepto nuevo se guardó, pero no se pudo borrar el viejo (sigue en la lista, para borrarlo a mano).</summary>
        public bool ViejoSinBorrar { get; }
        public ResultadoGuardado(EstadoGuardado estado, IReadOnlyList<FalloDeclaracion> fallos = null, string error = null, string id = null, bool viejoSinBorrar = false)
        { Estado = estado; Fallos = fallos ?? Array.Empty<FalloDeclaracion>(); Error = error; Id = id; ViejoSinBorrar = viejoSinBorrar; }
        public bool Ok => Estado == EstadoGuardado.Guardada || Estado == EstadoGuardado.EnCola;
    }

    /// <summary>
    /// Declaraciones del negocio (historia 8.3, FR45, FR60): escucha las de la ficha y de los lugares que le indique
    /// <see cref="ServicioAportesLugares"/> (la misma lista que los aportes), rehace el lugar con ellas al leer
    /// (<see cref="ConDeclaraciones"/>; nada se guarda, AD-3) y escribe o borra el concepto de un local propio verificado (las
    /// reglas de Firestore lo exigen). Un fallo de lectura deja el lugar sin lo declarado y se reintenta pasado un tiempo.
    /// </summary>
    public sealed class ServicioDeclaraciones
    {
        static readonly IReadOnlyList<ConceptoDeclarado> Ninguna = Array.Empty<ConceptoDeclarado>();

        readonly IDeclaraciones declaraciones;
        readonly ServicioCuentas cuentas;
        readonly Func<int, Task> esperar;
        readonly Dictionary<string, Escucha> escuchas = new Dictionary<string, Escucha>(StringComparer.Ordinal);
        readonly HashSet<string> deseados = new HashSet<string>(StringComparer.Ordinal);
        double ultimoTiempo;

        /// <summary>Han cambiado las declaraciones de ese lugar (llegan, cambian o se olvidan).</summary>
        public event Action<string> Cambiado;
        /// <summary>Cambió el estado de la lectura de ese lugar (llegó la primera vez, falló o se reintenta).</summary>
        public event Action<string> EstadoCambiado;
        /// <summary>Una escritura que quedó en cola (sin conexión) fue rechazada después, o no se pudo borrar el documento viejo de un renombrado.</summary>
        public event Action<string> Rechazada;
        string retenido;

        /// <param name="cuentas">Si se da, solo escribe una cuenta de negocio con sesión; lo enlaza como <see cref="ServicioCuentas.Declaraciones"/>.</param>
        public ServicioDeclaraciones(IDeclaraciones declaraciones, ServicioCuentas cuentas = null, Func<int, Task> esperar = null)
        {
            this.declaraciones = declaraciones ?? throw new ArgumentNullException(nameof(declaraciones));
            this.cuentas = cuentas;
            this.esperar = esperar ?? Task.Delay;
            if (cuentas != null) cuentas.Declaraciones = this;
        }

        /// <summary>Hay sesión de una cuenta de negocio y no se está borrando (sin cuentas, se deja a las reglas).</summary>
        public bool Puede => cuentas == null || (cuentas.Usuario != null && cuentas.Tipo == TipoCuenta.Negocio && !cuentas.Borrando);

        /// <summary>Lo declarado en ese lugar que hay ahora en memoria (vacío si no se escucha o aún no ha llegado).</summary>
        public IReadOnlyList<ConceptoDeclarado> De(string lugarId) =>
            lugarId != null && escuchas.TryGetValue(lugarId, out var e) ? e.Conceptos : Ninguna;

        /// <summary>Cómo va la lectura de las declaraciones de ese lugar.</summary>
        public EstadoLectura Estado(string lugarId) =>
            lugarId == null || !escuchas.TryGetValue(lugarId, out var e) ? EstadoLectura.NoEscuchada
            : e.Fallida ? EstadoLectura.Fallida : e.Cargada ? EstadoLectura.Cargada : EstadoLectura.Cargando;

        /// <summary>
        /// Mantiene escuchado ese lugar aunque la ficha ya no lo pida (el editor de precios lo necesita abierto); null lo suelta.
        /// Si no se escucha, empieza a escucharlo ya.
        /// </summary>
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

        /// <summary>El lugar rehecho con lo declarado (el mismo si no hay nada). Nunca lanza con un lugar.</summary>
        public Lugar ConDeclaraciones(Lugar lugar)
        {
            if (lugar == null) return null;
            var suyas = De(lugar.Id);
            return suyas.Count == 0 ? lugar : ReglaDeclaracionesLugar.Mezclar(lugar, suyas);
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
                    if (e.Conceptos.Count > 0) Cambiado?.Invoke(id);
                }

            foreach (var id in deseados)
            {
                if (escuchas.TryGetValue(id, out var e) && !(e.Fallida && tiempo >= e.Reintento)) continue;
                Empezar(id);
                EstadoCambiado?.Invoke(id);
            }
        }

        void Empezar(string id)
        {
            var e = new Escucha();
            escuchas[id] = e;
            IDisposable registro = null;
            try { registro = declaraciones.Escuchar(id, r => AlCambiar(id, e, r)); }
            catch (Exception) { AlCambiar(id, e, Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.Desconocido)); }
            if (e.Parada) registro?.Dispose(); else e.Registro = registro;
        }

        void AlCambiar(string id, Escucha e, Resultado<IReadOnlyList<ConceptoDeclarado>> r)
        {
            if (e.Parada || !escuchas.TryGetValue(id, out var actual) || actual != e) return;
            bool tenia = e.Conceptos.Count > 0, estaba = e.Cargada;
            if (r.Ok)
            {
                e.Conceptos = r.Valor ?? Ninguna;
                e.Cargada = true;
                if (tenia || e.Conceptos.Count > 0) Cambiado?.Invoke(id);
                if (!estaba) EstadoCambiado?.Invoke(id);
                return;
            }
            e.Parar();
            e.Fallida = true; e.Cargada = false;
            e.Reintento = ultimoTiempo + ParametrosNegocio.AportesSegundosReintento;
            e.Conceptos = Ninguna;
            if (tenia) Cambiado?.Invoke(id);
            EstadoCambiado?.Invoke(id);
        }

        /// <summary>Deja de escuchar todo y olvida lo declarado (al cerrar la pantalla).</summary>
        public void Parar()
        {
            var ids = new List<string>(escuchas.Keys);
            foreach (var id in ids)
            {
                var e = escuchas[id];
                escuchas.Remove(id);
                e.Parar();
                if (e.Conceptos.Count > 0) Cambiado?.Invoke(id);
            }
            deseados.Clear();
            retenido = null;
        }

        /// <summary>
        /// Valida y guarda el concepto del local. Con id vacío es nuevo: su id es el slug del nombre y no puede repetir el de
        /// <paramref name="otrosIds"/>. Si <paramref name="idAnterior"/> es otro (se renombró), borra después el documento viejo.
        /// Sin confirmación del servidor en <see cref="ParametrosNegocio.DeclaracionEsperaSegundos"/> (sin conexión), queda en cola.
        /// </summary>
        public async Task<ResultadoGuardado> Guardar(string lugarId, ConceptoDeclarado concepto, string idAnterior = null, IEnumerable<string> otrosIds = null,
            bool nombreEditable = true)
        {
            if (!Puede) return new ResultadoGuardado(EstadoGuardado.NoPermitido);
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || concepto == null)
                return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.NoValido);
            var copia = concepto.Clonar();
            var fallos = ReglaDeclaracion.Validar(copia, otrosIds, nombreEditable);
            if (fallos.Count > 0) return new ResultadoGuardado(EstadoGuardado.Invalida, fallos);
            ReglaDeclaracion.PonerIds(copia);
            Task<Resultado<bool>> envio;
            try { envio = declaraciones.Guardar(lugarId, copia); }
            catch { return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.Desconocido); }
            try
            {
                var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.DeclaracionEsperaSegundos * 1000));
                bool renombra = !string.IsNullOrEmpty(idAnterior) && idAnterior != copia.Id;
                if (primero != envio)
                {
                    _ = SeguirEnCola(envio, lugarId, renombra ? idAnterior : null); // se ve ya; llegará con la conexión
                    return new ResultadoGuardado(EstadoGuardado.EnCola, id: copia.Id);
                }
                var r = await envio;
                if (!r.Ok) return Fallar(r.Error);
                // Renombrar: el borrado del documento viejo se observa y se reintenta una vez; si sigue fallando, se avisa
                if (renombra)
                {
                    var b = await Borrar(lugarId, idAnterior);
                    if (!b.Ok) b = await Borrar(lugarId, idAnterior);
                    if (!b.Ok) return new ResultadoGuardado(EstadoGuardado.Guardada, id: copia.Id, viejoSinBorrar: true);
                }
                return new ResultadoGuardado(EstadoGuardado.Guardada, id: copia.Id);
            }
            catch { return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.Desconocido); }
        }

        // Lo que pasa cuando el servidor contesta tras dejar la escritura en cola: si la rechaza, se avisa; si era un renombrado,
        // se borra entonces el documento viejo (y si eso falla, también se avisa)
        async Task SeguirEnCola(Task<Resultado<bool>> envio, string lugarId, string idViejo)
        {
            try
            {
                var r = await envio;
                if (!r.Ok) { Rechazada?.Invoke(r.Error); return; }
                if (idViejo == null) return;
                var b = await declaraciones.Borrar(lugarId, idViejo);
                if (!b.Ok) Rechazada?.Invoke(b.Error);
            }
            catch { Rechazada?.Invoke(ErroresServidor.Desconocido); }
        }

        /// <summary>Borra lo declarado de un concepto (el concepto sigue si viene de la web o de los clientes).</summary>
        public async Task<ResultadoGuardado> Borrar(string lugarId, string conceptoId)
        {
            if (!Puede) return new ResultadoGuardado(EstadoGuardado.NoPermitido);
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || string.IsNullOrWhiteSpace(conceptoId) || conceptoId.Contains("/"))
                return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.NoValido);
            Task<Resultado<bool>> envio;
            try { envio = declaraciones.Borrar(lugarId, conceptoId); }
            catch { return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.Desconocido); }
            try
            {
                var primero = await Task.WhenAny(envio, esperar(ParametrosNegocio.DeclaracionEsperaSegundos * 1000));
                if (primero != envio) { _ = SeguirEnCola(envio, lugarId, null); return new ResultadoGuardado(EstadoGuardado.EnCola, id: conceptoId); }
                var r = await envio;
                return r.Ok ? new ResultadoGuardado(EstadoGuardado.Guardada, id: conceptoId) : Fallar(r.Error);
            }
            catch { return new ResultadoGuardado(EstadoGuardado.Fallo, error: ErroresServidor.Desconocido); }
        }

        static ResultadoGuardado Fallar(string error) => new ResultadoGuardado(
            error == ErroresServidor.SinPermiso ? EstadoGuardado.NoPermitido : EstadoGuardado.Fallo, error: error);

        sealed class Escucha
        {
            public IDisposable Registro;
            public IReadOnlyList<ConceptoDeclarado> Conceptos = Ninguna;
            public bool Parada, Fallida, Cargada;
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
