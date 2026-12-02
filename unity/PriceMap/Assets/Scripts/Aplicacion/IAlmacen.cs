using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de los datos en la nube (historia 3.2), con su copia en el móvil para cuando no hay conexión (AD-8). Las rutas
    /// son de documento («usuarios/abc»). Los fallos llegan con un código de ErroresServidor, nunca como excepción, y todo
    /// responde en el hilo principal. Si el servidor no está Listo, falla con NoDisponible.
    /// Valores de los campos: texto, número (int, long, float, double), bool, DateTime (UTC), HoraServidor, Incremento, null,
    /// listas y mapas de lo anterior (en las listas, ni HoraServidor, ni Incremento, ni otra lista); al leer, los números
    /// llegan como long o double.
    /// </summary>
    public interface IAlmacen
    {
        /// <summary>Lee el documento: del servidor y, sin conexión, del móvil (sin conexión y sin copia, SinConexion).</summary>
        Task<Resultado<Documento>> Leer(string ruta);
        Task<Resultado<Documento>> LeerDelServidor(string ruta) =>
            Task.FromResult(Resultado<Documento>.Fallo(ErroresServidor.NoDisponible));
        /// <summary>Avisa con los documentos de la colección y sus cambios hasta Dispose; tras un fallo deja de avisar.</summary>
        IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar);
        /// <summary>
        /// 4.9b: como EscucharColeccion, pero también avisa cuando solo cambian los metadatos (un documento PorEnviar que el
        /// servidor confirma). Por defecto, la escucha normal.
        /// </summary>
        IDisposable EscucharColeccionConPendientes(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar) =>
            EscucharColeccion(ruta, alCambiar);

        /// <summary>
        /// Escribe solo esos campos y deja los demás como están (crea el documento si no existe). Los mapas también se juntan:
        /// las claves que no van se quedan como estaban. Se guarda en el móvil y se
        /// ve al momento al leer y al escuchar; la tarea acaba cuando lo confirma el servidor, así que sin conexión no
        /// acaba hasta que vuelve: no hay que esperarla para seguir.
        /// </summary>
        /// <summary>
        /// Lee los documentos de una colección una sola vez, preguntando al servidor (nunca la copia del móvil): sin conexión,
        /// <see cref="ErroresServidor.SinConexion"/> (historia 7.3). Por defecto no está disponible.
        /// </summary>
        Task<Resultado<IReadOnlyList<DocumentoConId>>> LeerColeccionDelServidor(string ruta) =>
            Task.FromResult(Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.NoDisponible));

        Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos);

        /// <summary>Escrituras merge atómicas; termina al confirmar el servidor.</summary>
        Task<Resultado<bool>> EscribirLote(IReadOnlyList<(string ruta, IReadOnlyDictionary<string, object> campos)> escrituras) =>
            Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoDisponible));

        /// <summary>
        /// Avisa con el documento de ahora y con cada cambio, hasta que se llame a Dispose. Tras un fallo ya no avisa más.
        /// Un fallo inmediato puede avisar antes de que Escuchar devuelva.
        /// </summary>
        IDisposable Escuchar(string ruta, Action<Resultado<Documento>> alCambiar);

        /// <summary>
        /// Borra el documento (historia 3.5: al borrar la cuenta). Como Escribir, se ve al momento y la tarea acaba cuando lo
        /// confirma el servidor. Las subcolecciones no se borran con él.
        /// </summary>
        Task<Resultado<bool>> Borrar(string ruta);

        /// <summary>
        /// Quita la copia del móvil (historia 3.5: al cerrar sesión o borrar la cuenta). Lo que aún no había llegado al
        /// servidor se pierde. Hay que llamarlo sin nada escuchando.
        /// </summary>
        Task<Resultado<bool>> OlvidarCopia();
    }

    /// <summary>Un documento de una colección con su identificador.</summary>
    public sealed class DocumentoConId
    {
        public string Id { get; }
        public Documento Documento { get; }
        public DocumentoConId(string id, Documento documento) { Id = id; Documento = documento; }
    }

    /// <summary>Un documento tal como está ahora (historia 3.2).</summary>
    public sealed class Documento
    {
        static readonly IReadOnlyDictionary<string, object> SinCampos = new Dictionary<string, object>();

        public Documento(bool existe, IReadOnlyDictionary<string, object> campos, bool delMovil, bool porEnviar = false)
        {
            Existe = existe;
            Campos = campos ?? SinCampos;
            DelMovil = delMovil;
            PorEnviar = porEnviar;
        }

        /// <summary>Con DelMovil, que no exista solo quiere decir que no hay copia: en el servidor puede estar.</summary>
        public bool Existe { get; }
        /// <summary>Vacío si no existe.</summary>
        public IReadOnlyDictionary<string, object> Campos { get; }
        /// <summary>Viene de la copia del móvil o tiene cambios del móvil sin confirmar con el servidor.</summary>
        public bool DelMovil { get; }
        /// <summary>
        /// 4.9b: tiene escrituras del móvil que el servidor aún no ha confirmado (HasPendingWrites). A diferencia de DelMovil,
        /// leer sin conexión de la copia no basta para que sea verdad.
        /// </summary>
        public bool PorEnviar { get; }
    }

    /// <summary>Valor de un campo que pone el servidor: su hora al escribir («creado»).</summary>
    public sealed class HoraServidor
    {
        public static readonly HoraServidor Ahora = new HoraServidor();
        HoraServidor() { }
    }

    /// <summary>
    /// Valor de un campo que suma el servidor al que ya tiene (historia 4.11: monedas y XP), de forma atómica; un campo
    /// ausente o que no es un número cuenta como 0. No vale dentro de una lista.
    /// </summary>
    public sealed class Incremento
    {
        public long Cantidad { get; }
        public Incremento(long cantidad) { Cantidad = cantidad; }
        public override string ToString() => "+" + Cantidad;
    }

    /// <summary>Códigos de error del servidor (Resultado.Error); la UI los traduce a texto.</summary>
    public static class ErroresServidor
    {
        /// <summary>El servidor no está Listo (IServidor).</summary>
        public const string NoDisponible = "servidor-no-disponible";
        public const string SinConexion = "sin-conexion";
        /// <summary>Las reglas no lo permiten o no hay sesión.</summary>
        public const string SinPermiso = "sin-permiso";
        /// <summary>Se ha agotado la cuota gratuita.</summary>
        public const string CuotaAgotada = "cuota-agotada";
        /// <summary>Ruta o campos que no se pueden usar.</summary>
        public const string NoValido = "no-valido";
        public const string NoEncontrado = "no-encontrado";
        public const string Desconocido = "desconocido";
    }
}
