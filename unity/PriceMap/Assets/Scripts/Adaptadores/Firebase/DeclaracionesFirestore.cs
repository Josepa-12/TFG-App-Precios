using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Declaraciones del negocio (historia 8.3) sobre <see cref="IAlmacen"/>: <c>lugares/&lt;id&gt;/declaraciones/&lt;conceptoId&gt;</c>,
    /// un documento por concepto con <c>area, nombre, unidad, forma</c> (fijo, desde, rango o consultar), <c>importeCent</c>,
    /// <c>minCent</c>/<c>maxCent</c>, <c>consultar</c>, <c>variantes</c> y <c>actualizado</c>. Siempre se escriben todas las claves
    /// (las que no valen, en null): Escribir junta los campos con los que ya había. Los documentos ilegibles o que no valen
    /// (ReglaDeclaracion.Validar) se ignoran.
    /// </summary>
    public sealed class DeclaracionesFirestore : IDeclaraciones
    {
        readonly IAlmacen almacen;
        public DeclaracionesFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public static string Coleccion(string lugarId) => "lugares/" + lugarId + "/declaraciones";
        static string Ruta(string lugarId, string conceptoId) => Coleccion(lugarId) + "/" + conceptoId;

        public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> alCambiar)
        {
            if (alCambiar == null) throw new ArgumentNullException(nameof(alCambiar));
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/"))
            {
                alCambiar(Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.NoValido));
                return null;
            }
            return almacen.EscucharColeccion(Coleccion(lugarId), r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Leer(r.Valor))
                : Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(r.Error)));
        }

        public Task<Resultado<bool>> Guardar(string lugarId, ConceptoDeclarado c)
        {
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || c == null || string.IsNullOrWhiteSpace(c.Id) || c.Id.Contains("/"))
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            var variantes = new List<object>(c.Variantes.Count);
            foreach (var v in c.Variantes) variantes.Add(Variante(v));
            var campos = new Dictionary<string, object>
            {
                ["area"] = Recortar(c.Area, ParametrosNegocio.DeclaracionAreaMaxima), ["nombre"] = Recortar(c.Nombre, ParametrosNegocio.DeclaracionNombreMaximo),
                ["unidad"] = Recortar(c.Unidad, ParametrosNegocio.DeclaracionUnidadMaxima),
                ["variantes"] = variantes, ["actualizado"] = HoraServidor.Ahora,
            };
            Precio(campos, c.Forma, c.ImporteCent, c.MaxCent);
            return almacen.Escribir(Ruta(lugarId, c.Id), campos);
        }

        // Lo heredado de la web (nombre, área, unidad) puede pasar de los límites de las reglas: se recorta en vez de fallar sin aviso
        static string Recortar(string texto, int maximo)
        {
            texto = (texto ?? "").Trim();
            return texto.Length > maximo ? texto.Substring(0, maximo).TrimEnd() : texto;
        }

        public Task<Resultado<bool>> Borrar(string lugarId, string conceptoId)
        {
            if (string.IsNullOrWhiteSpace(lugarId) || lugarId.Contains("/") || string.IsNullOrWhiteSpace(conceptoId) || conceptoId.Contains("/"))
                return Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.NoValido));
            return almacen.Borrar(Ruta(lugarId, conceptoId));
        }

        static void Precio(Dictionary<string, object> campos, FormaDeclarada forma, int importe, int max)
        {
            campos["forma"] = ReglaDeclaracion.Clave(forma);
            campos["importeCent"] = forma == FormaDeclarada.Fijo || forma == FormaDeclarada.Desde ? (object)importe : null;
            campos["minCent"] = forma == FormaDeclarada.Rango ? (object)importe : null;
            campos["maxCent"] = forma == FormaDeclarada.Rango ? (object)max : null;
            campos["consultar"] = forma == FormaDeclarada.Consultar;
        }

        static Dictionary<string, object> Variante(VarianteDeclarada v)
        {
            var dias = new List<object>();
            if (v.Tipo == TipoCondicion.Dia) foreach (var d in v.Dias) dias.Add(Iso(d));
            var condicion = new Dictionary<string, object>
            {
                ["tipo"] = v.Tipo == TipoCondicion.Horario ? "horario" : v.Tipo == TipoCondicion.Dia ? "dia" : "cliente",
                ["desde"] = v.Tipo == TipoCondicion.Horario ? (object)v.DesdeMinutos : null,
                ["hasta"] = v.Tipo == TipoCondicion.Horario ? (object)v.HastaMinutos : null,
                ["dias"] = dias,
                ["tipoCliente"] = v.Tipo == TipoCondicion.TipoCliente ? v.TipoCliente.Trim() : "",
            };
            var mapa = new Dictionary<string, object> { ["id"] = v.Id, ["condicion"] = condicion };
            Precio(mapa, v.Forma, v.ImporteCent, v.MaxCent);
            mapa.Remove("consultar");
            return mapa;
        }

        // Lunes = 1 … domingo = 7
        static int Iso(DayOfWeek d) => d == DayOfWeek.Sunday ? 7 : (int)d;
        static DayOfWeek DeIso(int n) => n == 7 ? DayOfWeek.Sunday : (DayOfWeek)n;

        static IReadOnlyList<ConceptoDeclarado> Leer(IReadOnlyList<DocumentoConId> documentos)
        {
            var lista = new List<ConceptoDeclarado>();
            if (documentos == null) return lista;
            foreach (var d in documentos)
            {
                if (d?.Documento?.Existe != true) continue;
                var c = Concepto(d.Id, d.Documento.Campos);
                if (c != null) lista.Add(c);
            }
            return lista;
        }

        /// <summary>El concepto del documento, o null si no se puede leer o no vale.</summary>
        internal static ConceptoDeclarado Concepto(string id, IReadOnlyDictionary<string, object> c)
        {
            if (c == null || string.IsNullOrWhiteSpace(id)) return null;
            if (!(c.TryGetValue("nombre", out var n) && n is string nombre)) return null;
            if (!(c.TryGetValue("actualizado", out var t) && t is DateTime fecha)) return null;
            var concepto = new ConceptoDeclarado
            {
                Id = id, Nombre = nombre, Actualizado = fecha,
                Area = c.TryGetValue("area", out var a) && a is string area ? area : "",
                Unidad = c.TryGetValue("unidad", out var u) && u is string unidad ? unidad : "",
            };
            if (!LeerPrecio(c, out var forma, out var importe, out var max)) return null;
            concepto.Forma = forma; concepto.ImporteCent = importe; concepto.MaxCent = max;
            if (c.TryGetValue("variantes", out var vs) && vs != null)
            {
                if (!(vs is System.Collections.IEnumerable lista)) return null;
                foreach (var o in lista)
                {
                    var v = LeerVariante(o as IReadOnlyDictionary<string, object>);
                    if (v == null) return null;
                    concepto.Variantes.Add(v);
                }
            }
            return ReglaDeclaracion.Validar(concepto, null, false).Count == 0 ? concepto : null;
        }

        static bool LeerPrecio(IReadOnlyDictionary<string, object> c, out FormaDeclarada forma, out int importe, out int max)
        {
            forma = FormaDeclarada.Fijo; importe = 0; max = 0;
            var clave = c.TryGetValue("forma", out var f) ? f as string : null;
            if (!(ReglaDeclaracion.DeClave(clave) is FormaDeclarada leida)) return false;
            forma = leida;
            switch (forma)
            {
                case FormaDeclarada.Consultar: return true;
                case FormaDeclarada.Rango:
                    if (!(AportesFirestore.Entero(c, "minCent") is int min) || !(AportesFirestore.Entero(c, "maxCent") is int tope)) return false;
                    importe = min; max = tope; return true;
                default:
                    if (!(AportesFirestore.Entero(c, "importeCent") is int cent)) return false;
                    importe = cent; return true;
            }
        }

        static VarianteDeclarada LeerVariante(IReadOnlyDictionary<string, object> m)
        {
            if (m == null || !(m.TryGetValue("id", out var i) && i is string id) || string.IsNullOrWhiteSpace(id)) return null;
            if (!(m.TryGetValue("condicion", out var co) && co is IReadOnlyDictionary<string, object> cond)) return null;
            var v = new VarianteDeclarada { Id = id };
            var tipo = cond.TryGetValue("tipo", out var t) ? t as string : null;
            if (tipo == "horario")
            {
                if (!(AportesFirestore.Entero(cond, "desde") is int desde) || !(AportesFirestore.Entero(cond, "hasta") is int hasta)) return null;
                v.Tipo = TipoCondicion.Horario; v.DesdeMinutos = desde; v.HastaMinutos = hasta;
            }
            else if (tipo == "dia")
            {
                v.Tipo = TipoCondicion.Dia;
                if (!(cond.TryGetValue("dias", out var ds) && ds is System.Collections.IEnumerable dias)) return null;
                foreach (var d in dias)
                {
                    int n;
                    if (d is int e && e >= 1 && e <= 7) n = e;
                    else if (d is long l && l >= 1 && l <= 7) n = (int)l;
                    else if (d is double x && x >= 1 && x <= 7 && x == Math.Floor(x)) n = (int)x;
                    else return null;
                    if (!v.Dias.Contains(DeIso(n))) v.Dias.Add(DeIso(n));
                }
            }
            else if (tipo == "cliente")
            {
                v.Tipo = TipoCondicion.TipoCliente;
                v.TipoCliente = cond.TryGetValue("tipoCliente", out var tc) && tc is string cliente ? cliente : "";
            }
            else return null;
            if (!LeerPrecio(m, out var forma, out var importe, out var max)) return null;
            v.Forma = forma; v.ImporteCent = importe; v.MaxCent = max;
            return v;
        }
    }
}
