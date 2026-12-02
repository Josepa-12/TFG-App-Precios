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
        /// Historia 8.1c: «negocio-ficha» (enlace al pie), «negocio-reclamar», «negocio-distinto», cada estado de la hoja
        /// (listo, enviada, confirmar, correo, reclamado, sin conexión, cliente) y «negocio-revision» (ficha con la solicitud
        /// en revisión); claro y oscuro de reclamar, distinto y revisión; 200 % con 360 dp de distinto y revisión.
        /// Comprueba que nada se corta ni se solapa y que los botones miden 48 dp.
        /// </summary>
        IEnumerator Negocio()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas?.Negocio == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay servicio de negocio para capturar."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
            almacenCaptura.Poner("contactosLugares/clinica-areas", new Dictionary<string, object> { ["email"] = "info@local-de-prueba.es" });
            almacenCaptura.Poner("propiedad/clinica-areas", null);
            cuentasCaptura.Poner(ana);
            var temaAntes = tema.Actual;
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.8f);
                    if (!pantalla.Ficha.NegocioVisible) Debug.LogError("PriceMap: la ficha no ofrece reclamar el local.");
                    else if (pantalla.Ficha.BotonNegocio.worldBound.height < 43.5f) Debug.LogError("PriceMap: el enlace de reclamar mide menos de 44 dp.");
                    SolapesFicha("negocio-ficha" + sufijo);
                    yield return Capturar("negocio-ficha" + sufijo);
                    pantalla.Ficha.TocarNegocio();
                    yield return new WaitForSeconds(0.6f);
                    var hoja = pantalla.ReclamarVista;
                    if (hoja == null) { Debug.LogError("PriceMap: el enlace no abre la hoja de reclamar."); yield break; }
                    ComprobarNegocio("negocio-reclamar" + sufijo);
                    yield return Capturar("negocio-reclamar" + sufijo);
                    hoja.Mostrar(PasoReclamar.Distinto, contacto: "i***@local-de-prueba.es");
                    yield return new WaitForSeconds(0.4f);
                    ComprobarNegocio("negocio-distinto" + sufijo);
                    yield return Capturar("negocio-distinto" + sufijo);
                    if (!oscuro)
                    {
                        foreach (var (paso, nombre) in new[]
                        {
                            (PasoReclamar.Cliente, "negocio-cliente"), (PasoReclamar.Verificada, "negocio-listo"),
                            (PasoReclamar.SinContacto, "negocio-enviada"), (PasoReclamar.Confirmar, "negocio-confirmar"),
                            (PasoReclamar.Correo, "negocio-correo"), (PasoReclamar.Reclamado, "negocio-reclamado"),
                            (PasoReclamar.SinConexion, "negocio-sin-conexion"),
                        })
                        {
                            hoja.Mostrar(paso, "ana@example.com", "i***@local-de-prueba.es");
                            yield return new WaitForSeconds(0.3f);
                            ComprobarNegocio(nombre);
                            yield return Capturar(nombre);
                        }
                    }
                    pantalla.Atras();
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);

                    // La ficha con la solicitud en revisión
                    almacenCaptura.Poner("propiedad/clinica-areas", new Dictionary<string, object> { ["uid"] = ana.Uid, ["estado"] = "pendiente" });
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.8f);
                    if (pantalla.Ficha.NegocioVisible || pantalla.Ficha.EstadoNegocio.style.display == DisplayStyle.None)
                        Debug.LogError("PriceMap: con la solicitud pendiente la ficha debe mostrar «en revisión» y no el enlace.");
                    SolapesFicha("negocio-revision" + sufijo);
                    yield return Capturar("negocio-revision" + sufijo);
                    pantalla.CerrarFicha();
                    almacenCaptura.Poner("propiedad/clinica-areas", null);
                    yield return new WaitForSeconds(0.3f);
                }

                // Al 200 % y con 360 dp
                if (tema.Actual != Tema.Claro) tema.Alternar();
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(0.6f);
                pantalla.Ficha.TocarNegocio();
                yield return new WaitForSeconds(0.6f);
                var h200 = pantalla.ReclamarVista;
                if (h200 == null) { Debug.LogError("PriceMap: al 200 % el enlace no abre la hoja."); yield break; }
                h200.Mostrar(PasoReclamar.Distinto, contacto: "i***@local-de-prueba.es");
                yield return new WaitForSeconds(0.4f);
                ComprobarNegocio("negocio-200");
                yield return Capturar("negocio-200");
                pantalla.Atras();
                pantalla.CerrarFicha();
                almacenCaptura.Poner("propiedad/clinica-areas", new Dictionary<string, object> { ["uid"] = ana.Uid, ["estado"] = "pendiente" });
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(0.8f);
                SolapesFicha("negocio-revision-200");
                yield return Capturar("negocio-revision-200");
            }
            finally
            {
                pantalla.Atras(); pantalla.CerrarFicha();
                almacenCaptura.Poner("propiedad/clinica-areas", null);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        void ComprobarNegocio(string caso)
        {
            var vista = pantalla.ReclamarVista;
            if (vista == null) { Debug.LogError($"PriceMap: la hoja de reclamar ({caso}) no está abierta."); return; }
            int malos = 0; string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var panel = vista.panel.visualTree.worldBound;
            if (vista.Principal.worldBound.yMax > panel.yMax + 0.5f) Mal("el botón principal queda fuera de la pantalla");
            if (vista.Principal.worldBound.height < 47.5f) Mal("el botón principal mide menos de 48 dp");
            if (vista.Secundario.style.display != DisplayStyle.None && vista.Secundario.worldBound.height < 47.5f) Mal("el botón secundario mide menos de 48 dp");
            Debug.Log($"PriceMap: reclamar ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la hoja de reclamar ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
