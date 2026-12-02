using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Avisos públicos de un lugar (historia 7.2) sobre <see cref="IAlmacen.EscucharColeccion"/>:
    /// <c>lugares/&lt;id&gt;/avisos</c> → <see cref="Aviso"/> (<c>conceptoId</c>, <c>tipo</c>, <c>peso</c>, <c>creado</c>; el
    /// id del documento es el del aviso). Los documentos ilegibles o sin hora del servidor se ignoran. Solo lee.
    /// </summary>
    public sealed class AvisosPublicosAlmacen : IAvisosPublicos
    {
        readonly IAlmacen almacen;
        public AvisosPublicosAlmacen(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public static string Coleccion(string lugarId) => "lugares/" + lugarId + "/avisos";

        public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Aviso>>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
            {
                alCambiar(Resultado<IReadOnlyList<Aviso>>.Fallo(ErroresServidor.NoValido));
                return null;
            }
            return almacen.EscucharColeccion(Coleccion(lugarId), r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<Aviso>>.Exito(Leer(lugarId, r.Valor))
                : Resultado<IReadOnlyList<Aviso>>.Fallo(r.Error)));
        }

        static IReadOnlyList<Aviso> Leer(string lugarId, IReadOnlyList<DocumentoConId> documentos)
        {
            var lista = new List<Aviso>();
            if (documentos == null) return lista;
            foreach (var d in documentos)
            {
                if (d?.Documento?.Existe != true) continue;
                var a = Aviso(lugarId, d.Id, d.Documento.Campos);
                if (a != null) lista.Add(a);
            }
            return lista;
        }

        /// <summary>El aviso del documento, o null si no se puede leer (campo que falta o de otro tipo, motivo desconocido).</summary>
        internal static Aviso Aviso(string lugarId, string id, IReadOnlyDictionary<string, object> c)
        {
            if (c == null) return null;
            if (c.TryGetValue("lugarId", out var l) && !(l is string lugar && lugar == lugarId)) return null;
            if (!(c.TryGetValue("conceptoId", out var k) && k is string concepto)) return null;
            if (!(c.TryGetValue("tipo", out var t) && t is string texto && TiposAviso.Leer(texto) is TipoAviso tipo)) return null;
            if (!(c.TryGetValue("creado", out var f) && f is DateTime creado)) return null;
            if (!c.TryGetValue("peso", out var p)) return null;
            double peso;
            if (p is double d) peso = d;
            else if (p is long n) peso = n;
            else if (p is int i) peso = i;
            else return null;
            try { return new Aviso(lugarId, concepto, tipo, peso, creado, id); }
            catch (ArgumentException) { return null; } // peso, ids o «*» que no valen
        }
    }
}
