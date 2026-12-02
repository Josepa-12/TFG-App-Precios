using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Aportes públicos de un lugar (historia 4.10, parte 2) sobre <see cref="IAlmacen.EscucharColeccion"/>:
    /// <c>lugares/&lt;id&gt;/aportes</c> → <see cref="AportePrecio"/> (fijo con <c>importeCent</c>; tramo con
    /// <c>minCent</c>/<c>maxCent</c>, nulo o ausente = abierto; <c>creado</c>). Los documentos ilegibles se ignoran. Solo
    /// lee: no escribe nada en ningún sitio. Sin conexión, lo que haya en la copia del móvil.
    /// </summary>
    public sealed class AportesPublicosAlmacen : IAportesPublicos
    {
        readonly IAlmacen almacen;
        public AportesPublicosAlmacen(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public static string Coleccion(string lugarId) => "lugares/" + lugarId + "/aportes";

        public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
            {
                alCambiar(Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.NoValido));
                return null;
            }
            return almacen.EscucharColeccion(Coleccion(lugarId), r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<AportePrecio>>.Exito(Leer(lugarId, r.Valor))
                : Resultado<IReadOnlyList<AportePrecio>>.Fallo(r.Error)));
        }

        public async System.Threading.Tasks.Task<Resultado<IReadOnlyList<AportePrecio>>> LeerDelServidor(string lugarId)
        {
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
                return Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.NoValido);
            var r = await almacen.LeerColeccionDelServidor(Coleccion(lugarId));
            return r.Ok ? Resultado<IReadOnlyList<AportePrecio>>.Exito(Leer(lugarId, r.Valor))
                : Resultado<IReadOnlyList<AportePrecio>>.Fallo(r.Error);
        }

        static IReadOnlyList<AportePrecio> Leer(string lugarId, IReadOnlyList<DocumentoConId> documentos)
        {
            var lista = new List<AportePrecio>();
            if (documentos == null) return lista;
            foreach (var d in documentos)
            {
                if (d?.Documento?.Existe != true) continue;
                var a = Aporte(lugarId, d.Documento.Campos);
                if (a != null) lista.Add(a);
            }
            return lista;
        }

        /// <summary>El aporte del documento, o null si no se puede leer (campo que falta o de otro tipo, forma desconocida).</summary>
        internal static AportePrecio Aporte(string lugarId, IReadOnlyDictionary<string, object> c)
        {
            if (c == null) return null;
            // Las reglas exigen el mismo lugar; uno que diga otro no es de aquí
            if (c.TryGetValue("lugarId", out var l) && !(l is string lugar && lugar == lugarId)) return null;
            if (!(c.TryGetValue("conceptoId", out var k) && k is string concepto) || string.IsNullOrWhiteSpace(concepto)) return null;
            if (!(c.TryGetValue("creado", out var t) && t is DateTime creado)) return null;
            string forma = c.TryGetValue("forma", out var f) ? f as string : null;
            if (forma == "fijo")
                return AportesFirestore.Entero(c, "importeCent") is int importe ? AportePrecio.Fijo(concepto, importe, creado) : null;
            if (forma == "tramo")
            {
                if (!(AportesFirestore.Entero(c, "minCent") is int min)) return null;
                // Tramo abierto: maxCent nulo o sin la clave; si lo hay, entero
                bool abierto = !c.TryGetValue("maxCent", out var m) || m == null;
                int? max = abierto ? null : AportesFirestore.Entero(c, "maxCent");
                if (!abierto && max == null) return null;
                return AportePrecio.Tramo(concepto, min, max, creado);
            }
            return null;
        }
    }
}
