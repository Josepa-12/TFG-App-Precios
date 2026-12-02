using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Lugares vigilados sobre <see cref="IAlmacen"/> (historia 7.3): «usuarios/&lt;uid&gt;/vigilados/&lt;lugarId&gt;» con
    /// <c>lugarId</c>, <c>huella</c>, <c>nombre</c> y <c>creado</c> (hora del servidor). Los documentos que no cumplen esa forma
    /// no cuentan como vigilados, pero sus ids llegan para borrarlos con la cuenta.
    /// </summary>
    public sealed class VigiladosFirestore : IVigilados
    {
        public const string Coleccion = "vigilados";
        readonly IAlmacen almacen;
        public VigiladosFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public static string RutaColeccion(string uid) => ServicioCuentas.RutaUsuario(uid) + "/" + Coleccion;
        static string Ruta(string uid, string lugarId) => RutaColeccion(uid) + "/" + lugarId;

        static bool Valido(string uid, string lugarId) =>
            !string.IsNullOrWhiteSpace(uid) && !uid.Contains("/") && !string.IsNullOrWhiteSpace(lugarId) && !lugarId.Contains("/");

        public IDisposable Escuchar(string uid, Action<Resultado<LecturaVigilados>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(uid) || uid.Contains("/"))
            {
                alCambiar(Resultado<LecturaVigilados>.Fallo(ErroresServidor.NoValido));
                return null;
            }
            return almacen.EscucharColeccion(RutaColeccion(uid), r => alCambiar(r.Ok
                ? Resultado<LecturaVigilados>.Exito(Leer(r.Valor))
                : Resultado<LecturaVigilados>.Fallo(r.Error)));
        }

        static LecturaVigilados Leer(IReadOnlyList<DocumentoConId> documentos)
        {
            var lista = new List<Vigilado>();
            var ids = new List<string>();
            foreach (var d in documentos ?? Array.Empty<DocumentoConId>())
            {
                ids.Add(d.Id);
                var c = d.Documento?.Campos;
                if (d.Documento?.Existe != true || c == null || c.Count != 4) continue;
                if (!(c.TryGetValue("lugarId", out var l) && l is string lugarId && lugarId == d.Id)) continue;
                if (!(c.TryGetValue("huella", out var h) && h is string huella)) continue;
                if (!(c.TryGetValue("nombre", out var n) && n is string nombre)) continue;
                if (!c.TryGetValue("creado", out var t)) continue;
                lista.Add(new Vigilado(lugarId, huella, nombre, t is DateTime creado ? creado : (DateTime?)null));
            }
            return new LecturaVigilados(lista, ids);
        }

        public Task<Resultado<bool>> Guardar(string uid, Vigilado vigilado)
        {
            if (vigilado == null || !Valido(uid, vigilado.LugarId)) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Escribir(Ruta(uid, vigilado.LugarId), new Dictionary<string, object>
            {
                ["lugarId"] = vigilado.LugarId, ["huella"] = vigilado.Huella, ["nombre"] = vigilado.Nombre, ["creado"] = HoraServidor.Ahora,
            });
        }

        public Task<Resultado<bool>> PonerHuella(string uid, string lugarId, string huella)
        {
            if (!Valido(uid, lugarId)) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Escribir(Ruta(uid, lugarId), new Dictionary<string, object> { ["huella"] = huella ?? "" });
        }

        public Task<Resultado<bool>> Quitar(string uid, string lugarId)
        {
            if (!Valido(uid, lugarId)) return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Borrar(Ruta(uid, lugarId));
        }
    }
}
