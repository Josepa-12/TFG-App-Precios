using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Almacén de mentira (PC, editor y captura de pruebas; historia 3.4): los documentos viven en memoria mientras dura la
    /// app y nunca tocan Firebase. Responde al momento y como si fuera el servidor (DelMovil falso): Escuchar avisa ya con el
    /// documento de ahora y Escribir avisa a quien escucha antes de acabar. HoraServidor se guarda como la hora UTC de ahora
    /// y los números enteros como long, igual que al leer de Firestore. Un Incremento suma al número guardado (historia 4.11).
    /// </summary>
    public sealed class AlmacenEnMemoria : IAlmacen
    {
        readonly Dictionary<string, Dictionary<string, object>> documentos = new Dictionary<string, Dictionary<string, object>>();
        readonly List<(string ruta, Action<Resultado<Documento>> alCambiar, Escucha escucha)> escuchas =
            new List<(string, Action<Resultado<Documento>>, Escucha)>();

        /// <summary>Escrituras hechas (ruta y campos tal como llegaron), en orden.</summary>
        public List<(string ruta, IReadOnlyDictionary<string, object> campos)> Escrituras { get; } =
            new List<(string, IReadOnlyDictionary<string, object>)>();

        /// <summary>Escuchas que siguen abiertas.</summary>
        public int Escuchando => escuchas.Count + colecciones.Count;
        readonly List<(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso, Escucha escucha)> colecciones =
            new List<(string, Action<Resultado<IReadOnlyList<DocumentoConId>>>, Escucha)>();
        IReadOnlyList<DocumentoConId> VerColeccion(string ruta) => documentos.Keys
            .Where(k => k.StartsWith(ruta + "/", StringComparison.Ordinal) && k.Split('/').Length == ruta.Split('/').Length + 1)
            .Select(k => new DocumentoConId(k.Substring(ruta.Length + 1), Ver(k))).ToArray();
        // 4.9b: aquí cada cambio de PorEnviar ya avisa, así que es la misma escucha
        public IDisposable EscucharColeccionConPendientes(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar) =>
            EscucharColeccion(ruta, alCambiar);
        public IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            var escucha = new Escucha(this);
            if (!AlmacenFirestore.EsDeColeccion(ruta))
            { alCambiar(Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.NoValido)); return escucha; }
            colecciones.Add((ruta, alCambiar, escucha));
            alCambiar(Resultado<IReadOnlyList<DocumentoConId>>.Exito(VerColeccion(ruta)));
            return escucha;
        }

        /// <summary>Lo que contesta a LeerColeccionDelServidor (null: los documentos que hay; también cuenta las lecturas).</summary>
        public Func<string, Resultado<IReadOnlyList<DocumentoConId>>> ResponderLecturaServidor { get; set; }

        /// <summary>Lecturas de colección pedidas al servidor (rutas, en orden).</summary>
        public List<string> LecturasServidor { get; } = new List<string>();

        public Task<Resultado<IReadOnlyList<DocumentoConId>>> LeerColeccionDelServidor(string ruta)
        {
            LecturasServidor.Add(ruta);
            if (ResponderLecturaServidor != null) return Task.FromResult(ResponderLecturaServidor(ruta));
            if (!AlmacenFirestore.EsDeColeccion(ruta))
                return Task.FromResult(Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.NoValido));
            return Task.FromResult(Resultado<IReadOnlyList<DocumentoConId>>.Exito(VerColeccion(ruta)));
        }

        public Func<string, Resultado<Documento>> ResponderDocumentoServidor { get; set; }
        public Task<Resultado<Documento>> LeerDelServidor(string ruta) =>
            ResponderDocumentoServidor == null ? Leer(ruta) : Task.FromResult(ResponderDocumentoServidor(ruta));

        public Task<Resultado<Documento>> Leer(string ruta)
        {
            if (!AlmacenFirestore.EsDeDocumento(ruta)) return Task.FromResult(Resultado<Documento>.Fallo(ErroresServidor.NoValido));
            return Task.FromResult(Resultado<Documento>.Exito(Ver(ruta)));
        }

        /// <summary>
        /// Lo que contesta el servidor a una escritura (historia 5.1; null: la acepta al momento). Solo si sale bien se
        /// escribe y se avisa; si no, el documento se queda como estaba (como Firestore tras deshacer lo del móvil).
        /// </summary>
        public Func<string, IReadOnlyDictionary<string, object>, Task<Resultado<bool>>> ResponderEscritura { get; set; }

        public async Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos)
        {
            if (!AlmacenFirestore.EsDeDocumento(ruta) || campos == null || campos.Count == 0)
                return Resultado<bool>.Fallo(ErroresServidor.NoValido);
            if (ResponderEscritura != null)
            {
                var r = await ResponderEscritura(ruta, campos);
                if (!r.Ok) return r;
            }
            Escrituras.Add((ruta, campos));
            if (!documentos.TryGetValue(ruta, out var guardado)) documentos[ruta] = guardado = new Dictionary<string, object>();
            Juntar(guardado, campos);
            Avisar(ruta);
            return Resultado<bool>.Exito(true);
        }

        public Func<Task<Resultado<bool>>> ResponderLote { get; set; }

        public async Task<Resultado<bool>> EscribirLote(IReadOnlyList<(string ruta, IReadOnlyDictionary<string, object> campos)> escrituras)
        {
            if (escrituras == null || escrituras.Count == 0 || escrituras.Any(e =>
                !AlmacenFirestore.EsDeDocumento(e.ruta) || e.campos == null || e.campos.Count == 0))
                return Resultado<bool>.Fallo(ErroresServidor.NoValido);
            var ahora = DateTime.UtcNow;
            var preparados = escrituras.Select(e => {
                var campos = new Dictionary<string, object>();
                Juntar(campos, e.campos, ahora, sumar: false);
                return (e.ruta, campos);
            }).ToArray();
            if (ResponderLote != null)
            {
                var respuesta = await ResponderLote();
                if (!respuesta.Ok) return respuesta;
            }
            // Preparar todo antes de publicar; ninguna escucha ve medio lote.
            var nuevos = new Dictionary<string, Dictionary<string, object>>();
            foreach (var (ruta, campos) in preparados)
            {
                if (!nuevos.TryGetValue(ruta, out var copia))
                    nuevos[ruta] = copia = documentos.TryGetValue(ruta, out var previo) ? Copia(previo) : new Dictionary<string, object>();
                Juntar(copia, campos);
            }
            foreach (var par in nuevos) documentos[par.Key] = par.Value;
            Escrituras.AddRange(escrituras);
            foreach (var ruta in nuevos.Keys) Avisar(ruta);
            return Resultado<bool>.Exito(true);
        }

        public IDisposable Escuchar(string ruta, Action<Resultado<Documento>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            var escucha = new Escucha(this);
            if (!AlmacenFirestore.EsDeDocumento(ruta))
            {
                alCambiar(Resultado<Documento>.Fallo(ErroresServidor.NoValido));
                return escucha;
            }
            escuchas.Add((ruta, alCambiar, escucha));
            alCambiar(Resultado<Documento>.Exito(Ver(ruta)));
            return escucha;
        }

        /// <summary>Documentos borrados (historia 3.5), en orden.</summary>
        public List<string> Borrados { get; } = new List<string>();

        /// <summary>Veces que se ha quitado la copia del móvil (aquí no hay ninguna).</summary>
        public int CopiasOlvidadas { get; private set; }

        /// <summary>Lo que contesta al borrar (null: borra al momento); solo si sale bien se borra.</summary>
        public Func<string, Task<Resultado<bool>>> ResponderBorrar { get; set; }

        public async Task<Resultado<bool>> Borrar(string ruta)
        {
            if (!AlmacenFirestore.EsDeDocumento(ruta)) return Resultado<bool>.Fallo(ErroresServidor.NoValido);
            if (ResponderBorrar != null)
            {
                var r = await ResponderBorrar(ruta);
                if (!r.Ok) return r;
            }
            Borrados.Add(ruta);
            documentos.Remove(ruta);
            porEnviar.Remove(ruta);
            Avisar(ruta);
            return Resultado<bool>.Exito(true);
        }

        public Task<Resultado<bool>> OlvidarCopia()
        {
            CopiasOlvidadas++;
            return Task.FromResult(Resultado<bool>.Exito(true));
        }

        // 4.9b: documentos escritos en el móvil que el servidor aún no ha confirmado
        readonly HashSet<string> porEnviar = new HashSet<string>();

        /// <summary>Todo se lee como copia del móvil (DelMovil), como al abrir sin conexión; no hace nada PorEnviar.</summary>
        public bool SoloCopia { get; set; }

        /// <summary>4.9b: pone el documento como escrito en el móvil y aún por enviar (PorEnviar y DelMovil), y avisa.</summary>
        public void PonerPendiente(string ruta, IReadOnlyDictionary<string, object> campos)
        {
            if (campos == null) throw new ArgumentNullException(nameof(campos));
            var nuevo = new Dictionary<string, object>();
            Juntar(nuevo, campos);
            documentos[ruta] = nuevo;
            porEnviar.Add(ruta);
            Avisar(ruta);
        }

        /// <summary>4.9b: el servidor confirma el documento por enviar (deja de estar PorEnviar), y avisa.</summary>
        public void Confirmar(string ruta)
        {
            if (porEnviar.Remove(ruta)) Avisar(ruta);
        }

        /// <summary>Pone el documento entero (null: lo borra), como si cambiara en el servidor desde otro sitio, y avisa.</summary>
        public void Poner(string ruta, IReadOnlyDictionary<string, object> campos)
        {
            porEnviar.Remove(ruta);
            if (campos == null) documentos.Remove(ruta);
            else
            {
                var nuevo = new Dictionary<string, object>();
                Juntar(nuevo, campos);
                documentos[ruta] = nuevo;
            }
            Avisar(ruta);
        }

        Documento Ver(string ruta)
        {
            bool pendiente = porEnviar.Contains(ruta);
            return documentos.TryGetValue(ruta, out var campos)
                ? new Documento(true, Copia(campos), delMovil: SoloCopia || pendiente, porEnviar: pendiente)
                : new Documento(false, null, delMovil: SoloCopia);
        }

        void Avisar(string ruta)
        {
            foreach (var e in colecciones.ToArray())
                if (!e.escucha.Parada && ruta.StartsWith(e.ruta + "/", StringComparison.Ordinal)
                    && ruta.Split('/').Length == e.ruta.Split('/').Length + 1)
                    e.aviso(Resultado<IReadOnlyList<DocumentoConId>>.Exito(VerColeccion(e.ruta)));
            foreach (var (r, alCambiar, escucha) in escuchas.ToArray())
                if (r == ruta && !escucha.Parada) alCambiar(Resultado<Documento>.Exito(Ver(ruta)));
        }

        // sumar = false (al preparar un lote): el incremento se queda tal cual hasta juntarlo con el documento guardado
        static void Juntar(Dictionary<string, object> destino, IReadOnlyDictionary<string, object> campos, DateTime? ahora = null,
            bool sumar = true)
        {
            foreach (var par in campos)
            {
                if (par.Value is IReadOnlyDictionary<string, object> mapa)
                {
                    if (!(destino.TryGetValue(par.Key, out var antes) && antes is Dictionary<string, object> dentro))
                        destino[par.Key] = dentro = new Dictionary<string, object>();
                    Juntar(dentro, mapa, ahora, sumar);
                }
                else if (par.Value is Incremento inc)
                {
                    if (!sumar) destino[par.Key] = inc;
                    else destino[par.Key] = Sumar(destino.TryGetValue(par.Key, out var antes) ? antes : null, inc);
                }
                else destino[par.Key] = Valor(par.Value, ahora);
            }
        }

        // Como Firestore: sobre un número suma; ausente o no numérico, vale el incremento
        static object Sumar(object antes, Incremento inc) => antes switch
        {
            long n => n + inc.Cantidad,
            double d => d + inc.Cantidad,
            Incremento previo => new Incremento(previo.Cantidad + inc.Cantidad),
            _ => inc.Cantidad,
        };

        static object Valor(object valor, DateTime? ahora = null)
        {
            switch (valor)
            {
                case HoraServidor _: return ahora ?? DateTime.UtcNow;
                case int i: return (long)i;
                case short s: return (long)s;
                case float f: return (double)f;
                default: return valor;
            }
        }

        static Dictionary<string, object> Copia(Dictionary<string, object> campos)
        {
            var copia = new Dictionary<string, object>();
            foreach (var par in campos)
                copia[par.Key] = par.Value is Dictionary<string, object> mapa ? Copia(mapa) : par.Value;
            return copia;
        }

        sealed class Escucha : IDisposable
        {
            readonly AlmacenEnMemoria almacen;
            public Escucha(AlmacenEnMemoria almacen) => this.almacen = almacen;
            public bool Parada { get; private set; }

            public void Dispose()
            {
                if (Parada) return;
                Parada = true;
                almacen.escuchas.RemoveAll(e => e.escucha == this);
                almacen.colecciones.RemoveAll(e => e.escucha == this);
            }
        }
    }
}
