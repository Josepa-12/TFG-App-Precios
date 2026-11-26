using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Adaptadores.Firebase
{
    public sealed class VisitasAlmacen : IVisitas
    {
        readonly IAlmacen almacen;
        public VisitasAlmacen(IAlmacen almacen) { this.almacen = almacen; }
        public IDisposable Escuchar(string uid, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar) =>
            almacen.EscucharColeccion(ServicioVisitas.Coleccion(uid), alCambiar);
        public async Task<Resultado<bool>> Crear(string uid, Visita visita)
        {
            string ruta = ServicioCuentas.RutaUsuario(uid) + "/visitas/" + visita.Id;
            var lectura = await almacen.Leer(ruta);
            if (!lectura.Ok) return Resultado<bool>.Fallo(lectura.Error);
            // Una copia local no confirma una escritura que podría seguir pendiente.
            if (lectura.Valor.Existe)
                return lectura.Valor.DelMovil ? Resultado<bool>.Fallo(ErroresServidor.SinConexion)
                    : Resultado<bool>.Exito(false);
            return await almacen.Escribir(ruta, new Dictionary<string, object>
            {
                ["lugarId"] = visita.LugarId, ["creado"] = HoraServidor.Ahora,
                ["aporteHecho"] = false, ["estado"] = Visita.Texto(visita.Estado)
            });
        }
        // Merge de solo «estado»: la visita ya existe (si no, las reglas rechazan crearla así)
        public Task<Resultado<bool>> CambiarEstado(string uid, string visitaId, EstadoVisita estado) =>
            almacen.Escribir(ServicioVisitas.Coleccion(uid) + "/" + visitaId,
                new Dictionary<string, object> { ["estado"] = Visita.Texto(estado) });
    }
}
