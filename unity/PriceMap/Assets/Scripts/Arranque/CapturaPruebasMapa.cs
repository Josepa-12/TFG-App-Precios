using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {

        /// <summary>
        /// Captura "marcadores" centrada en Clínica Areas y registra el mayor desvío entre la punta de cada
        /// marcador visible (su worldBound tras la disposición) y la proyección de su coordenada.
        /// </summary>
        IEnumerator Marcadores()
        {
            var capa = pantalla != null ? pantalla.Capa : null;
            if (capa == null) { Debug.LogError("PriceMap: no hay capa de marcadores que capturar."); yield break; }
            // Con Ninguno (por defecto) no hay marcadores: elige Todos para la captura y luego deja la preferencia como estaba
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                var e = MarcadoresConTodos(capa);
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                // Vuelve al filtro de antes en la app y deja la preferencia tal cual estaba (también "sin clave")
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
                Debug.Log($"PriceMap: preferencia del filtro restaurada ({filtroGuardado ?? "sin guardar"}; antes {filtroAntes}).");
            }
        }

        /// <summary>
        /// Captura "filtro": Hostelería elegida y el menú abierto. Registra el recorrido de TalkBack con el menú
        /// abierto (píldora y las 5 opciones, Hostelería seleccionada) y deja el filtro y la preferencia como estaban.
        /// </summary>
        IEnumerator FiltroAbierto()
        {
            if (pantalla == null || pantalla.Pildora == null) { Debug.LogError("PriceMap: no hay píldora \"Precios\" que capturar."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Hosteleria);
            try
            {
                yield return new WaitForSeconds(1f);
                pantalla.AlternarMenu();
                yield return new WaitForSeconds(0.5f);
                var recorrido = pantalla.Accesibilidad.RecorridoConEstado();
                var texto = new System.Text.StringBuilder();
                foreach (var (etiqueta, seleccionada) in recorrido) texto.Append(" | ").Append(etiqueta).Append(seleccionada ? " (seleccionada)" : "");
                Debug.Log($"PriceMap: recorrido de TalkBack con el menú abierto ({recorrido.Count}):{texto}");

                var esperado = new List<(string, bool)> { (Textos.T(ClavesTexto.PreciosControl), false) };
                foreach (var f in ReglaFiltro.Opciones) esperado.Add((Textos.T(TextosFiltro.ClaveOpcion(f)), f == FiltroPrecios.Hosteleria));
                bool igual = recorrido.Count == esperado.Count;
                for (int i = 0; igual && i < esperado.Count; i++) igual = recorrido[i] == esperado[i];
                if (!igual) Debug.LogError("PriceMap: el recorrido con el menú abierto no es la píldora y las 5 opciones con Hostelería seleccionada.");
                if (!pantalla.MenuAbierto) Debug.LogError("PriceMap: el menú \"Precios\" no está abierto en la captura.");
                var anuncio = PantallaMapa.AnuncioFiltro(FiltroPrecios.Hosteleria);
                Debug.Log($"PriceMap: anuncio al elegir Hostelería: \"{anuncio}\"");
                if (anuncio.Contains(ClavesTexto.PreciosAnuncio)) Debug.LogError("PriceMap: falta el texto del anuncio del filtro en la tabla.");
                yield return Capturar("filtro");
                yield return new WaitForSeconds(1f);

                pantalla.CerrarMenu();
                Debug.Log($"PriceMap: menú cerrado; recorrido de TalkBack con {pantalla.Accesibilidad.Recorrido().Count} entradas (vuelven botones y marcadores).");
            }
            finally
            {
                if (pantalla.MenuAbierto) pantalla.CerrarMenu();
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
                Debug.Log($"PriceMap: preferencia del filtro restaurada tras la captura del menú ({filtroGuardado ?? "sin guardar"}; antes {filtroAntes}).");
            }
        }

        /// <summary>
        /// Captura "puntos": el centro de Sanlúcar con los puntos de interés y los marcadores (filtro Todos).
        /// Registra los puntos visibles por categoría y comprueba que no hay paradas de autobús ni oficinas,
        /// cuántos se ocultan por repetir un lugar visible y por solape, y que ningún par visible se pisa.
        /// </summary>
        IEnumerator Puntos()
        {
            var capaPuntos = pantalla != null ? pantalla.CapaPuntos : null;
            if (capaPuntos == null) { Debug.LogError("PriceMap: no hay capa de puntos de interés que capturar."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(3f);
                yield return new WaitForEndOfFrame();
                var porCategoria = new SortedDictionary<string, int>();
                int visibles = 0, prohibidos = 0, sanidad = 0;
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    visibles++;
                    var c = v.Categoria.ToString();
                    porCategoria[c] = porCategoria.TryGetValue(c, out var n) ? n + 1 : 1;
                    if (v.Punto.Subclase == "bus_stop" || v.Punto.Subclase == "office") prohibidos++;
                    if (v.SanidadPublica) sanidad++;
                }
                var texto = new System.Text.StringBuilder();
                foreach (var par in porCategoria) texto.Append(' ').Append(par.Key).Append('=').Append(par.Value);
                Debug.Log($"PriceMap: puntos de interés en las teselas {mapa.PuntosInteres.Count}, con categoría {capaPuntos.Vistas.Count}, " +
                          $"visibles {visibles} (cámara a {mapa.DistanciaCamara:F0} m); sanidad pública visibles {sanidad}; por categoría:{texto}");
                if (visibles == 0) Debug.LogError("PriceMap: ningún punto de interés visible en la captura de puntos.");
                if (prohibidos > 0) Debug.LogError($"PriceMap: {prohibidos} paradas de autobús u oficinas visibles.");

                // Repetidos y solapes (parte 2): con las cajas reales tras la disposición (círculo y nombre)
                var cajas = new List<(Rect caja, string nombre)>();
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    var caja = v.Icono.worldBound;
                    if (v.Nombre != null && v.Nombre.worldBound.width > 0f)
                        caja = Rect.MinMaxRect(Mathf.Min(caja.xMin, v.Nombre.worldBound.xMin), Mathf.Min(caja.yMin, v.Nombre.worldBound.yMin),
                                               Mathf.Max(caja.xMax, v.Nombre.worldBound.xMax), Mathf.Max(caja.yMax, v.Nombre.worldBound.yMax));
                    if (float.IsNaN(caja.x)) continue;
                    // Medio dp de tolerancia: bordes que solo se tocan por redondeo no cuentan como solape
                    cajas.Add((Rect.MinMaxRect(caja.xMin + 0.25f, caja.yMin + 0.25f, caja.xMax - 0.25f, caja.yMax - 0.25f), v.Punto.Nombre));
                }
                int pares = 0; string ejemplo = "-";
                for (int i = 0; i < cajas.Count; i++)
                    for (int j = i + 1; j < cajas.Count; j++)
                        if (cajas[i].caja.Overlaps(cajas[j].caja)) { pares++; if (pares == 1) ejemplo = $"\"{cajas[i].nombre}\" y \"{cajas[j].nombre}\""; }
                int repetidosVisibles = 0;
                var lugares = new List<Lugar>();
                foreach (var m in pantalla.Capa.Marcadores) if (m.Visible) lugares.Add(m.Lugar);
                foreach (var v in capaPuntos.Vistas)
                    if (v.Visible && ReglaPuntosInteres.EsRepetido(v.Punto.Nombre, v.Punto.Posicion, lugares)) repetidosVisibles++;
                Debug.Log($"PriceMap: puntos ocultos por repetir un lugar visible {capaPuntos.OcultosPorRepetido}, por solape {capaPuntos.OcultosPorSolape}; " +
                          $"pares de puntos visibles que se solapan {pares} (medidos {cajas.Count}; primero: {ejemplo}); " +
                          $"puntos visibles que repiten un lugar visible {repetidosVisibles}");
                if (pares > 0) Debug.LogError($"PriceMap: {pares} pares de puntos de interés visibles se solapan.");
                if (repetidosVisibles > 0) Debug.LogError($"PriceMap: {repetidosVisibles} puntos salen a la vez como lugar y como punto.");
                if (capaPuntos.OcultosPorSolape == 0) Debug.LogError("PriceMap: ningún punto oculto por solape en el centro de Sanlúcar.");
                RecorridoDePuntos(capaPuntos);
                yield return Capturar("puntos");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
            }
        }

        /// <summary>
        /// Historia 1.6 (parte 3): registra el recorrido de TalkBack de la captura "puntos" (cuántos lugares y
        /// cuántos puntos, y los tres primeros puntos) y comprueba que ningún punto va antes que un lugar, que hay
        /// uno por cada vista visible y que los que tienen nombre se leen "nombre, categoría".
        /// </summary>
        void RecorridoDePuntos(CapaPuntosInteres capaPuntos)
        {
            var marcas = pantalla.Accesibilidad.RecorridoDeMarcas();
            int lugares = 0, puntos = 0, desordenados = 0;
            bool hayPunto = false;
            var primeros = new List<string>();
            var etiquetas = new HashSet<string>();
            foreach (var (etiqueta, grupo) in marcas)
            {
                if (grupo == AccesibilidadPantalla.GrupoPuntos)
                {
                    puntos++;
                    hayPunto = true;
                    etiquetas.Add(etiqueta);
                    if (primeros.Count < 3) primeros.Add("\"" + etiqueta + "\"");
                }
                else
                {
                    lugares++;
                    if (hayPunto) desordenados++;
                }
            }
            Debug.Log($"PriceMap: recorrido de TalkBack en la captura de puntos: {pantalla.Accesibilidad.Recorrido().Count} entradas, " +
                      $"{lugares} lugares y {puntos} puntos; primeros puntos: {(primeros.Count > 0 ? string.Join(", ", primeros) : "-")}");
            if (desordenados > 0) Debug.LogError($"PriceMap: {desordenados} lugares van después de algún punto en el recorrido de TalkBack.");
            if (lugares != Visibles()) Debug.LogError($"PriceMap: {lugares} lugares en el recorrido y {Visibles()} marcadores visibles.");
            if (puntos != capaPuntos.Visibles) Debug.LogError($"PriceMap: {puntos} puntos en el recorrido y {capaPuntos.Visibles} visibles.");
            if (puntos == 0) Debug.LogError("PriceMap: ningún punto de interés en el recorrido de TalkBack.");

            // Cada punto visible está en el recorrido con su texto, y la categoría no es una clave sin traducir
            int malLeidos = 0; string ejemplo = "-";
            foreach (var v in capaPuntos.Vistas)
            {
                if (!v.Visible) continue;
                var categoria = Textos.T(v.SanidadPublica ? ClavesTexto.PoiSanidadPublica : TextosPuntos.ClaveCategoria(v.Categoria));
                var esperado = TextosPuntos.Anuncio(v);
                if (etiquetas.Contains(esperado) && !categoria.StartsWith("poi.")) continue;
                malLeidos++;
                if (malLeidos == 1) ejemplo = $"\"{v.Punto.Nombre}\" ({v.Categoria}) se esperaba \"{esperado}\" con la categoría \"{categoria}\"";
            }
            if (malLeidos > 0) Debug.LogError($"PriceMap: {malLeidos} puntos no se leen como \"nombre, categoría\" o solo la categoría; primero: {ejemplo}");
        }

        /// <summary>
        /// Ajuste visual de los controles: en EditMode no se resuelven estilos, así que aquí, ya dispuesta la interfaz y
        /// en el tema actual, se comprueba que la sombra de la píldora, del menú y de la columna, y el borde de cristal
        /// de la columna, tienen color (--sombra y --borde-cristal resueltos, alfa mayor que 0).
        /// </summary>
        void ComprobarSombras()
        {
            var columna = pantalla?.BotonTema?.parent?.parent;
            var controles = new (string nombre, VisualElement elemento, bool borde)[]
            {
                ("la píldora", pantalla?.Pildora, false), ("el menú", pantalla?.Menu, false), ("la columna", columna, true),
            };
            foreach (var (nombre, elemento, borde) in controles)
            {
                var sombra = SombraSuave.De(elemento);
                if (sombra == null) { Debug.LogError($"PriceMap: {nombre} no lleva sombra suave."); continue; }
                Debug.Log($"PriceMap: sombra de {nombre} en tema {tema.Actual}: {sombra.Color}" + (borde ? $"; borde de cristal {sombra.Borde}" : ""));
                if (sombra.Color.a <= 0f) Debug.LogError($"PriceMap: la sombra de {nombre} no tiene color en tema {tema.Actual} (--sombra sin resolver).");
                if (borde && (!sombra.ConBorde || sombra.Borde.a <= 0f)) Debug.LogError($"PriceMap: el borde de cristal de {nombre} no tiene color en tema {tema.Actual} (--borde-cristal sin resolver).");
            }
        }

        /// <summary>
        /// Historia 1.7: el botón de ubicación está en la columna de controles, debajo del de tema; con la ubicación
        /// falsa (Plaza del Cabildo, rumbo 45°) se ve el círculo con el cono y no sale la explicación del permiso.
        /// La columna mide 48 × 96 dp.
        /// </summary>
        void Ubicacion()
        {
            var boton = pantalla != null ? pantalla.BotonUbicacion : null;
            var columna = boton?.parent?.parent;
            var tema = pantalla != null ? pantalla.BotonTema : null;
            bool enPila = columna != null && columna.name == "columna-controles" && tema != null && tema.parent?.parent == columna;
            bool debajo = enPila && boton.worldBound.yMin >= tema.worldBound.yMax - 0.5f;
            var marcador = pantalla != null ? pantalla.MarcadorPosicion : null;
            if (columna != null)
            {
                var medida = columna.layout.size;
                Debug.Log($"PriceMap: columna de controles de {medida.x:F1} × {medida.y:F1} dp en {columna.worldBound} (panel)");
                if (Mathf.Abs(medida.x - 48f) > 0.5f || Mathf.Abs(medida.y - 96f) > 0.5f) Debug.LogError("PriceMap: la columna de controles no mide 48 × 96 dp.");
            }
            Debug.Log($"PriceMap: botón de ubicación {(boton != null ? boton.worldBound.ToString() : "-")} en la columna de controles {enPila}, debajo del de tema {debajo}; " +
                      $"círculo visible {marcador?.Visible ?? false}, cono {marcador?.ConoVisible ?? false} a {marcador?.AnguloCono ?? 0f:F1}° (giro del mapa {mapa.Giro:F1}°); " +
                      $"explicación abierta {pantalla?.ExplicacionAbierta ?? false}");
            if (!enPila) Debug.LogError("PriceMap: el botón de ubicación no está en la columna de controles con el de tema.");
            else if (!debajo) Debug.LogError("PriceMap: el botón de ubicación no está debajo del de tema.");
            if (marcador == null || !marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: no se ve el círculo de la posición con su cono.");
            if (pantalla != null && pantalla.ExplicacionAbierta) Debug.LogError("PriceMap: con la ubicación falsa no debería salir la explicación del permiso.");
        }

        /// <summary>
        /// Historia 1.7 (parte 2), captura "posicion": con el mapa lejos, el botón centra en el usuario (Plaza del
        /// Cabildo, rumbo 45°) y se ven el círculo y el cono en el centro. Después, el segundo toque orienta al norte.
        /// Registra la etiqueta de TalkBack del botón en cada paso.
        /// </summary>
        IEnumerator Posicion()
        {
            if (pantalla == null || pantalla.BotonUbicacion == null) { Debug.LogError("PriceMap: no hay botón de ubicación que capturar."); yield break; }
            mapa.Centrar(new Coordenada(36.7830, -6.3528)); // unos 570 m al norte: el usuario no está centrado
            yield return new WaitForSeconds(1f);
            var antes = pantalla.AccionUbicacionActual();
            Debug.Log($"PriceMap: botón de ubicación lejos del usuario: {antes} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (antes != AccionUbicacion.Centrar) Debug.LogError("PriceMap: lejos del usuario, el botón de ubicación debería centrar.");
            pantalla.TocarUbicacion();
            yield return new WaitForSeconds(3f);
            yield return new WaitForEndOfFrame();

            var marcador = pantalla.MarcadorPosicion;
            float escala = pantalla.EscalaDp;
            var centroPantalla = new Vector2(Screen.width / 2f, Screen.height / 2f) * escala;
            float desvio = marcador != null ? Vector2.Distance(marcador.Posicion, centroPantalla) : float.PositiveInfinity;
            var despues = pantalla.AccionUbicacionActual();
            Debug.Log($"PriceMap: captura de posición: círculo visible {marcador?.Visible ?? false} a {desvio:F1} dp del centro, " +
                      $"cono {marcador?.ConoVisible ?? false} a {marcador?.AnguloCono ?? 0f:F1}° (giro del mapa {mapa.Giro:F1}°); " +
                      $"distancia al centro {pantalla.DistanciaAlCentroDp():F1} dp; botón: {despues} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (marcador == null || !marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: no se ve el círculo de la posición con su cono.");
            else if (desvio >= ServicioUbicacion.UmbralCentradoDp) Debug.LogError($"PriceMap: el círculo no está centrado ({desvio:F1} dp).");
            if (despues != AccionUbicacion.OrientarNorte) Debug.LogError("PriceMap: centrado y con el mapa girado, el botón debería orientar al norte.");
            yield return Capturar("posicion");
            yield return new WaitForSeconds(1f);

            pantalla.TocarUbicacion(); // segundo toque: norte arriba
            yield return null;
            Debug.Log($"PriceMap: segundo toque: giro del mapa {mapa.Giro:F1}°; botón: {pantalla.AccionUbicacionActual()} (\"{Textos.T(pantalla.ClaveBotonUbicacion())}\")");
            if (!ServicioUbicacion.AlNorte(mapa.Giro)) Debug.LogError("PriceMap: el segundo toque no ha orientado el mapa al norte.");
        }

        /// <summary>
        /// Historia 2.6: la fila de acciones de la ficha enseña coche (elegido) y a pie con sus minutos e Ir, entre la
        /// cabecera y los conceptos, sin tapar ninguno de los dos.
        /// </summary>
        void ComprobarAcciones(FichaLugar ficha)
        {
            var a = ficha.Acciones;
            var cabecera = ficha.Hoja.Q("ficha-cabecera").worldBound;
            var fila = a.worldBound;
            var contenido = ficha.Contenido.worldBound;
            Debug.Log($"PriceMap: fila de acciones {fila} (visible {ficha.AccionesVisibles}); coche \"{a.Coche.Tiempo.text}\" " +
                      $"{a.Coche.worldBound}, a pie \"{a.APie.Tiempo.text}\" {a.APie.worldBound}, Ir {a.Ir.worldBound}; elegido {a.Elegido}; " +
                      $"TalkBack \"{a.Anuncio(ModoViaje.Coche)}\", \"{a.Anuncio(ModoViaje.APie)}\", \"{a.AnuncioIr}\"");
            if (!ficha.AccionesVisibles || fila.height < 48f) Debug.LogError("PriceMap: la fila de acciones de la ficha no se ve.");
            if (a.Elegido != ModoViaje.Coche || !a.Coche.Elegido || a.APie.Elegido) Debug.LogError("PriceMap: al abrir la ficha, el coche no es el modo elegido.");
            if (a.Coche.Estado != EstadoTiempo.Minutos || a.APie.Estado != EstadoTiempo.Minutos)
                Debug.LogError("PriceMap: la fila de acciones no tiene los minutos de los dos modos.");
            if (a.Coche.worldBound.height < 48f - 0.5f || a.Ir.worldBound.height < 52f - 0.5f)
                Debug.LogError("PriceMap: los modos no llegan a 48 dp o Ir a 52 dp.");
            if (fila.yMin < cabecera.yMax - 0.5f || contenido.yMin < fila.yMax - 0.5f)
                Debug.LogError($"PriceMap: la fila de acciones tapa la cabecera ({cabecera.yMax:F0}) o los conceptos ({contenido.yMin:F0}).");
        }

        /// <summary>
        /// Historia 1.8 (parte 1), captura "ficha": con Todos, el mapa centrado en Clínica Areas y un toque (simulado
        /// en la punta de su marcador llamando directamente a PantallaMapa.TocarMapa, sin pasar por CamaraMapa) abre su ficha. Registra áreas y filas
        /// y comprueba "desde 40 €", que no queda ningún "Consultar", el origen, la frescura y que ningún texto se monta
        /// (SolapesFicha); después el botón atrás la cierra. La repite a 360 dp con la fuente al 130 % (captura
        /// "ficha-estrecha"). Deja el filtro, la preferencia, el ancho y la fuente como estaban.
        /// </summary>
        IEnumerator Ficha()
        {
            var capa = pantalla != null ? pantalla.Capa : null;
            if (capa == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha que capturar."); yield break; }
            MarcadorLugar areas = null;
            foreach (var m in capa.Marcadores) if (m.Lugar.Id == "clinica-areas") areas = m;
            if (areas == null) { Debug.LogError("PriceMap: falta el marcador de Clínica Areas."); yield break; }
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            try
            {
                mapa.Centrar(areas.Lugar.Posicion);
                yield return new WaitForSeconds(2f);
                yield return new WaitForEndOfFrame();
                var punta = mapa.Proyectar(areas.Lugar.Posicion);
                bool abierta = pantalla.TocarMapa(punta, pantalla.EscalaDp);
                var ficha = pantalla.Ficha;
                Debug.Log($"PriceMap: toque en Clínica Areas ({punta}): ficha abierta {abierta} ({ficha.Lugar?.Nombre ?? "-"}); " +
                          $"tipo \"{ficha.Tipo.text}\"; dirección \"{ficha.Direccion.text}\"; áreas: {string.Join(", ", ficha.Areas.Select(a => a.text))}");
                foreach (var f in ficha.Filas)
                    Debug.Log($"PriceMap:   {f.Concepto.Area} | {f.Nombre.text} | {f.Precio.text}{(f.Unidad != null ? " " + f.Unidad.text : "")} | {f.Origen.text} | {f.Frescura?.text ?? "-"}");
                if (!abierta || ficha.Lugar?.Id != "clinica-areas") Debug.LogError("PriceMap: el toque en Clínica Areas no ha abierto su ficha.");
                else
                {
                    var sesion = ficha.Fila("fisioterapia-sesion-de-fisioterapia");
                    if (sesion == null || sesion.Precio.text != "desde " + FormatoPrecio.Euros(4000)) Debug.LogError("PriceMap: falta \"Sesión de fisioterapia · desde 40 €\".");
                    else if (sesion.Frescura == null) Debug.LogError("PriceMap: la sesión de fisioterapia no tiene punto de frescura.");
                    // Los conceptos sin importe se borraron de los datos (18/11/2026)
                    if (ficha.Filas.Any(f => f.Precio.text == Textos.T(ClavesTexto.FichaConsultar))) Debug.LogError("PriceMap: la ficha de Clínica Areas aún tiene conceptos \"Consultar\".");
                    if (sesion != null && !sesion.Origen.text.Contains("13/11/2026")) Debug.LogError("PriceMap: el origen no lleva la fecha de la web.");
                }
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: hoja de la ficha {ficha.Hoja.worldBound} (panel {ficha.worldBound}); contenido {ficha.Contenido.worldBound}; " +
                          $"filas {ficha.Contenido.contentContainer.worldBound.height:F0} dp de alto en un viewport de {ficha.Contenido.contentViewport.worldBound.height:F0} dp");
                SolapesFicha($"{AnchoMovilDp:F0} dp");
                ComprobarAcciones(ficha);
                ComprobarCentrado(areas.Lugar);
                // El marcador de la ficha abierta no lo oculta la píldora aunque el centrado lo deje debajo
                Debug.Log($"PriceMap: con la ficha abierta, marcador de Clínica Areas visible {areas.Visible} en {areas.ZonaDp}");
                if (!areas.Visible) Debug.LogError("PriceMap: con su ficha abierta, el marcador de Clínica Areas no se ve.");
                yield return Capturar("ficha");
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                Debug.Log($"PriceMap: tras el botón atrás, ficha abierta {pantalla.FichaAbierta}");
                if (pantalla.FichaAbierta) Debug.LogError("PriceMap: el botón atrás no ha cerrado la ficha.");

                // La misma ficha en un móvil estrecho (360 dp) y con la fuente al 130 %
                EscalaFuente.Forzada = () => 1.3f;
                CambiarAnchoPanel(360f);
                yield return new WaitForSeconds(0.5f);
                pantalla.AbrirFicha(areas.Lugar);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                float anchoPanel = Screen.width * pantalla.EscalaDp;
                Debug.Log($"PriceMap: ficha estrecha en un panel de {anchoPanel:F0} dp con la fuente al 130 % " +
                          $"(título a {ficha.Titulo.resolvedStyle.fontSize:F1} dp)");
                if (Mathf.Abs(anchoPanel - 360f) > 0.5f) Debug.LogError($"PriceMap: la ficha estrecha se midió en un panel de {anchoPanel:F1} dp y no de 360 dp.");
                SolapesFicha("360 dp y fuente al 130 %");
                yield return Capturar("ficha-estrecha");
                yield return new WaitForSeconds(1f);
                // Se cierra la ficha y se vuelve a 412 dp y a la fuente del sistema; después, unos fotogramas para que se
                // disponga: si la siguiente ficha se abre en el mismo fotograma, la hoja aún tiene la medida de esta
                pantalla.CerrarFicha();
                RestaurarAnchoYFuente();
                yield return new WaitForSeconds(0.5f);
            }
            finally
            {
                RestaurarAnchoYFuente();
                pantalla.CerrarFicha();
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
            }
        }

        /// <summary>Panel de 412 dp y fuente del sistema, como antes de la ficha estrecha.</summary>
        void RestaurarAnchoYFuente()
        {
            if (EscalaFuente.Forzada == null) return;
            EscalaFuente.Forzada = null;
            CambiarAnchoPanel(AnchoMovilDp);
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            if (raiz != null) EscalaFuente.Aplicar(raiz, EscalaFuente.Sistema); // ficha y puntos creados con el 130 %
            pantalla.CapaPuntos?.OlvidarMedidas();
        }

        /// <summary>Cambia el ancho (dp) del panel de la captura; vuelve con AnchoMovilDp.</summary>
        void CambiarAnchoPanel(float anchoDp)
        {
            if (ajustesCambiados == null) return;
            ajustesCambiados.referenceResolution = new Vector2Int((int)anchoDp,
                Screen.width > 0 ? Mathf.RoundToInt(anchoDp * Screen.height / Screen.width) : 915);
        }

        /// <summary>
        /// Ninguna caja de texto de la ficha abierta pisa a otra (medio dp de tolerancia) y ningún texto necesita más
        /// alto del que tiene su caja (si no, se dibuja fuera de ella, encima de lo de debajo). Da Debug.LogError si falla.
        /// </summary>
        void SolapesFicha(string caso)
        {
            var hoja = pantalla.Ficha.Hoja;
            var textos = new List<TextElement>();
            hoja.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrEmpty(t.text) || t.resolvedStyle.display == DisplayStyle.None) return;
                var b = t.worldBound;
                if (float.IsNaN(b.x) || b.width <= 0f) return;
                textos.Add(t);
            });
            int pares = 0, desbordados = 0;
            string ejemplo = "-";
            for (int i = 0; i < textos.Count; i++)
            {
                var a = textos[i].worldBound;
                var ra = Rect.MinMaxRect(a.xMin + 0.5f, a.yMin + 0.5f, a.xMax - 0.5f, a.yMax - 0.5f);
                for (int j = i + 1; j < textos.Count; j++)
                {
                    if (!ra.Overlaps(textos[j].worldBound)) continue;
                    pares++;
                    if (ejemplo == "-") ejemplo = $"\"{textos[i].text}\" pisa \"{textos[j].text}\"";
                }
                // Alto que necesita el texto con su ancho actual (más 1 dp: medido justo a su ancho, el redondeo parte
                // en dos líneas textos que caben en una)
                var necesita = textos[i].MeasureTextSize(textos[i].text, textos[i].contentRect.width + 1f, VisualElement.MeasureMode.Exactly,
                    0f, VisualElement.MeasureMode.Undefined);
                if (necesita.y > textos[i].contentRect.height + 1f)
                {
                    desbordados++;
                    if (ejemplo == "-") ejemplo = $"\"{textos[i].text}\" necesita {necesita.y:F1} dp y tiene {textos[i].contentRect.height:F1}";
                }
            }
            Debug.Log($"PriceMap: ficha ({caso}): {textos.Count} textos; pares que se pisan {pares}; textos más altos que su caja {desbordados} (primero: {ejemplo})");
            if (textos.Count == 0) Debug.LogError($"PriceMap: ficha ({caso}) sin textos medidos.");
            if (pares > 0 || desbordados > 0) Debug.LogError($"PriceMap: la ficha ({caso}) tiene textos montados: {pares} pares y {desbordados} desbordados.");
        }

        /// <summary>
        /// Historia 1.8 (parte 2): con la ficha abierta, el lugar debe caer en el centro horizontal y a media altura de
        /// la zona del mapa sobre la hoja (±2 px).
        /// </summary>
        void ComprobarCentrado(Lugar lugar) => ComprobarCentrado(lugar.Nombre, lugar.Posicion);

        void ComprobarCentrado(string nombre, Coordenada posicion)
        {
            float escala = pantalla.EscalaDp;
            var hoja = pantalla.Ficha.Hoja.worldBound;
            if (escala <= 0f || float.IsNaN(hoja.yMin)) { Debug.LogError("PriceMap: la hoja de la ficha no tiene medida."); return; }
            var esperado = PantallaMapa.PuntoCentradoFicha(Screen.width, Screen.height, hoja.yMin / escala);
            var p = mapa.Proyectar(posicion);
            float desvio = Vector2.Distance(new Vector2(p.X, p.Y), new Vector2(esperado.X, esperado.Y));
            Debug.Log($"PriceMap: {nombre} con la ficha abierta en {p}; esperado {esperado} (borde de la hoja {hoja.yMin / escala:F0} px); desvío {desvio:F1} px");
            if (!p.Delante || desvio > 2f) Debug.LogError($"PriceMap: {nombre} no queda centrado sobre la hoja (desvío {desvio:F1} px).");
        }

        /// <summary>
        /// Historia 2.5 (parte 1), captura "punto": con el mapa en la calle Ancha, una pulsación larga (llamando a
        /// PantallaMapa.PulsarLargoMapa, sin pasar por CamaraMapa) abre la ficha del punto libre con la chincheta.
        /// Comprueba "Punto en el mapa", que Desproyectar devuelve el punto pulsado, el centrado sobre la hoja y la
        /// chincheta; espera la dirección de Photon hasta 8 s, sin dar error si no hay red (se quedan las
        /// coordenadas). Después el botón atrás cierra la ficha y quita la chincheta.
        /// </summary>
        IEnumerator Punto()
        {
            if (pantalla == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha para el punto libre."); yield break; }
            var calleAncha = new Coordenada(36.7781, -6.3515);
            mapa.Centrar(calleAncha);
            yield return new WaitForSeconds(2f);
            yield return new WaitForEndOfFrame();
            var enPantalla = mapa.Proyectar(calleAncha);
            var desproyectado = mapa.Desproyectar(enPantalla);
            double error = desproyectado.HasValue ? desproyectado.Value.DistanciaMetros(calleAncha) : double.PositiveInfinity;
            Debug.Log($"PriceMap: pulsación larga en {enPantalla}; Desproyectar da {desproyectado?.ToString() ?? "-"} ({error:F2} m del punto)");
            if (error > 1.0) Debug.LogError("PriceMap: Desproyectar no devuelve el punto pulsado.");
            bool abierta = pantalla.PulsarLargoMapa(enPantalla);
            var ficha = pantalla.Ficha;
            Debug.Log($"PriceMap: punto libre abierto {abierta}; título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; " +
                      $"debajo \"{ficha.Direccion.text}\"; filas {ficha.Filas.Count}");
            if (!abierta || ficha.Punto == null) { Debug.LogError("PriceMap: la pulsación larga no ha abierto la ficha del punto."); yield break; }
            if (ficha.Tipo.text != Textos.T(ClavesTexto.PuntoTipo)) Debug.LogError("PriceMap: la ficha del punto no dice \"Punto en el mapa\".");
            if (ficha.Filas.Count > 0 || ficha.SinPrecio != null) Debug.LogError("PriceMap: la ficha del punto enseña precios.");

            float espera = 0f;
            while (ficha.BuscandoDireccion && espera < 8f) { yield return new WaitForSeconds(0.25f); espera += 0.25f; }
            Debug.Log($"PriceMap: dirección del punto tras {espera:F2} s: título \"{ficha.Titulo.text}\"; debajo \"{ficha.Direccion.text}\"" +
                      (ficha.BuscandoDireccion ? " (Photon no ha contestado: se quedan las coordenadas)" : ""));
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            ComprobarCentrado("El punto libre", calleAncha);
            var chincheta = pantalla.Chincheta;
            Debug.Log($"PriceMap: chincheta visible {chincheta?.Visible ?? false} en {chincheta?.Posicion} dp; gota {chincheta?.Gota.worldBound}");
            if (chincheta == null || !chincheta.Visible) Debug.LogError("PriceMap: con la ficha del punto abierta no se ve la chincheta.");
            SolapesFicha("punto libre");
            yield return Capturar("punto");
            yield return new WaitForSeconds(1f);
            pantalla.Atras();
            yield return null;
            Debug.Log($"PriceMap: tras el botón atrás, ficha abierta {pantalla.FichaAbierta}; chincheta visible {chincheta?.Visible ?? false}");
            if (pantalla.FichaAbierta || (chincheta != null && chincheta.Visible)) Debug.LogError("PriceMap: el botón atrás no ha cerrado el punto libre.");
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Ningún par de marcadores visibles que se pisa y ningún punto de interés visible encima de un marcador;
        /// tampoco nada debajo de un control (cuenta además los sin precio visibles, solo informativo). Con las cajas
        /// reales tras la disposición y medio dp de tolerancia (bordes que solo se tocan por redondeo).
        /// </summary>
        void SolapesConMarcadores(CapaMarcadores capa)
        {
            static Rect Encoger(Rect r) => Rect.MinMaxRect(r.xMin + 0.25f, r.yMin + 0.25f, r.xMax - 0.25f, r.yMax - 0.25f);
            static Rect Unir(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                                                                Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
            int sinPrecio = 0;
            var zonas = new List<(Rect zona, string id)>();
            foreach (var m in capa.Marcadores)
            {
                if (!m.Visible) continue;
                if (!m.TienePrecio) sinPrecio++;
                var zona = Unir(m.Cuerpo.worldBound, m.Punta.worldBound);
                if (!float.IsNaN(zona.x)) zonas.Add((Encoger(zona), m.Lugar.Id));
            }
            int paresMarcadores = 0; string ejemplo = "-";
            for (int i = 0; i < zonas.Count; i++)
                for (int j = i + 1; j < zonas.Count; j++)
                    if (zonas[i].zona.Overlaps(zonas[j].zona)) { paresMarcadores++; if (ejemplo == "-") ejemplo = $"{zonas[i].id} y {zonas[j].id}"; }

            int paresPuntos = 0;
            var cajas = new List<Rect>();
            var capaPuntos = pantalla.CapaPuntos;
            if (capaPuntos != null)
                foreach (var v in capaPuntos.Vistas)
                {
                    if (!v.Visible) continue;
                    var caja = v.Icono.worldBound;
                    if (v.Nombre != null && v.Nombre.worldBound.width > 0f) caja = Unir(caja, v.Nombre.worldBound);
                    if (float.IsNaN(caja.x)) continue;
                    caja = Encoger(caja);
                    cajas.Add(caja);
                    foreach (var z in zonas)
                        if (caja.Overlaps(z.zona)) { paresPuntos++; if (ejemplo == "-") ejemplo = $"\"{v.Punto.Nombre}\" sobre {z.id}"; }
                }

            // Controles (las mismas zonas que usa la pantalla: píldora, menú abierto y columnas): ni marcadores ni puntos debajo
            int bajoControles = 0;
            var controles = new List<Rect>(pantalla.ZonasControles()); // copia: la pantalla rehace la lista cada fotograma
            if (controles.Count == 0) Debug.LogError("PriceMap: la pantalla no da ninguna zona de controles medida.");
            // La cápsula del buscador se mide aparte (no de la lista de la pantalla): si faltara en ella, aquí se ve
            var buscador = pantalla.Buscador;
            if (buscador != null && buscador.Visible && !float.IsNaN(buscador.worldBound.x)) controles.Add(buscador.worldBound);
            foreach (var c in controles)
            {
                var r = Encoger(c);
                foreach (var z in zonas) if (r.Overlaps(z.zona)) bajoControles++;
                foreach (var k in cajas) if (r.Overlaps(k)) bajoControles++;
            }

            Debug.Log($"PriceMap: marcadores sin precio visibles {sinPrecio}; ocultos por solape {capa.OcultosPorSolape}; " +
                      $"pares que se pisan {paresMarcadores + paresPuntos} (marcadores {paresMarcadores}, puntos sobre marcador {paresPuntos}; " +
                      $"primero: {ejemplo}); bajo un control {bajoControles}");
            if (paresMarcadores + paresPuntos > 0) Debug.LogError($"PriceMap: {paresMarcadores + paresPuntos} pares se pisan con un marcador.");
            if (bajoControles > 0) Debug.LogError($"PriceMap: {bajoControles} marcadores o puntos debajo de un control.");
        }

        IEnumerator MarcadoresConTodos(CapaMarcadores capa)
        {
            MarcadorLugar areas = null;
            foreach (var m in capa.Marcadores) if (m.Lugar.Id == "clinica-areas") areas = m;
            if (areas == null) { Debug.LogError("PriceMap: falta el marcador de Clínica Areas."); yield break; }

            mapa.Centrar(areas.Lugar.Posicion);
            yield return new WaitForSeconds(3f);
            // Al final del fotograma: la disposición ya está hecha y la cámara no se mueve hasta el siguiente Update
            yield return new WaitForEndOfFrame();
            float escala = pantalla.EscalaDp;
            float mayor = 0f; int medidos = 0; string peor = "-";
            foreach (var m in capa.Marcadores)
            {
                if (!m.Visible) continue;
                var b = m.Punta.worldBound;
                if (float.IsNaN(b.x) || escala <= 0f) continue;
                var puntaPx = new Vector2(b.center.x, b.yMax) / escala;
                var p = mapa.Proyectar(m.Lugar.Posicion);
                float desvio = Vector2.Distance(puntaPx, new Vector2(p.X, p.Y));
                medidos++;
                if (desvio > mayor) { mayor = desvio; peor = m.Lugar.Id; }
            }
            Debug.Log($"PriceMap: marcadores visibles {medidos} de {capa.Marcadores.Count}; Clínica Areas con € = {areas.Insignia != null}; " +
                      $"mayor desvío punta-proyección {mayor:F3} px ({peor})");
            if (medidos == 0) Debug.LogError("PriceMap: ningún marcador visible en la captura de marcadores.");
            else if (mayor >= 1f) Debug.LogError($"PriceMap: desvío de los marcadores {mayor:F3} px ≥ 1 px");
            if (!areas.Visible) Debug.LogError("PriceMap: Clínica Areas no se ve en la captura de marcadores.");
            SolapesConMarcadores(capa);
            yield return Capturar("marcadores");
            yield return new WaitForSeconds(1f);
        }
    }
}
