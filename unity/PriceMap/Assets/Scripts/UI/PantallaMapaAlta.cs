using System;
using System.Threading;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public partial class PantallaMapa
    {
        public HojaAlta AltaVista { get; private set; }
        public bool AltaAbierta => AltaVista != null;
        public bool EligiendoLocal { get; private set; }
        public bool AltaDisponible => cuentas?.Altas?.Puede == true && !cuentas.Altas.YaDioDeAlta;
        ServicioAltas servicioAlta;
        BuscadorDirecciones direccionesAlta;
        CancellationTokenSource inversaAlta;
        Coordenada? puntoLocal;
        VisualElement selectorLocal;
        Button confirmarLocal;
        string uidAlta, idAltaEnviada, uidAltaEnviada, direccionAutomaticaAlta;
        bool esperandoPosicionAlta;

        void CrearAlta()
        {
            entradasPerfil.Add(new EntradaPerfil(ClavesTexto.AltaSeccion, 400, GlifoBienvenida.Alta, ClavesTexto.AltaTitulo,
                _ => AbrirAlta(), soloNegocio: true, disponible: () => AltaDisponible));
            servicioAlta = cuentas?.Altas;
            if (servicioAlta != null) { servicioAlta.Rechazada += RechazoAlta; servicioAlta.Cambiado += RefrescarFilaAlta; }
            if (cuentas != null) { cuentas.SesionCambiada += SesionAlta; cuentas.TipoCambiado += SesionAlta; }
        }
        void OlvidarAlta()
        {
            CerrarAlta();
            if (servicioAlta != null) { servicioAlta.Rechazada -= RechazoAlta; servicioAlta.Cambiado -= RefrescarFilaAlta; }
            if (cuentas != null) { cuentas.SesionCambiada -= SesionAlta; cuentas.TipoCambiado -= SesionAlta; }
        }
        void RefrescarFilaAlta() { vistaPerfil?.Actualizar(); accesibilidad?.Reconstruir(); }
        void RechazoAlta(string error)
        {
            idAltaEnviada = uidAltaEnviada = null;
            if (ficha?.Lugar != null && ReglaAlta.EsIdAlta(ficha.Lugar.Id) && lugaresAltas?.Buscar(ficha.Lugar.Id) == null) CerrarFicha();
            MostrarToast(Textos.T(ClavesTexto.AltaError));
        }
        void SesionAlta()
        {
            if (AltaAbierta && (cuentas?.Usuario?.Uid != uidAlta || cuentas?.Altas?.Puede != true)) CerrarAlta();
            if (cuentas?.Usuario?.Uid != uidAltaEnviada) idAltaEnviada = uidAltaEnviada = null;
            RefrescarFilaAlta();
        }
        public void AbrirAlta()
        {
            if (AltaAbierta || !AltaDisponible) return;
            CerrarPerfil(false); CerrarFicha(); CerrarComoLlegar(); PlegarBuscadorPorOtraVentana();
            uidAlta = cuentas.Usuario.Uid; direccionAutomaticaAlta = null;
            var v = AltaVista = new HojaAlta(CerrarAlta, () => { _ = EnviarAlta(); }, UsarPosicionAlta, ElegirLocalEnMapa);
            (raiz.Q("hueco-alta") ?? raiz).Add(v);
            v.Cambiado += DeclararAlta;
            v.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(v, EscalaFuente.Sistema));
            if (geocodificador != null)
            {
                direccionesAlta = new BuscadorDirecciones(geocodificador, Task.Delay);
                v.Buscar += BuscarDireccionAlta;
                direccionesAlta.Cambiado += ResultadoDireccionAlta;
            }
            accesibilidad.Exclusivo = v; ModalNuevo(); DeclararAlta(); accesibilidad.PedirFoco(v.Titulo);
        }
        void DeclararAlta()
        {
            var v = AltaVista; if (v == null || EligiendoLocal) return;
            accesibilidad.QuitarControles(v);
            bool Visible(VisualElement e)
            {
                for (var p = e; p != null && p != v.parent; p = p.parent)
                    if (p.style.display == DisplayStyle.None) return false;
                return AltaVista == v && !EligiendoLocal && !ExplicacionAbierta && !AvisoAbierto;
            }
            void Desplazar(VisualElement e) { if (v.panel != null && v.Lista.Contains(e)) v.Lista.ScrollTo(e); }
            void Declarar(VisualElement e)
            {
                if (e is TextField campo)
                    accesibilidad.Boton(campo, () => campo.label, () => campo.Focus(), valor: () => campo.value,
                        visible: () => Visible(campo), enModal: true, grupo: v, alEnfocar: () => Desplazar(campo));
                else if (e is Button b)
                    accesibilidad.Boton(b, () => b.text, v.Accion(b), visible: () => Visible(b), enModal: true, grupo: v,
                        alEnfocar: () => Desplazar(b));
                else if (e is Label l)
                    accesibilidad.Texto(l, () => l.text, () => Visible(l) && !string.IsNullOrEmpty(l.text), enModal: true, grupo: v,
                        alEnfocar: () => Desplazar(l));
                else foreach (var hijo in e.Children()) Declarar(hijo);
            }
            Declarar(v); accesibilidad.Reconstruir();
        }
        async Task EnviarAlta()
        {
            var v = AltaVista;
            if (v == null || v.Ocupada) return;
            v.LimpiarEnvio();
            if (!v.Validar()) return;
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.Altas.Crear(v.Nombre.value, v.Tipo, v.Posicion.Value, v.Direccion.value, v.Correo.value);
                if (AltaVista != v || cuentas.Usuario?.Uid != uidAlta) return;
                if (r.Estado == EstadoAlta.Creada || r.Estado == EstadoAlta.EnCola)
                {
                    // El listener puede llegar después del resultado: la ficha ya puede mostrar los datos enviados.
                    var lugar = lugaresAltas?.Buscar(r.Id) ?? new Lugar(r.Id, v.Nombre.value.Trim(), v.Tipo,
                        ReglaAlta.PlantillaDe(v.Tipo).Value, v.Posicion.Value, v.Direccion.value.Trim());
                    idAltaEnviada = r.Id; uidAltaEnviada = uidAlta;
                    CerrarAlta(); mapa.Centrar(lugar.Posicion); AbrirFicha(lugar); RefrescarNegocio();
                }
                else if (r.Estado == EstadoAlta.Invalida) v.MostrarErrores(r.Errores);
                else v.Fallar(r.Estado == EstadoAlta.TopeAlcanzado);
            }
            catch { if (AltaVista == v) v.Fallar(); }
            finally { v.PonerOcupada(false); }
        }
        void BuscarDireccionAlta(string texto)
        {
            AltaVista?.Resultados.Clear();
            direccionesAlta?.Pedir(texto, PuntoCercania());
            DeclararAlta();
        }
        void ResultadoDireccionAlta(string consulta, Resultado<System.Collections.Generic.IReadOnlyList<ResultadoBusqueda>> r)
        {
            var v = AltaVista;
            if (v == null || consulta != v.Busqueda.value) return;
            v.MostrarResultados(r, resultado =>
            {
                direccionesAlta.Cancelar(); v.Resultados.Clear();
                FijarPuntoAlta(resultado.Posicion, resultado.Direccion);
            });
        }
        public void UsarPosicionAlta()
        {
            if (!AltaAbierta || AltaVista.Ocupada) return;
            if (ubicacion?.Posicion is Coordenada punto) { FijarPuntoAlta(punto); return; }
            esperandoPosicionAlta = true;
            accesibilidad.Exclusivo = null;
            if (AccionUbicacionActual() == AccionUbicacion.Explicar) AbrirExplicacion();
            else if (AccionUbicacionActual() == AccionUbicacion.Avisar) AbrirAviso();
            else RestaurarModalAlta();
        }
        void RestaurarModalAlta()
        {
            if (!AltaAbierta || ExplicacionAbierta || AvisoAbierto) return;
            accesibilidad.Exclusivo = AltaVista; accesibilidad.Modal = true; DeclararAlta(); accesibilidad.PedirFoco(AltaVista.EstadoUbicacion);
        }
        void ActualizarPosicionAlta()
        {
            if (esperandoPosicionAlta && AltaAbierta && !ExplicacionAbierta && !AvisoAbierto && ubicacion?.Posicion is Coordenada p)
            { esperandoPosicionAlta = false; FijarPuntoAlta(p); }
        }
        public async void FijarPuntoAlta(Coordenada punto, Direccion conocida = null)
        {
            var v = AltaVista; if (v == null || v.Ocupada) return;
            esperandoPosicionAlta = false;
            inversaAlta?.Cancel(); inversaAlta = new CancellationTokenSource(); var ct = inversaAlta.Token;
            v.PonerPosicion(punto);
            if (conocida != null)
            {
                v.Direccion.value = conocida.Nombre;
                direccionAutomaticaAlta = v.Direccion.value;
                return;
            }
            // Una dirección escrita por el usuario se conserva; la automática era del punto anterior.
            if (!string.IsNullOrEmpty(v.Direccion.value) && v.Direccion.value != direccionAutomaticaAlta) return;
            v.Direccion.value = ""; direccionAutomaticaAlta = null;
            string anterior = v.Direccion.value;
            if (geocodificador == null) return;
            try
            {
                var r = await geocodificador.Inverso(punto, ct);
                if (!ct.IsCancellationRequested && AltaVista == v && v.Direccion.value == anterior && r.Ok && r.Valor != null)
                {
                    v.Direccion.value = r.Valor.Nombre;
                    direccionAutomaticaAlta = v.Direccion.value;
                }
            }
            catch { /* La dirección sigue siendo editable si no hay conexión. */ }
        }
        public void ElegirLocalEnMapa()
        {
            var v = AltaVista; if (v == null || v.Ocupada || EligiendoLocal) return;
            esperandoPosicionAlta = false; direccionesAlta?.Cancelar(); TecladoAndroid.PasarToques(false);
            EligiendoLocal = true; puntoLocal = v.Posicion;
            v.style.display = DisplayStyle.None; buscador?.Mostrar(false);
            raiz.AddToClassList("eligiendo-local"); centrarAlAbrir = false; mapa.DejarDeSeguir();
            selectorLocal = new VisualElement { pickingMode = PickingMode.Ignore }; selectorLocal.AddToClassList("alta-selector");
            var titulo = HojaPregunta.Texto(Textos.T(ClavesTexto.AltaElegir), "t-title"); titulo.AddToClassList("alta-instruccion"); selectorLocal.Add(titulo);
            var pie = new VisualElement(); pie.AddToClassList("alta-pie"); selectorLocal.Add(pie);
            var cancelar = v.Boton(ClavesTexto.AltaCancelar, () => VolverAlta(false));
            confirmarLocal = v.Boton(ClavesTexto.AltaConfirmar, () => VolverAlta(true), true);
            confirmarLocal.SetEnabled(puntoLocal.HasValue); pie.Add(cancelar); pie.Add(confirmarLocal);
            (raiz.Q("hueco-alta") ?? raiz).Add(selectorLocal);
            accesibilidad.Exclusivo = selectorLocal;
            accesibilidad.Texto(titulo, () => titulo.text, enModal: true, grupo: selectorLocal);
            accesibilidad.Boton(cancelar, () => cancelar.text, () => VolverAlta(false), enModal: true, grupo: selectorLocal);
            accesibilidad.Boton(confirmarLocal, () => confirmarLocal.text, () => VolverAlta(true), enModal: true, grupo: selectorLocal);
            EscalaFuente.Aplicar(selectorLocal, EscalaFuente.Sistema); accesibilidad.Reconstruir(); accesibilidad.PedirFoco(titulo);
        }
        public void ElegirPuntoLocal(Coordenada? punto)
        {
            if (!EligiendoLocal || !punto.HasValue) return;
            puntoLocal = punto; confirmarLocal.SetEnabled(true); ActualizarChincheta();
        }
        public void VolverAlta(bool confirmar)
        {
            if (!EligiendoLocal || (confirmar && !puntoLocal.HasValue)) return;
            EligiendoLocal = false;
            accesibilidad.QuitarControles(selectorLocal); EscalaFuente.Olvidar(selectorLocal); selectorLocal.RemoveFromHierarchy(); selectorLocal = null;
            raiz.RemoveFromClassList("eligiendo-local");
            AltaVista.style.display = DisplayStyle.Flex;
            if (confirmar) FijarPuntoAlta(puntoLocal.Value);
            ActualizarChincheta(); RestaurarModalAlta();
        }
        public void CerrarAlta()
        {
            var v = AltaVista; if (v == null) return;
            if (EligiendoLocal) VolverAlta(false);
            AltaVista = null; esperandoPosicionAlta = false; inversaAlta?.Cancel(); direccionesAlta?.Cancelar(); direccionesAlta = null;
            v.Cambiado -= DeclararAlta; v.Buscar -= BuscarDireccionAlta;
            TecladoAndroid.PasarToques(false); EscalaFuente.Olvidar(v); v.RemoveFromHierarchy(); accesibilidad.QuitarControles(v);
            accesibilidad.Exclusivo = null; accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta;
            buscador?.Mostrar(!FichaAbierta); accesibilidad.Reconstruir();
        }
    }
}
