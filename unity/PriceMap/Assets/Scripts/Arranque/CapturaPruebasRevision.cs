using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {
        /// <summary>
        /// Historia 7.2, capturas «revision» (+«-oscuro»: la ficha de Clínica Areas con «Sesión de fisioterapia» en revisión y su
        /// explicación desplegada), «revision-cierre» (con «Puede que haya cerrado» y todos los conceptos en revisión),
        /// «revision-pregunta» («Qué usaste» con el concepto en revisión primero), «revision-confirmar» («¿Sigue costando
        /// 40 €?») y «revision-200» (la ficha al 200 % con 360 dp). Los avisos y el lugar de la pregunta son inventados y solo
        /// existen durante la captura.
        /// </summary>
        IEnumerator Revision()
        {
            if (pantalla?.Capa == null || pantalla.Ficha == null || almacenCaptura == null || pantalla.AportesLugares?.Revisiones == null
                || pantalla.Cuentas?.Visitas == null || pantalla.Cuentas.Aportes == null || cuentasCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan la ficha, la revisión o las preguntas para capturar «revision»."); yield break; }
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            const string Sesion = "fisioterapia-sesion-de-fisioterapia";
            var hoy = DateTime.UtcNow;
            var rutas = new List<string>();
            int n = 0;
            void Aviso(string lugar, string concepto, double peso, string tipo = "precio_cambiado") =>
                Poner(AvisosPublicosAlmacen.Coleccion(lugar) + "/captura" + (n++).ToString("D13"), new Dictionary<string, object>
                {
                    ["lugarId"] = lugar, ["conceptoId"] = concepto, ["tipo"] = tipo, ["peso"] = peso, ["creado"] = hoy.AddHours(-3 - n),
                });
            void Poner(string ruta, Dictionary<string, object> campos) { rutas.Add(ruta); almacenCaptura.Poner(ruta, campos); }
            void Quitar() { foreach (var r in rutas) almacenCaptura.Poner(r, null); rutas.Clear(); }

            // El lugar de la pregunta (los de los datos no tienen tres precios como los de la maqueta)
            var lugaresPreguntas = typeof(PantallaMapa).GetField("lugaresPreguntas",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(pantalla) as ServicioLugares;
            var indice = lugaresPreguntas == null ? null : typeof(ServicioLugares).GetField("porId",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(lugaresPreguntas) as Dictionary<string, Lugar>;
            if (indice == null) { Debug.LogError("PriceMap: faltan los campos de lugares en la captura «revision»."); yield break; }
            FuentesPrecio Fuente(int cent) => new FuentesPrecio(Plantilla.ServicioLocal,
                new PrecioWeb(ValorPrecio.Fijo(cent), "https://ejemplo.es", hoy.Date.AddDays(-5)));
            var lugarPregunta = new Lugar("revision-captura", "Clínica Areas", "Clínica privada", Plantilla.ServicioLocal, PantallaMapa.VistaInicial,
                conceptos: new[]
                {
                    new Concepto("vossman", "", "Tratamiento Vossman", "sesión", Fuente(4500)),
                    new Concepto("sesion", "", "Sesión de fisioterapia", "sesión", Fuente(4000)),
                    new Concepto("ondas", "", "Ondas de choque", "sesión", Fuente(5000)),
                });
            indice[lugarPregunta.Id] = lugarPregunta;
            var visita = new Visita(lugarPregunta.Id, hoy.AddHours(-2), EstadoVisita.Pendiente);
            string rutaVisita = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visita.Id;
            var temaAntes = tema.Actual;
            try
            {
                for (int i = 0; i < 3; i++) Aviso(clinica.Id, Sesion, 1);
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(1f);
                    var ficha = pantalla.Ficha;
                    var fila = ficha.Fila(Sesion);
                    if (fila?.Etiqueta == null || fila.Frescura != null) Debug.LogError("PriceMap: «Sesión de fisioterapia» no sale en revisión (chip en vez de «Al día»).");
                    else
                    {
                        if (fila.Etiqueta.worldBound.height < 43.5f) Debug.LogError("PriceMap: la zona del chip mide menos de 44 dp.");
                        fila.Etiqueta.Pulsar();
                        yield return new WaitForSeconds(0.3f);
                        if (ficha.Explicacion(Sesion) == null) Debug.LogError("PriceMap: el chip no despliega la explicación.");
                    }
                    SolapesFicha("revision" + sufijo);
                    Debug.Log("PriceMap: revision: TalkBack: " + string.Join(" | ", pantalla.Accesibilidad.Recorrido()));
                    yield return Capturar("revision" + sufijo);
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);
                }

                // Avisos de cierre: bajo el nombre y todos los conceptos en revisión
                if (tema.Actual != Tema.Claro) tema.Alternar();
                Aviso(clinica.Id, "*", 2, "cerrado"); Aviso(clinica.Id, "*", 2, "cerrado");
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(1f);
                var fichaCierre = pantalla.Ficha;
                if (fichaCierre.Cierre.style.display != DisplayStyle.Flex || !fichaCierre.Filas.All(f => f.Etiqueta != null))
                    Debug.LogError("PriceMap: con avisos de cierre no sale «Puede que haya cerrado» y todos los conceptos en revisión.");
                SolapesFicha("revision-cierre");
                yield return Capturar("revision-cierre");

                // Al 200 % y con 360 dp: «Puede que haya cerrado» cabe en su fila y no se corta. (Con la bandera de la 7.1 la
                // cabecera ocupa ya casi toda la hoja y los precios no se ven: no se comprueba el contenido, solo el aviso.)
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.8f);
                var texto = fichaCierre.Cierre.Texto;
                var necesita = texto.MeasureTextSize(texto.text, texto.contentRect.width + 1f, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                if (necesita.y > texto.contentRect.height + 1f || fichaCierre.Cierre.worldBound.xMax > fichaCierre.Hoja.worldBound.xMax + 0.5f)
                    Debug.LogError("PriceMap: al 200 % «Puede que haya cerrado» se corta o se sale de la hoja.");
                yield return Capturar("revision-200");
                RestaurarAnchoYFuente();
                pantalla.CerrarFicha();
                Quitar();
                yield return new WaitForSeconds(0.3f);

                // Pregunta de llegada: el concepto en revisión sale el primero y marcado; «¿Sigue costando 40 €?»
                if (tema.Actual != Tema.Claro) tema.Alternar();
                for (int i = 0; i < 3; i++) Aviso(lugarPregunta.Id, "sesion", 1);
                Poner(rutaVisita, new Dictionary<string, object>
                    { ["lugarId"] = lugarPregunta.Id, ["estado"] = "pendiente", ["creado"] = visita.Creado.Value, ["aporteHecho"] = false });
                pantalla.Cuentas.Visitas.AbrirPregunta(visita.Id);
                yield return new WaitForSeconds(1f); // la hoja abierta empieza a escuchar los avisos del lugar
                pantalla.Cuentas.Aportes.HasIdo(true);
                yield return new WaitForSeconds(0.5f);
                var hoja = pantalla.PreguntaVista;
                var opciones = hoja?.Botones.Where(b => b.boton.ClassListContains("pregunta-opcion")).ToList();
                if (opciones == null || opciones.Count != 3 || !opciones[0].anuncio.StartsWith("Sesión de fisioterapia")
                    || !opciones[0].boton.ClassListContains("pregunta-opcion--revision"))
                    Debug.LogError("PriceMap: el concepto en revisión no sale el primero y marcado en «Qué usaste».");
                else if (opciones.Any(o => o.boton.worldBound.height < 47.5f)) Debug.LogError("PriceMap: una opción de la pregunta mide menos de 48 dp.");
                Debug.Log("PriceMap: revision-pregunta: " + string.Join(" | ", opciones?.Select(o => o.anuncio) ?? new string[0]));
                yield return Capturar("revision-pregunta");
                // Al 200 %: nada se corta y las opciones siguen en 48 dp
                EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                yield return new WaitForSeconds(0.6f);
                int malos = 0; string ejemplo = "-";
                RevisarTextos(pantalla.PreguntaVista, m => { malos++; if (ejemplo == "-") ejemplo = m; });
                if (malos > 0) Debug.LogError($"PriceMap: la pregunta al 200 % tiene {malos} fallos: {ejemplo}");
                yield return Capturar("revision-pregunta-200");
                RestaurarAnchoYFuente();
                yield return new WaitForSeconds(0.4f);
                pantalla.Cuentas.Aportes.Elegir("sesion");
                yield return new WaitForSeconds(0.5f);
                string esperado = Textos.T(ClavesTexto.RevisionSigue, FormatoPrecio.Euros(4000));
                if (pantalla.PreguntaVista?.Titulo.text != esperado)
                    Debug.LogError($"PriceMap: el paso del precio dice «{pantalla.PreguntaVista?.Titulo.text}», no «{esperado}».");
                yield return Capturar("revision-confirmar");
            }
            finally
            {
                pantalla.Cuentas.Aportes?.MasTarde();
                pantalla.CerrarFicha();
                Quitar();
                indice.Remove(lugarPregunta.Id);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }
    }
}
