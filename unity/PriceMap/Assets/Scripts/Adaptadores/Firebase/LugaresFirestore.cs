using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
namespace PriceMap.Adaptadores.Firebase
{
    /// <summary>
    /// Locales dados de alta en <c>lugares/&lt;id&gt;</c> (historia 8.2a): el lote de alta (lugar sin correo, propiedad pendiente, espejo
    /// del dueño con el correo y contador <c>altas</c> con su <c>altaId</c>) y la escucha de la colección. Los documentos que no cumplen ReglaAlta se ignoran.
    /// </summary>
    public sealed class LugaresFirestore : IAltas
    {
        public const string Coleccion = ServicioAltas.Coleccion;
        readonly IAlmacen almacen;
        public LugaresFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }

        public Task<Resultado<bool>> Crear(string uid, LugarAlta alta, string correo)
        {
            var l = alta.Lugar;
            return almacen.EscribirLote(new (string ruta, IReadOnlyDictionary<string, object> campos)[] {
                (Coleccion + "/" + l.Id, new Dictionary<string, object> {
                    ["nombre"] = l.Nombre, ["tipo"] = l.Tipo, ["plantilla"] = ReglaAlta.Clave(l.Plantilla),
                    ["lat"] = l.Posicion.Latitud, ["lon"] = l.Posicion.Longitud, ["direccion"] = l.Direccion,
                    ["dueno"] = uid, ["creado"] = HoraServidor.Ahora }),
                ("propiedad/" + l.Id, new Dictionary<string, object> { ["uid"] = uid, ["estado"] = "pendiente", ["creado"] = HoraServidor.Ahora }),
                (ServicioNegocio.Coleccion(uid) + "/" + l.Id, new Dictionary<string, object> { ["lugarId"] = l.Id, ["email"] = correo, ["creado"] = HoraServidor.Ahora }),
                (ServicioCuentas.RutaUsuario(uid), new Dictionary<string, object> { ["altas"] = new Incremento(1), ["altaId"] = l.Id }),
            });
        }

        public IDisposable Escuchar(Action<Resultado<IReadOnlyList<LugarAlta>>> alCambiar) =>
            almacen.EscucharColeccion(Coleccion, r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<LugarAlta>>.Exito(r.Valor.Select(Leer).Where(a => a != null).ToArray())
                : Resultado<IReadOnlyList<LugarAlta>>.Fallo(r.Error)));

        static LugarAlta Leer(DocumentoConId d)
        {
            if (d?.Documento == null || !d.Documento.Existe || !ReglaAlta.EsIdAlta(d.Id)) return null;
            var c = d.Documento.Campos;
            if (!(c.TryGetValue("nombre", out var n) && n is string nombre) ||
                !(c.TryGetValue("tipo", out var t) && t is string tipo) ||
                !(c.TryGetValue("plantilla", out var p) && p is string clave) ||
                !(c.TryGetValue("dueno", out var u) && u is string dueno) ||
                !c.TryGetValue("lat", out var la) || !c.TryGetValue("lon", out var lo)) return null;
            if (!Numero(la, out var lat) || !Numero(lo, out var lon)) return null;
            string direccion = c.TryGetValue("direccion", out var di) && di is string s ? s : "";
            var plantilla = ReglaAlta.PlantillaDe(tipo);
            if (plantilla == null || ReglaAlta.DeClave(clave) != plantilla) return null;
            var posicion = new Coordenada(lat, lon);
            if (!ReglaAlta.EnZona(posicion) || nombre.Trim().Length < ReglaAlta.NombreMinimo || nombre.Length > ReglaAlta.NombreMaximo) return null;
            return new LugarAlta(new Lugar(d.Id, nombre, tipo, plantilla.Value, posicion, direccion), dueno);
        }

        static bool Numero(object v, out double n)
        {
            if (v is double d) { n = d; return !double.IsNaN(d) && !double.IsInfinity(d); }
            if (v is long l) { n = l; return true; }
            n = 0; return false;
        }
    }
}
