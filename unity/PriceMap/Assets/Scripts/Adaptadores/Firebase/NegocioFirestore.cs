using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
namespace PriceMap.Adaptadores.Firebase
{
    public sealed class NegocioFirestore : INegocio
    {
        readonly IAlmacen almacen;
        public NegocioFirestore(IAlmacen almacen) { this.almacen = almacen ?? throw new ArgumentNullException(nameof(almacen)); }
        async Task<Resultado<Documento>> Leer(string ruta)
        {
            var r = await almacen.LeerDelServidor(ruta);
            return r.Ok && (r.Valor.DelMovil || r.Valor.PorEnviar)
                ? Resultado<Documento>.Fallo(ErroresServidor.SinConexion) : r;
        }
        public async Task<Resultado<Propiedad>> De(string lugarId)
        {
            var r = await Leer("propiedad/" + lugarId);
            if (!r.Ok) return Resultado<Propiedad>.Fallo(r.Error);
            if (!r.Valor.Existe) return Resultado<Propiedad>.Exito(null);
            var c = r.Valor.Campos;
            if (!c.TryGetValue("uid", out var u) || !(u is string uid) ||
                !c.TryGetValue("estado", out var e) || !(e is string estado) ||
                (estado != "verificada" && estado != "pendiente")) return Resultado<Propiedad>.Fallo(ErroresServidor.NoValido);
            return Resultado<Propiedad>.Exito(new Propiedad(uid, estado == "verificada" ? EstadoPropiedad.Verificada : EstadoPropiedad.Pendiente));
        }
        public async Task<Resultado<string>> Contacto(string lugarId)
        {
            var r = await Leer("contactosLugares/" + lugarId);
            if (!r.Ok) return Resultado<string>.Fallo(r.Error);
            if (!r.Valor.Existe || r.Valor.Campos == null) return Resultado<string>.Exito(null);
            return Resultado<string>.Exito(r.Valor.Campos.TryGetValue("email", out var e) ? e as string : null);
        }
        public Task<Resultado<bool>> Crear(string uid, string lugarId, EstadoPropiedad estado) => almacen.EscribirLote(
            new (string ruta, IReadOnlyDictionary<string, object> campos)[] {
                ("propiedad/" + lugarId, new Dictionary<string, object> { ["uid"] = uid,
                    ["estado"] = estado == EstadoPropiedad.Verificada ? "verificada" : "pendiente", ["creado"] = HoraServidor.Ahora }),
                (ServicioNegocio.Coleccion(uid) + "/" + lugarId, new Dictionary<string, object> { ["lugarId"] = lugarId, ["creado"] = HoraServidor.Ahora })
            });
        public Task<Resultado<bool>> Promover(string lugarId) => almacen.Escribir("propiedad/" + lugarId,
            new Dictionary<string, object> { ["estado"] = "verificada" });
        public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<string>>> alCambiar) =>
            almacen.EscucharColeccion(ServicioNegocio.Coleccion(uid), r => alCambiar(r.Ok
                ? Resultado<IReadOnlyList<string>>.Exito(r.Valor.Select(d => d.Id).ToArray())
                : Resultado<IReadOnlyList<string>>.Fallo(r.Error)));
    }
}
