using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.UI
{
    /// <summary>
    /// Historia 8.2a: los locales dados de alta por sus dueños llegan después de crear los marcadores (la escucha de
    /// <c>lugares</c> y los que quedan en cola sin conexión). Cada cambio de <see cref="ServicioLugares.Altas"/> suma o quita su
    /// marcador (con el logo de su tipo y sin precio) y lo da de alta o de baja en TalkBack.
    /// </summary>
    public partial class PantallaMapa
    {
        ServicioLugares lugaresAltas;

        void CrearAltas(ServicioLugares lugares)
        {
            if (lugares == null || capa == null) return;
            lugaresAltas = lugares;
            lugares.AltasCambiadas += SincronizarAltas;
            SincronizarAltas();
        }

        void OlvidarAltas()
        {
            if (lugaresAltas != null) lugaresAltas.AltasCambiadas -= SincronizarAltas;
            lugaresAltas = null;
        }

        void SincronizarAltas()
        {
            if (capa == null || lugaresAltas == null) return;
            var vigentes = new HashSet<string>(lugaresAltas.Altas.Select(l => l.Id));
            foreach (var m in capa.Marcadores.Where(m => ReglaAlta.EsIdAlta(m.Lugar.Id) && !vigentes.Contains(m.Lugar.Id)).ToList())
            {
                capa.Quitar(m.Lugar.Id);
                accesibilidad?.QuitarMarcador(m.Cuerpo);
            }
            // Historia 6b: los sitios sin confirmar llevan borde discontinuo y punto ámbar
            foreach (var m in capa.Marcadores.Where(m => ReglaAlta.EsIdAlta(m.Lugar.Id))) m.PonerSinConfirmar(lugaresAltas.SinConfirmar(m.Lugar.Id));
            var existentes = new HashSet<string>(capa.Marcadores.Select(m => m.Lugar.Id));
            foreach (var lugar in lugaresAltas.Altas)
            {
                if (existentes.Contains(lugar.Id)) continue;
                var marcador = capa.Agregar(lugar, ResumenConAportes(lugar));
                marcador.PonerSinConfirmar(lugaresAltas.SinConfirmar(lugar.Id));
                // TalkBack: igual que los marcadores del arranque, el doble toque abre la ficha
                accesibilidad?.Marcador(marcador.Cuerpo, () => marcador.Anuncio, () => marcador.Visible, () => marcador.Posicion,
                    alActivar: () => AbrirFicha(marcador.Lugar));
            }
            RefrescarSitiosFicha();
        }
    }
}
