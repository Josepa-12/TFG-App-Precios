using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
namespace PriceMap.Adaptadores.Firebase
{
    public sealed class SitiosFirestore : ISitios
    {
        readonly IAlmacen almacen;
        public SitiosFirestore(IAlmacen almacen) { this.almacen = almacen; }
        public Task<Resultado<bool>> Crear(string uid, Sitio sitio, string dia)
        {
            var l = sitio.Lugar; var u = ServicioCuentas.RutaUsuario(uid);
            return almacen.EscribirLote(new (string, IReadOnlyDictionary<string, object>)[] {
                ("lugares/" + l.Id, new Dictionary<string, object> { ["nombre"] = l.Nombre, ["tipo"] = l.Tipo,
                    ["plantilla"] = ReglaAlta.Clave(l.Plantilla), ["lat"] = l.Posicion.Latitud, ["lon"] = l.Posicion.Longitud,
                    ["direccion"] = l.Direccion, ["creado"] = HoraServidor.Ahora, ["confirmado"] = sitio.Confirmado, ["si"] = 0, ["no"] = 0 }),
                (u + "/sitios/" + l.Id, new Dictionary<string, object> { ["creado"] = HoraServidor.Ahora, ["dia"] = dia, ["premiado"] = false }),
                (u, new Dictionary<string, object> { ["sitios"] = new Incremento(1), ["sitioId"] = l.Id }),
                (u + "/sitiosDia/" + dia, new Dictionary<string, object> { ["n"] = new Incremento(1), ["sitioId"] = l.Id }) });
        }
        public Task<Resultado<bool>> Votar(string uid, string lugarId, bool existe)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 20), voto = existe ? "si" : "no";
            return almacen.EscribirLote(new (string, IReadOnlyDictionary<string, object>)[] {
                ("lugares/" + lugarId + "/votos/" + id, new Dictionary<string, object> { ["voto"] = voto, ["creado"] = HoraServidor.Ahora }),
                (ServicioCuentas.RutaUsuario(uid) + "/votos/" + lugarId, new Dictionary<string, object> { ["votoId"] = id, ["voto"] = voto, ["creado"] = HoraServidor.Ahora }),
                ("lugares/" + lugarId, new Dictionary<string, object> { [voto] = new Incremento(1) }) });
        }
        public Task<Resultado<bool>> Premiar(string uid, string lugarId)
        {
            var premio = ReglaRecompensa.Pionero(); var u = ServicioCuentas.RutaUsuario(uid);
            return almacen.EscribirLote(new (string, IReadOnlyDictionary<string, object>)[] {
                (u + "/sitios/" + lugarId, new Dictionary<string, object> { ["premiado"] = true }),
                (u, new Dictionary<string, object> { ["monedas"] = new Incremento(premio.Monedas), ["xp"] = new Incremento(premio.Xp),
                    ["recompensaColeccion"] = "sitios", ["recompensaId"] = lugarId }) });
        }
        public IDisposable Escuchar(Action<Resultado<IReadOnlyList<Sitio>>> alCambiar) => almacen.EscucharColeccion("lugares", r =>
            alCambiar(r.Ok ? Resultado<IReadOnlyList<Sitio>>.Exito(r.Valor.Select(Leer).Where(s => s != null).ToArray()) : Resultado<IReadOnlyList<Sitio>>.Fallo(r.Error)));
        static Sitio Leer(DocumentoConId d)
        {
            if (d?.Documento == null || !d.Documento.Existe || !ReglaAlta.EsIdAlta(d.Id)) return null;
            var c = d.Documento.Campos;
            try {
                var nombre = (string)c["nombre"]; var tipo = (string)c["tipo"]; var direccion = (string)c["direccion"];
                var posicion = new Coordenada(Convert.ToDouble(c["lat"]), Convert.ToDouble(c["lon"]));
                if (ReglaSitio.Validar(nombre, tipo, posicion, direccion).Count != 0 || ReglaAlta.DeClave((string)c["plantilla"]) != ReglaAlta.PlantillaDe(tipo)) return null;
                long si = Convert.ToInt64(c["si"]), no = Convert.ToInt64(c["no"]);
                if (si < 0 || no < 0) return null;
                return new Sitio(new Lugar(d.Id, nombre, tipo, ReglaAlta.PlantillaDe(tipo).Value, posicion, direccion), (bool)c["confirmado"], si, no);
            } catch { return null; }
        }
    }
}
