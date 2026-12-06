using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.UI
{
    /// <summary>
    /// Historia 6b: lo que rodea a «Añadir un sitio» fuera del formulario. La ficha de un sitio sin confirmar con su etiqueta y
    /// «Sí existe / No existe»; la fila «Añadir un sitio aquí» de la ficha de un punto (pulsación larga) y el cuadro del buscador.
    /// </summary>
    public partial class PantallaMapa
    {
        // «uid|lugar» de lo que esta sesión ya hizo y el servidor aún no devuelve: el sitio que creó y los votos dados
        readonly HashSet<string> sitiosCreados = new HashSet<string>(), votosDados = new HashSet<string>();
        string firmaSitio;

        void CrearSitios()
        {
            if (ficha != null)
            {
                ficha.SitioDe = SituacionDeSitio;
                ficha.AnadirSitioDisponible = () => cuentas != null && servicioAlta != null;
                ficha.PedirVotar += TocarVoto;
                ficha.PedirAnadirSitio += AnadirSitioDesdePunto;
                ficha.SitioAlternado += AlAlternarRevision;
            }
            if (buscador != null) buscador.AnadirSitioPedido += AnadirSitioDesdeBuscador;
            PonerCuadroSitio();
        }

        void OlvidarSitios()
        {
            if (ficha != null)
            {
                ficha.SitioDe = null; ficha.AnadirSitioDisponible = null;
                ficha.PedirVotar -= TocarVoto; ficha.PedirAnadirSitio -= AnadirSitioDesdePunto; ficha.SitioAlternado -= AlAlternarRevision;
            }
            if (buscador != null) buscador.AnadirSitioPedido -= AnadirSitioDesdeBuscador;
        }

        string UidSitios => cuentas?.Usuario?.Uid;

        // Lo que se sabe del sitio con ese id: su estado, si lo añadió esta cuenta (copia privada o recién creado) y si ya votó
        FichaLugar.SituacionSitio? SituacionDeSitio(string id)
        {
            var sitio = servicioAlta?.Todos.FirstOrDefault(s => s.Lugar.Id == id);
            if (sitio == null) return null;
            string uid = UidSitios;
            var documentos = servicioAlta.Documentos;
            string ruta = uid == null ? null : ServicioCuentas.RutaUsuario(uid);
            bool propio = uid != null && (sitiosCreados.Contains(uid + "|" + id) || documentos.Contains(ruta + "/sitios/" + id));
            bool votado = uid != null && (votosDados.Contains(uid + "|" + id) || documentos.Contains(ruta + "/votos/" + id));
            return new FichaLugar.SituacionSitio(sitio.Estado, propio, votado);
        }

        /// <summary>Repinta la etiqueta y los votos de la ficha abierta; rehace TalkBack solo si lo que se ve cambió.</summary>
        void RefrescarSitiosFicha()
        {
            if (ficha == null) return;
            ficha.RefrescarSitio();
            string firma = (ficha.Lugar?.Id) + "|" + ficha.SitioSinConfirmar + "|" + ficha.VotoVisible + "|" + ficha.VotoEstado.text;
            if (firma == firmaSitio) return;
            firmaSitio = firma;
            if (!FichaAbierta || accesibilidad == null) return;
            DeclararFichaEnTalkBack(); accesibilidad.Reconstruir();
        }

        void TocarVoto(bool existe)
        {
            var lugar = ficha?.Lugar;
            if (lugar == null || cuentas == null) return;
            cuentas.ExigirCuenta(() =>
            {
                if (FichaAbierta && ficha.Lugar == lugar && cuentas.Usuario != null) _ = Votar(lugar, existe);
            });
        }

        async Task Votar(Lugar lugar, bool existe)
        {
            string clave = UidSitios + "|" + lugar.Id;
            if (cuentas?.Sitios == null || !votosDados.Add(clave)) return;
            RefrescarSitiosFicha(); // «Gracias, ya votaste» al momento
            bool ok;
            try { ok = (await cuentas.Sitios.Votar(lugar.Id, existe)).Ok; } catch { ok = false; }
            if (ok) return;
            votosDados.Remove(clave);
            RefrescarSitiosFicha();
            MostrarToast(Textos.T(ClavesTexto.SitioVotoError));
        }

        void AnadirSitioDesdePunto()
        {
            if (ficha?.Punto is Coordenada punto) AbrirAlta(punto);
        }

        void AnadirSitioDesdeBuscador() => AbrirAlta(null, buscador?.Campo.value);

        /// <summary>El cuadro «¿No encuentras el sitio?» del buscador: ofrecido, o con el límite del día si ya no quedan.</summary>
        void PonerCuadroSitio()
        {
            if (buscador == null) return;
            bool ofrecer = cuentas != null && servicioAlta != null;
            string tope = !ofrecer || cuentas.Usuario == null ? null
                : servicioAlta.TopeTotalAlcanzado ? Textos.T(ClavesTexto.SitioTopeTotal, ParametrosNegocio.SitiosTotal)
                : servicioAlta.RestantesHoy == 0 ? Textos.T(ClavesTexto.SitioTopeDiario, ParametrosNegocio.SitiosPorDia) : null;
            buscador.PonerSitio(ofrecer, tope);
        }
    }
}
