using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        /// Historia 6b, «Añadir un sitio», en claro, oscuro y al 200 % con 360 dp: «sitios*-ficha» (sitio ajeno sin confirmar con su
        /// etiqueta y «Sí existe / No existe»), «-explicacion», «-duplicado» («¿Es este?»), «-formulario» (con la nota y los sitios
        /// de hoy), «-buscador» (el cuadro «¿No encuentras el sitio?») y «-punto» («Añadir un sitio aquí»). Comprueba que nada se
        /// corta ni se solapa y que los botones miden 48 dp.
        /// </summary>
        IEnumerator Sitios()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas?.Sitios == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay servicio de sitios para capturar."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente", ["aportes"] = 2 });
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            string idAjeno = "alta-" + new string('c', 20);
            var donde = new Coordenada(clinica.Posicion.Latitud + 0.0007, clinica.Posicion.Longitud + 0.0004);
            almacenCaptura.Poner("lugares/" + idAjeno, new Dictionary<string, object>
            {
                ["nombre"] = "Bar Casa Lola", ["tipo"] = "Bar", ["plantilla"] = "hosteleria", ["lat"] = donde.Latitud, ["lon"] = donde.Longitud,
                ["direccion"] = "Calle Ancha 12", ["confirmado"] = false, ["si"] = 0, ["no"] = 0,
            });
            cuentasCaptura.Poner(ana);
            yield return new WaitForSeconds(0.8f);
            var ajeno = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == idAjeno);
            if (ajeno == null) { Debug.LogError("PriceMap: el sitio de prueba no llega al mapa."); cuentasCaptura.Poner(null); yield break; }
            var temaAntes = tema.Actual;
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            try
            {
                foreach (var caso in new[] { "sitios", "sitios-oscuro", "sitios-200" })
                {
                    bool oscuro = caso == "sitios-oscuro", grande = caso == "sitios-200";
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    if (grande) { CambiarAnchoPanel(360f); EscalaFuente.Forzada = () => 2f; if (raiz != null) EscalaFuente.Aplicar(raiz, 2f); }

                    // El sitio de otra persona, sin confirmar
                    pantalla.AbrirFicha(ajeno);
                    yield return new WaitForSeconds(0.8f);
                    var f = pantalla.Ficha;
                    if (!f.SitioSinConfirmar || !f.VotoVisible) Debug.LogError($"PriceMap: la ficha ({caso}) no enseña la etiqueta y los votos.");
                    else if (f.EtiquetaSitio.worldBound.height < 43.5f || f.BotonSi.worldBound.height < 47.5f || f.BotonNo.worldBound.height < 47.5f)
                        Debug.LogError($"PriceMap: la etiqueta o los botones de voto ({caso}) miden menos de lo debido.");
                    else if (f.BotonSi.worldBound.Overlaps(f.BotonNo.worldBound)) Debug.LogError($"PriceMap: los botones de voto ({caso}) se solapan.");
                    SolapesFicha(caso + "-ficha");
                    yield return Capturar(caso + "-ficha");
                    f.TocarEtiquetaSitio();
                    yield return new WaitForSeconds(0.4f);
                    SolapesFicha(caso + "-explicacion");
                    yield return Capturar(caso + "-explicacion");
                    f.TocarEtiquetaSitio();
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);

                    // Formulario con un sitio parecido a menos de 50 m y, descartado, con la nota
                    pantalla.AbrirAlta();
                    var v = pantalla.AltaVista;
                    if (v == null) { Debug.LogError("PriceMap: no se abre «Añadir un sitio»."); yield break; }
                    v.Nombre.value = "Clinica Areas"; v.ElegirTipo("Clínica privada");
                    pantalla.FijarPuntoAlta(new Coordenada(clinica.Posicion.Latitud + 0.0001, clinica.Posicion.Longitud));
                    v.Direccion.value = "Calle Ancha 10";
                    yield return new WaitForSeconds(0.7f);
                    EscalaFuente.Aplicar(v, EscalaFuente.Sistema);
                    yield return new WaitForSeconds(0.3f);
                    if (v.PendientesParecidos != 1) Debug.LogError($"PriceMap: «¿Es este?» ({caso}) no sale.");
                    RevisarSitio(v, caso + "-duplicado", v.Parecidos);
                    yield return Capturar(caso + "-duplicado");
                    var otro = v.Parecidos.Query<Button>().ToList().FirstOrDefault(b => b.text == Textos.T(ClavesTexto.SitioEsOtro));
                    if (otro != null) v.Accion(otro)();
                    yield return new WaitForSeconds(0.4f);
                    RevisarSitio(v, caso + "-formulario", v.Principal);
                    yield return Capturar(caso + "-formulario");
                    pantalla.CerrarAlta();
                    yield return new WaitForSeconds(0.3f);

                    // El buscador sin resultados
                    pantalla.ExpandirBuscador();
                    yield return new WaitForSeconds(0.5f);
                    pantalla.Buscador.Escribir("zzzzz");
                    yield return new WaitForSeconds(0.8f);
                    var b = pantalla.Buscador;
                    if (!b.AnadirSitioVisible) Debug.LogError($"PriceMap: el buscador ({caso}) no ofrece añadir un sitio.");
                    else if (b.BotonSitio.worldBound.height < 47.5f) Debug.LogError($"PriceMap: «Añadir un sitio» ({caso}) mide menos de 48 dp.");
                    yield return Capturar(caso + "-buscador");
                    b.BorrarTexto();
                    pantalla.PlegarBuscador();
                    yield return new WaitForSeconds(0.4f);

                    // Pulsación larga en el mapa
                    pantalla.AbrirPunto(new Coordenada(clinica.Posicion.Latitud - 0.0010, clinica.Posicion.Longitud));
                    yield return new WaitForSeconds(0.8f);
                    if (!pantalla.Ficha.AnadirSitioVisible) Debug.LogError($"PriceMap: la ficha del punto ({caso}) no ofrece añadir un sitio.");
                    else if (pantalla.Ficha.AnadirSitio.worldBound.height < 47.5f) Debug.LogError($"PriceMap: «Añadir un sitio aquí» ({caso}) mide menos de 48 dp.");
                    SolapesFicha(caso + "-punto");
                    yield return Capturar(caso + "-punto");
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);

                    if (grande) RestaurarAnchoYFuente();
                }

                // El marcador, a la vista, con su borde discontinuo y el punto ámbar
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirFicha(ajeno);
                yield return new WaitForSeconds(0.8f);
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.6f);
                pantalla.Capa.Marcadores.Single(m => m.Lugar.Id == idAjeno).Repintar();
                yield return new WaitForSeconds(0.2f);
                yield return Capturar("sitios-marcador");
            }
            finally
            {
                pantalla.CerrarAlta(); pantalla.CerrarFicha(); pantalla.PlegarBuscador();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                almacenCaptura.Poner("lugares/" + idAjeno, null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        void RevisarSitio(HojaAlta v, string caso, VisualElement ver)
        {
            int malos = 0; string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(v, Mal);
            v.Lista.ScrollTo(v.Principal);
            if (v.Principal.worldBound.height < 47.5f || v.Cerrar.worldBound.height < 47.5f) Mal("un botón mide menos de 48 dp");
            if (v.Principal.worldBound.yMax > v.worldBound.yMax + 1) Mal("el botón principal queda fuera de la hoja");
            foreach (var boton in v.Parecidos.Query<Button>().ToList())
                if (boton.worldBound.height < 47.5f) Mal("un botón de «¿Es este?» mide menos de 48 dp");
            Debug.Log($"PriceMap: sitio ({caso}): {textos} textos; mal {malos} ({ejemplo}).");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: «Añadir un sitio» ({caso}) tiene {malos} fallos: {ejemplo}");
            v.Lista.ScrollTo(ver);
        }
    }
}
