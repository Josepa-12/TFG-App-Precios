using System.Collections;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {
        /// <summary>Alta en claro, oscuro y fuente al 200 % con 360 dp; formulario y final A.</summary>
        IEnumerator AltaLocal()
        {
            if (pantalla?.Cuentas?.Altas == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay servicio de altas para capturar."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
            cuentasCaptura.Poner(ana);
            var temaAntes = tema.Actual;
            try
            {
                foreach (var caso in new[] { "alta", "alta-oscuro", "alta-200" })
                {
                    bool oscuro = caso == "alta-oscuro";
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    CambiarAnchoPanel(360f); EscalaFuente.Forzada = () => caso == "alta-200" ? 2f : 1f;
                    pantalla.AbrirAlta(); var v = pantalla.AltaVista;
                    v.Nombre.value = "Bar de prueba"; v.ElegirTipo("Bar");
                    pantalla.FijarPuntoAlta(new Coordenada(36.7783, -6.3517));
                    v.Direccion.value = "Calle Ancha 10"; v.Correo.value = "local@example.com";
                    yield return new WaitForSeconds(0.7f);
                    EscalaFuente.Aplicar(v, EscalaFuente.Sistema);
                    yield return new WaitForSeconds(0.3f);
                    yield return Capturar(caso);
                    v.Lista.ScrollTo(v.Principal); yield return new WaitForSeconds(0.3f);
                    int malos = 0;
                    RevisarTextos(v, _ => malos++);
                    if (v.Principal.worldBound.height < 47.5f || v.Cerrar.worldBound.height < 47.5f) malos++;
                    if (v.Principal.worldBound.yMax > v.worldBound.yMax + 1) malos++;
                    Debug.Log($"PriceMap: alta ({caso}): {malos} fallos.");
                    if (malos > 0) Debug.LogError($"PriceMap: revisar la captura {caso}.");
                    yield return Capturar(caso + "-contacto");
                    pantalla.ElegirLocalEnMapa(); pantalla.ElegirPuntoLocal(new Coordenada(36.7783, -6.3517));
                    yield return new WaitForSeconds(0.3f); yield return Capturar(caso + "-mapa");
                    pantalla.VolverAlta(false); pantalla.CerrarAlta();
                }
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirAlta(); var final = pantalla.AltaVista;
                final.Nombre.value = "Bar de prueba"; final.ElegirTipo("Bar");
                pantalla.FijarPuntoAlta(new Coordenada(36.7783, -6.3517)); final.Correo.value = "local@example.com";
                final.PulsarCrear(); yield return new WaitForSeconds(0.8f);
                yield return Capturar("alta-final");
            }
            finally
            {
                pantalla.CerrarAlta(); pantalla.CerrarFicha(); RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }
    }
}
