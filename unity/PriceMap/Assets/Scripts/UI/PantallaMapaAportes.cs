using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Historia 4.10, parte 2: los aportes de los clientes en tiempo real. Se escuchan los de la ficha abierta y los de los
    /// marcadores visibles más cercanos al centro de la pantalla (ServicioAportesLugares); al cambiar los de un lugar, su
    /// marcador recalcula el resumen y, si su ficha está abierta, se repinta sin cerrarse. Nada se guarda (AD-3).
    /// </summary>
    public partial class PantallaMapa
    {
        ServicioAportesLugares aportesLugares;       // null = solo los precios empaquetados
        ServicioLugares lugaresAportes;              // su resumen usa los aportes mientras dura la pantalla
        readonly List<MarcadorLugar> visiblesAportes = new List<MarcadorLugar>();
        readonly List<string> idsVisiblesAportes = new List<string>();

        /// <summary>El servicio de los aportes en tiempo real (null sin él); lo usan las pruebas y la captura.</summary>
        public ServicioAportesLugares AportesLugares => aportesLugares;

        /// <param name="lugares">Si su resumen aún no usa los aportes, desde ahora sí (lo hace ya el servicio si se le dio).</param>
        void CrearAportes(ServicioAportesLugares servicio, ServicioLugares lugares)
        {
            if (servicio == null) return;
            aportesLugares = servicio;
            lugaresAportes = lugares;
            lugares?.UsarAportes(servicio.ConAportes);
            if (ficha != null) ficha.ConAportes = servicio.ConAportes;
            servicio.Cambiado += AlCambiarAportes;
        }

        void OlvidarAportes()
        {
            if (aportesLugares == null) return;
            aportesLugares.Cambiado -= AlCambiarAportes;
            aportesLugares.Parar();
            if (ficha != null) ficha.ConAportes = null;
            lugaresAportes?.UsarAportes(null);
            lugaresAportes = null;
            aportesLugares = null;
        }

        static double RelojAportes => Time.realtimeSinceStartupAsDouble;

        /// <summary>Cada fotograma: la lista de escuchas se rehace al cambiar la ficha o, si no, como mucho una vez por segundo.</summary>
        void ActualizarAportes() =>
            aportesLugares?.Actualizar(ficha != null && ficha.Abierta ? ficha.Lugar?.Id : null, VisiblesPorCercania, RelojAportes,
                LugarPreguntaAportes);

        /// <summary>Al abrir la ficha de un lugar, su escucha empieza ya (no espera al siguiente fotograma).</summary>
        void EscucharAportesDe(Lugar lugar) =>
            aportesLugares?.Actualizar(lugar?.Id, VisiblesPorCercania, RelojAportes, LugarPreguntaAportes);

        /// <summary>4.10c: el lugar de la pregunta de llegada abierta se escucha tras la ficha, aunque no se vea en el mapa.</summary>
        string LugarPreguntaAportes => PreguntaVista?.LugarId;

        /// <summary>Centro de la pantalla en dp del panel ((0, 0) sin disposición).</summary>
        internal Vector2 CentroPantallaDp
        {
            get
            {
                var marco = raiz != null ? raiz.worldBound : new Rect();
                return float.IsNaN(marco.width) || float.IsNaN(marco.height) ? Vector2.zero : marco.center;
            }
        }

        /// <summary>Ids de los marcadores que se ven, del más cercano al centro de la pantalla al más lejano.</summary>
        internal IEnumerable<string> VisiblesPorCercania()
        {
            visiblesAportes.Clear();
            idsVisiblesAportes.Clear();
            if (capa == null) return idsVisiblesAportes;
            foreach (var m in capa.Marcadores) if (m.Visible) visiblesAportes.Add(m);
            var centro = CentroPantallaDp;
            visiblesAportes.Sort((a, b) =>
            {
                int c = (a.Posicion - centro).sqrMagnitude.CompareTo((b.Posicion - centro).sqrMagnitude);
                return c != 0 ? c : a.Indice.CompareTo(b.Indice);
            });
            foreach (var m in visiblesAportes) idsVisiblesAportes.Add(m.Lugar.Id);
            return idsVisiblesAportes;
        }

        void AlCambiarAportes(string lugarId)
        {
            if (capa != null)
                foreach (var m in capa.Marcadores)
                    if (m.Lugar.Id == lugarId)
                    {
                        m.CambiarResumen(ResumenConAportes(m.Lugar));
                        accesibilidad?.RefrescarEtiqueta(m.Cuerpo); // TalkBack lee ya el «desde» nuevo
                    }
            RefrescarPastillasPregunta(lugarId); // 4.10c: la hoja de la pregunta tapa la ficha, pero sus pastillas siguen vivas
            if (ficha == null || !ficha.Abierta || ficha.Lugar?.Id != lugarId) return;
            // TalkBack: si estaba en una fila de precio, se vuelve a la misma fila (ya con su precio nuevo)
            var foco = accesibilidad?.UltimoFoco;
            string filaEnfocada = foco is FilaConcepto fila && ficha.Contenido.Contains(fila) ? fila.name : null;
            if (!ficha.RefrescarPrecios() || accesibilidad == null) return;
            DeclararFichaEnTalkBack();
            if (!accesibilidad.Modal) return;
            accesibilidad.Reconstruir();
            var nueva = filaEnfocada != null ? ficha.Contenido.Q<FilaConcepto>(filaEnfocada) : null;
            if (nueva != null && AccesibilidadPantalla.LectorActivo) accesibilidad.PedirFoco(nueva);
            else accesibilidad.RecuperarFoco();
        }

        // Igual que ServicioLugares.Resumen con los aportes, también para un marcador cuyo lugar no está en el servicio
        ResumenLugar ResumenConAportes(Lugar lugar) => ReglaResumen.Resumir(aportesLugares?.ConAportes(lugar) ?? lugar, ahora);
    }
}
