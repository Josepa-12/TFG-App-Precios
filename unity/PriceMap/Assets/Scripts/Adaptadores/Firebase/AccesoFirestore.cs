using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Firebase.Firestore;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>Firestore de verdad. No se usa hasta que InicioFirebase está Listo.</summary>
    internal sealed class AccesoFirestore : IAccesoFirestore
    {
        static DocumentReference Referencia(string ruta) => FirebaseFirestore.DefaultInstance.Document(ruta);

        public async Task<Documento> LeerDelServidor(string ruta)
        {
            try { return Leido(await Referencia(ruta).GetSnapshotAsync(Source.Server)); }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task<Documento> Leer(string ruta)
        {
            try { return Leido(await Referencia(ruta).GetSnapshotAsync()); }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task<IReadOnlyList<DocumentoConId>> LeerColeccionDelServidor(string ruta)
        {
            try
            {
                var foto = await FirebaseFirestore.DefaultInstance.Collection(ruta).GetSnapshotAsync(Source.Server);
                return foto.Documents.Select(d => new DocumentoConId(d.Id, Leido(d))).ToArray();
            }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task EscribirLote(IReadOnlyList<(string ruta, IReadOnlyDictionary<string, object> campos)> escrituras)
        {
            try
            {
                var lote = FirebaseFirestore.DefaultInstance.StartBatch();
                foreach (var (ruta, campos) in escrituras)
                    lote.Set(Referencia(ruta), ValoresFirestore.Mapa(campos), SetOptions.MergeAll);
                await lote.CommitAsync();
            }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task Agregar(string coleccion, IReadOnlyDictionary<string, object> campos)
        {
            try { await FirebaseFirestore.DefaultInstance.Collection(coleccion).AddAsync(ValoresFirestore.Mapa(campos)); }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task Escribir(string ruta, IReadOnlyDictionary<string, object> campos)
        {
            try { await Referencia(ruta).SetAsync(ValoresFirestore.Mapa(campos), SetOptions.MergeAll); }
            catch (Exception e) { throw Traducido(e); }
        }

        public IDisposable Escuchar(string ruta, Action<Documento> alCambiar, Action<Exception> alFallar)
        {
            // Con los cambios de origen: así se sabe cuándo el servidor confirma lo que se leyó del móvil
            try
            {
                var registro = Referencia(ruta).Listen(MetadataChanges.Include, foto =>
                {
                    Documento leido;
                    try { leido = Leido(foto); }
                    catch (Exception e) { alFallar(Traducido(e)); return; }
                    alCambiar(leido);
                });
                registro.ListenerTask.ContinueWith(t => alFallar(Traducido(t.Exception)),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                return registro;
            }
            catch (Exception e) { throw Traducido(e); }
        }

        public IDisposable EscucharColeccion(string ruta, Action<IReadOnlyList<DocumentoConId>> alCambiar, Action<Exception> alFallar) =>
            EscucharColeccion(ruta, MetadataChanges.Exclude, alCambiar, alFallar);

        // 4.9b: así también avisa cuando el servidor confirma un documento que estaba por enviar
        public IDisposable EscucharColeccionConPendientes(string ruta, Action<IReadOnlyList<DocumentoConId>> alCambiar, Action<Exception> alFallar) =>
            EscucharColeccion(ruta, MetadataChanges.Include, alCambiar, alFallar);

        static IDisposable EscucharColeccion(string ruta, MetadataChanges metadatos, Action<IReadOnlyList<DocumentoConId>> alCambiar, Action<Exception> alFallar)
        {
            try
            {
                var registro = FirebaseFirestore.DefaultInstance.Collection(ruta).Listen(metadatos, foto =>
                {
                    IReadOnlyList<DocumentoConId> documentos;
                    try { documentos = foto.Documents.Select(d => new DocumentoConId(d.Id, Leido(d))).ToArray(); }
                    catch (Exception e) { alFallar(Traducido(e)); return; }
                    alCambiar(documentos);
                });
                registro.ListenerTask.ContinueWith(t => alFallar(Traducido(t.Exception)),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                return registro;
            }
            catch (Exception e) { throw Traducido(e); }
        }

        public async Task Borrar(string ruta)
        {
            try { await Referencia(ruta).DeleteAsync(); }
            catch (Exception e) { throw Traducido(e); }
        }

        // ClearPersistenceAsync solo vale con la instancia parada: tras TerminateAsync. La siguiente que se pida (otra
        // instancia) se prepara con la misma copia en el móvil que al principio (PreparacionFirebase)
        public async Task OlvidarCopia()
        {
            bool parada = false;
            try
            {
                var instancia = FirebaseFirestore.DefaultInstance;
                await instancia.TerminateAsync();
                parada = true;
                await instancia.ClearPersistenceAsync();
            }
            catch (Exception e) { throw Traducido(e); }
            finally
            {
                // Sin parar, la instancia sigue en uso: sus ajustes ya no se pueden tocar (y taparía el error de verdad)
                if (parada) PrepararOtra();
            }
        }

        // La instancia nueva, con la misma copia en el móvil que al prepararse
        static void PrepararOtra()
        {
            var ajustes = FirebaseFirestore.DefaultInstance.Settings;
            ajustes.PersistenceEnabled = true;
            ajustes.CacheSizeBytes = PreparacionFirebase.BytesCopia;
        }

        static Documento Leido(DocumentSnapshot foto) => new Documento(foto.Exists,
            // La hora del servidor que aún no ha llegado, estimada (AD-12)
            foto.Exists ? ValoresFirestore.Campos(foto.ToDictionary(ServerTimestampBehavior.Estimate)) : null,
            foto.Metadata.IsFromCache || foto.Metadata.HasPendingWrites,
            porEnviar: foto.Metadata.HasPendingWrites);

        internal static Exception Traducido(Exception e)
        {
            var causas = e is AggregateException varias ? varias.Flatten().InnerExceptions : (IEnumerable<Exception>)new[] { e };
            var firestore = causas.OfType<FirestoreException>().FirstOrDefault();
            return firestore != null ? new FalloFirestore((int)firestore.ErrorCode, firestore) : e;
        }
    }
}
