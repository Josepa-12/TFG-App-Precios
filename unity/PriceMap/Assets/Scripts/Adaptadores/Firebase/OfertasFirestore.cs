using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Ofertas del negocio (historia 8.4) sobre <see cref="IAlmacen"/>: <c>lugares/&lt;id&gt;/ofertas/&lt;id&gt;</c> con
    /// <c>texto</c>, <c>precioCent</c> (solo si lo hay), <c>fin</c> y <c>creado</c> (hora del servidor). Los documentos
    /// ilegibles o que no valen (texto, precio, ids) se ignoran.
    /// </summary>
    public sealed class OfertasFirestore : IOfertas
    {
        readonly IAlmacen almacen;
        public OfertasFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public static string Coleccion(string lugarId) => "lugares/" + lugarId + "/ofertas";

        public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Oferta>>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
            {
                alCambiar(Resultado<IReadOnlyList<Oferta>>.Fallo(ErroresServidor.NoValido));
                return null;
            }
            return almacen.EscucharColeccion(Coleccion(lugarId), r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<Oferta>>.Exito(Leer(r.Valor))
                : Resultado<IReadOnlyList<Oferta>>.Fallo(r.Error)));
        }

        public Task<Resultado<bool>> Publicar(string lugarId, Oferta o)
        {
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || o == null || !ReglaOferta.IdValido(o.Id))
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var campos = new Dictionary<string, object>
            {
                ["texto"] = o.Texto.Trim(), ["fin"] = o.Fin, ["creado"] = HoraServidor.Ahora,
            };
            if (o.PrecioCent.HasValue) campos["precioCent"] = o.PrecioCent.Value;
            return almacen.Escribir(Coleccion(lugarId) + "/" + o.Id, campos);
        }

        public Task<Resultado<bool>> Borrar(string lugarId, string ofertaId)
        {
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || !ReglaOferta.IdValido(ofertaId))
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Borrar(Coleccion(lugarId) + "/" + ofertaId);
        }

        static IReadOnlyList<Oferta> Leer(IReadOnlyList<DocumentoConId> documentos)
        {
            var lista = new List<Oferta>();
            if (documentos == null) return lista;
            foreach (var d in documentos)
            {
                if (d?.Documento?.Existe != true) continue;
                var o = Oferta(d.Id, d.Documento.Campos);
                if (o != null) lista.Add(o);
            }
            return lista;
        }

        /// <summary>La oferta del documento, o null si no se puede leer o no vale.</summary>
        internal static Oferta Oferta(string id, IReadOnlyDictionary<string, object> c)
        {
            if (c == null || !ReglaOferta.IdValido(id)) return null;
            if (!(c.TryGetValue("texto", out var t) && t is string texto) || texto.Trim().Length < ReglaOferta.TextoMinimo
                || texto.Length > ReglaOferta.TextoMaximo) return null;
            if (!(c.TryGetValue("fin", out var f) && f is DateTime fin)) return null;
            // Una oferta propia en cola (sin conexión) aún no tiene la hora del servidor: cuenta desde ahora. El servidor siempre la exige
            var creado = c.TryGetValue("creado", out var k) && k is DateTime hora ? hora : DateTime.UtcNow;
            int? precio = null;
            if (c.TryGetValue("precioCent", out var p) && p != null)
            {
                var cent = AportesFirestore.Entero(c, "precioCent");
                if (!(cent is int valor) || valor <= 0 || valor > ParametrosNegocio.AporteMaximoCent) return null;
                precio = valor;
            }
            return new Oferta(id, texto.Trim(), precio, fin, creado);
        }
    }
}
