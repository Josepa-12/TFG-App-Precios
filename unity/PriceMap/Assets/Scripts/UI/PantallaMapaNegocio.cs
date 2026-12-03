using System;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public partial class PantallaMapa
    {
        public HojaReclamar ReclamarVista { get; private set; }
        public bool ReclamarAbierta => ReclamarVista != null;
        object exclusivoAntesNegocio;
        string uidNegocio, correoNuevo, contactoNegocio;
        TipoCuenta? tipoNegocio;
        int lecturaNegocio;
        bool verificacionEnviada, reintentarPromocion;

        void CrearNegocio()
        {
            ficha.PedirReclamar += TocarReclamar;
            uidNegocio = cuentas?.Usuario?.Uid; tipoNegocio = cuentas?.Tipo;
            if (cuentas == null) return;
            cuentas.SesionCambiada += AlCambiarSesionNegocio;
            cuentas.TipoCambiado += AlCambiarSesionNegocio;
        }
        void OlvidarNegocio()
        {
            lecturaNegocio++; CerrarReclamar(false);
            if (ficha != null) ficha.PedirReclamar -= TocarReclamar;
            if (cuentas == null) return;
            cuentas.SesionCambiada -= AlCambiarSesionNegocio;
            cuentas.TipoCambiado -= AlCambiarSesionNegocio;
        }
        void AlCambiarSesionNegocio()
        {
            // Recargar notifica también al verificar el correo: no es otra sesión.
            if (uidNegocio != cuentas?.Usuario?.Uid || tipoNegocio != cuentas?.Tipo) CerrarReclamar();
            uidNegocio = cuentas?.Usuario?.Uid; tipoNegocio = cuentas?.Tipo;
            RefrescarNegocio();
        }
        async void RefrescarNegocio()
        {
            int lectura = ++lecturaNegocio;
            var lugar = ficha?.Lugar;
            ficha?.RefrescarNegocio();
            if (FichaAbierta) { DeclararFichaEnTalkBack(); accesibilidad.Reconstruir(); }
            if (lugar == null || lugar.Publico || cuentas?.Usuario == null || cuentas.Negocio == null) return;
            Resultado<Propiedad> r;
            try { r = await cuentas.Negocio.De(lugar.Id); }
            catch { r = default; }
            if (lectura != lecturaNegocio || ficha?.Lugar != lugar || !FichaAbierta) return;
            var propiedad = r.Ok ? r.Valor : null;
            if (propiedad == null && lugar.Id == idAltaEnviada && cuentas.Usuario?.Uid == uidAltaEnviada)
                propiedad = new Propiedad(uidAltaEnviada, EstadoPropiedad.Pendiente);
            ficha.RefrescarNegocio(propiedad, cuentas.Usuario?.Uid, lugar.Id);
            DeclararFichaEnTalkBack(); accesibilidad.Reconstruir();
        }
        void TocarReclamar()
        {
            var lugar = ficha?.Lugar;
            if (lugar == null || lugar.Publico || ReclamarAbierta || cuentas == null) return;
            cuentas.ExigirCuenta(() =>
            {
                if (FichaAbierta && ficha.Lugar == lugar && cuentas.Usuario != null) AbrirReclamar(lugar);
            });
        }
        public void AbrirReclamar(Lugar lugar)
        {
            if (ReclamarAbierta || lugar == null || lugar.Publico || cuentas?.Usuario == null) return;
            correoNuevo = contactoNegocio = null; verificacionEnviada = false; reintentarPromocion = false;
            exclusivoAntesNegocio = accesibilidad.Exclusivo;
            var vista = ReclamarVista = new HojaReclamar(lugar, () => CerrarReclamar(), AccionPrincipalNegocio, AccionSecundariaNegocio);
            (raiz.Q("hueco-negocio") ?? raiz).Add(vista);
            vista.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(vista, EscalaFuente.Sistema));
            vista.Cambiado += () => { if (ReclamarVista == vista) DeclararNegocio(vista); };
            accesibilidad.Exclusivo = vista; ModalNuevo();
            vista.Mostrar(cuentas.Tipo == TipoCuenta.Negocio ? PasoReclamar.Reclamar : PasoReclamar.Cliente, cuentas.Usuario.Correo);
        }
        void DeclararNegocio(HojaReclamar v)
        {
            accesibilidad.QuitarControles(v);
            void Texto(Label l) => accesibilidad.Texto(l, () => l.text, enModal: true, grupo: v,
                alEnfocar: () => { if (v.Lista.Contains(l) && v.panel != null) v.Lista.ScrollTo(l); });
            void Boton(Button b, Action accion) => accesibilidad.Boton(b, () => b.text,
                () => { if (b.enabledInHierarchy) accion(); }, enModal: true, grupo: v,
                alEnfocar: () => { if (v.panel != null) v.Lista.ScrollTo(b); });
            Texto(v.Titulo); Texto(v.Detalle);
            if (v.Paso == PasoReclamar.Correo)
                accesibilidad.Boton(v.Correo, () => Textos.T(ClavesTexto.NegocioCorreo), () => v.Correo.Focus(), enModal: true, grupo: v,
                    alEnfocar: () => { if (v.panel != null) v.Lista.ScrollTo(v.Correo); });
            if (!string.IsNullOrEmpty(v.ErrorCorreo.text)) Texto(v.ErrorCorreo);
            Boton(v.Principal, v.PulsarPrincipal);
            if (v.Secundario.style.display != DisplayStyle.None) Boton(v.Secundario, v.PulsarSecundario);
            accesibilidad.Boton(v.Cerrar, () => Textos.T(ClavesTexto.NegocioCerrar), () => CerrarReclamar(), enModal: true, grupo: v);
            accesibilidad.Reconstruir(); accesibilidad.PedirFoco(v.Titulo);
        }
        async void AccionPrincipalNegocio()
        {
            var v = ReclamarVista;
            if (v == null || v.Ocupada) return;
            switch (v.Paso)
            {
                case PasoReclamar.Cliente: cuentas.CerrarSesion(); return;
                case PasoReclamar.Distinto: v.Mostrar(PasoReclamar.Correo); return;
                case PasoReclamar.Correo: await CambiarCorreoNegocio(v); return;
                case PasoReclamar.Confirmar: await ReclamarNegocio(v, true); return;
                case PasoReclamar.Reclamar: await ReclamarNegocio(v, false); return;
                case PasoReclamar.SinConexion: await ReclamarNegocio(v, reintentarPromocion); return;
                default: CerrarReclamar(); return;
            }
        }
        async void AccionSecundariaNegocio()
        {
            var v = ReclamarVista;
            if (v == null || v.Ocupada) return;
            if (v.Paso == PasoReclamar.Confirmar) await EnviarCorreoNegocio(v);
            else if (v.Paso == PasoReclamar.Correo) v.Mostrar(PasoReclamar.Distinto, contacto: contactoNegocio);
            else CerrarReclamar();
        }
        void ErrorNegocio(string error) => MostrarToast(Textos.T(error == ErroresCuenta.InicioReciente ? ClavesTexto.NegocioInicioReciente : ClavesTexto.NegocioError));
        async Task ReclamarNegocio(HojaReclamar v, bool promover)
        {
            v.PonerOcupada(true); reintentarPromocion = promover;
            try
            {
                if (promover || cuentas.Usuario?.CorreoVerificado == false)
                {
                    var recarga = await cuentas.Recargar();
                    if (ReclamarVista != v) return;
                    if (!recarga.Ok)
                    {
                        if (recarga.Error == ErroresCuenta.SinConexion || recarga.Error == ErroresServidor.SinConexion) v.Mostrar(PasoReclamar.SinConexion);
                        else ErrorNegocio(recarga.Error);
                        return;
                    }
                }
                if (cuentas.Negocio == null) { ErrorNegocio(null); return; }
                var r = promover ? await cuentas.Negocio.Promover(v.Lugar.Id) : await cuentas.Negocio.Reclamar(v.Lugar.Id);
                RefrescarNegocio(); // aunque la hoja ya se cerrara: la ficha no debe seguir enseñando «Reclámalo»
                if (ReclamarVista != v) return;
                switch (r.Estado)
                {
                    case EstadoReclamo.Verificada: v.Mostrar(PasoReclamar.Verificada); break;
                    case EstadoReclamo.YaReclamado: v.Mostrar(PasoReclamar.Reclamado); break;
                    case EstadoReclamo.NoPermitido: CerrarReclamar(); ErrorNegocio(null); break;
                    case EstadoReclamo.Fallo:
                        if (r.Error == ErroresServidor.SinConexion) v.Mostrar(PasoReclamar.SinConexion);
                        else ErrorNegocio(r.Error);
                        break;
                    case EstadoReclamo.Pendiente:
                        if (r.Motivo == MotivoReclamo.CorreoNoCoincide)
                        { contactoNegocio = r.ContactoEnmascarado; v.Mostrar(PasoReclamar.Distinto, contacto: contactoNegocio); }
                        else if (r.Motivo == MotivoReclamo.SinContacto) v.Mostrar(PasoReclamar.SinContacto);
                        else
                        {
                            v.Mostrar(PasoReclamar.Confirmar, correoNuevo ?? cuentas.Usuario.Correo);
                            if (!verificacionEnviada) { verificacionEnviada = true; await EnviarCorreoNegocio(v); }
                        }
                        break;
                }
            }
            catch { if (ReclamarVista == v) ErrorNegocio(null); }
            finally { v.PonerOcupada(false); }
        }
        async Task CambiarCorreoNegocio(HojaReclamar v)
        {
            string nuevo = v.Correo.value?.Trim();
            if (!ServicioCuentas.CorreoValido(nuevo)) { v.InvalidarCorreo(); return; }
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.CambiarCorreo(nuevo);
                if (ReclamarVista != v) return;
                if (!r.Ok) { ErrorNegocio(r.Error); return; }
                correoNuevo = nuevo; verificacionEnviada = true;
                v.Mostrar(PasoReclamar.Confirmar, nuevo);
            }
            catch { if (ReclamarVista == v) ErrorNegocio(null); }
            finally { v.PonerOcupada(false); }
        }
        async Task EnviarCorreoNegocio(HojaReclamar v)
        {
            v.PonerOcupada(true);
            try
            {
                var r = correoNuevo == null ? await EnviarVerificacionNegocio() : await cuentas.CambiarCorreo(correoNuevo);
                if (ReclamarVista == v && !r.Ok) ErrorNegocio(r.Error);
            }
            catch { if (ReclamarVista == v) ErrorNegocio(null); }
            finally { v.PonerOcupada(false); }
        }
        // El envío del enlace de verificación a mi correo, común a la hoja de reclamar y al panel «Mi negocio» (8.5)
        Task<Resultado<bool>> EnviarVerificacionNegocio() => cuentas.EnviarVerificacion();
        /// <summary>«Reenviar enlace» del panel de un local pendiente: reenvía el enlace a mi correo y lo dice con un aviso breve.</summary>
        public async Task ReenviarEnlaceNegocio()
        {
            if (reenviandoEnlace || cuentas?.Usuario == null) return;
            reenviandoEnlace = true;
            try
            {
                var r = await EnviarVerificacionNegocio();
                if (r.Ok) MostrarToast(Textos.T(ClavesTexto.NegocioEnviada)); else ErrorNegocio(r.Error);
            }
            catch { ErrorNegocio(null); }
            finally { reenviandoEnlace = false; }
        }
        void CerrarReclamar(bool enfocar = true)
        {
            var v = ReclamarVista; if (v == null) return;
            ReclamarVista = null; TecladoAndroid.PasarToques(false);
            EscalaFuente.Olvidar(v); v.RemoveFromHierarchy(); accesibilidad.QuitarControles(v);
            accesibilidad.Exclusivo = exclusivoAntesNegocio; exclusivoAntesNegocio = null;
            accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
            accesibilidad.Reconstruir();
            if (enfocar && FichaAbierta) accesibilidad.PedirFoco(ficha.NegocioVisible ? (VisualElement)ficha.BotonNegocio : ficha.Titulo);
        }
    }
}
