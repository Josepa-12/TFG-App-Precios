using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Avisar de un precio incorrecto (historia 7.1, parte de la pantalla): la bandera de la ficha de un lugar (sin cuenta pide
    /// cuenta y sigue al entrar; con cuenta de negocio no sale), la hoja «¿Qué está mal?» (modal, encima de la ficha y debajo de
    /// los avisos breves) y el toast con lo que pasó. El envío es de <see cref="ServicioAvisos"/>.
    /// </summary>
    public partial class PantallaMapa
    {
        object exclusivoAntesAvisar;

        /// <summary>La hoja «¿Qué está mal?»; null si no está a la vista.</summary>
        public HojaAvisar AvisarVista { get; private set; }

        public bool AvisarAbierta => AvisarVista != null;

        // Hay servicio de avisos y la sesión no es de negocio (sin cuenta sí sale: pedirá cuenta)
        bool AvisosDisponibles => cuentas?.Avisos != null && (cuentas.Usuario == null || cuentas.Tipo != TipoCuenta.Negocio);

        void CrearAvisos()
        {
            if (ficha == null) return;
            ficha.AvisosDisponibles = () => AvisosDisponibles;
            ficha.PedirAvisar += TocarAvisar;
            ficha.RefrescarAviso();
            if (cuentas != null)
            {
                cuentas.SesionCambiada += AlCambiarSesionAvisos;
                cuentas.TipoCambiado += AlCambiarSesionAvisos;
            }
        }

        void OlvidarAvisos()
        {
            if (ficha != null) ficha.PedirAvisar -= TocarAvisar;
            if (cuentas == null) return;
            cuentas.SesionCambiada -= AlCambiarSesionAvisos;
            cuentas.TipoCambiado -= AlCambiarSesionAvisos;
        }

        // La bandera sale o se va (cuenta de negocio, sesión cerrada); la hoja abierta se cierra si ya no se puede avisar
        void AlCambiarSesionAvisos()
        {
            ficha?.RefrescarAviso();
            if (AvisarVista != null && cuentas?.Avisos?.Puede != true) CerrarAvisar();
            if (FichaAbierta) accesibilidad?.Reconstruir();
        }

        /// <summary>La bandera de la ficha: sin cuenta, la pide y sigue al entrar; con cliente, abre la hoja.</summary>
        void TocarAvisar()
        {
            var lugar = ficha?.Lugar;
            if (lugar == null || !AvisosDisponibles || AvisarVista != null) return;
            cuentas.ExigirCuenta(() =>
            {
                // Entre tanto la ficha pudo cerrarse o cambiar de lugar, o la cuenta resultar de negocio
                if (AvisarVista != null || !FichaAbierta || ficha.Lugar != lugar || cuentas?.Avisos?.Puede != true) return;
                AbrirAvisar(lugar);
            });
        }

        /// <summary>Abre «¿Qué está mal?» para el lugar de la ficha, con los conceptos que la ficha enseña.</summary>
        public void AbrirAvisar(Lugar lugar)
        {
            if (AvisarVista != null || lugar == null) return;
            var conceptos = ficha.Filas.Select(f => f.Concepto).ToList();
            exclusivoAntesAvisar = accesibilidad.Exclusivo;
            var vista = AvisarVista = new HojaAvisar(lugar, conceptos, () => CerrarAvisar(), EnviarAviso);
            vista.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(vista, EscalaFuente.Sistema));
            (raiz.Q("hueco-avisar") ?? raiz.Q("zona-segura-toast")?.parent ?? raiz).Add(vista);
            DeclararAvisar(vista);
            vista.Cambiado += () =>
            {
                if (AvisarVista != vista) return;
                foreach (var c in vista.Chips) accesibilidad.RefrescarEtiqueta(c.boton);
                foreach (var m in vista.Motivos) accesibilidad.RefrescarEtiqueta(m.boton);
                accesibilidad.RefrescarEtiqueta(vista.Enviar);
            };
            accesibilidad.Exclusivo = vista; ModalNuevo();
            accesibilidad.PedirFoco(vista.Titulo);
        }

        void DeclararAvisar(HojaAvisar vista)
        {
            void Texto(Label texto) => accesibilidad.Texto(texto, () => texto.text, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(texto); });
            void Opcion(Button boton, string texto, System.Func<bool> activo, System.Func<bool> elegido, System.Action accion) =>
                accesibilidad.Boton(boton, () => texto, () => { if (activo()) accion(); }, seleccionado: elegido, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(boton); });
            accesibilidad.Texto(vista.Titulo, () => vista.Titulo.text, enModal: true, grupo: vista);
            Texto(vista.Subtitulo);
            accesibilidad.Boton(vista.Cerrar, () => Textos.T(ClavesTexto.AvisarCerrar), () => CerrarAvisar(), enModal: true, grupo: vista);
            Texto(vista.RotuloSobre);
            foreach (var chip in vista.Chips)
            {
                var c = chip;
                Opcion(c.boton, c.nombre, () => vista.ChipActivo(c.id), () => vista.Concepto == c.id, () => vista.ElegirConcepto(c.id));
            }
            Texto(vista.RotuloMotivo);
            foreach (var motivo in vista.Motivos)
            {
                var m = motivo;
                Opcion(m.boton, m.texto, () => vista.MotivoActivo(m.tipo), () => vista.Motivo == m.tipo, () => vista.ElegirMotivo(m.tipo));
            }
            accesibilidad.Boton(vista.Enviar, () => vista.Enviar.text, () => { if (vista.Enviar.enabledInHierarchy) vista.Pulsar(); },
                enModal: true, grupo: vista);
        }

        // Lo que pasó con el aviso: el toast sale delante de la hoja (su zona va encima) y TalkBack lo anuncia. Dado y «ya
        // avisaste» cierran la hoja; un fallo la deja abierta para repetir
        async void EnviarAviso(string concepto, TipoAviso tipo)
        {
            var vista = AvisarVista;
            var servicio = cuentas?.Avisos;
            if (vista == null || servicio == null) return;
            var lugarId = vista.Lugar.Id;
            vista.PonerEnviando(true);
            ResultadoAviso r;
            try { r = await servicio.Avisar(lugarId, concepto, tipo); }
            catch { r = new ResultadoAviso(EstadoAviso.Fallo); }
            vista.PonerEnviando(false);
            bool abierta = AvisarVista == vista;
            if (r.Dado || r.Estado == EstadoAviso.YaAvisado)
            {
                if (abierta) CerrarAvisar();
                MostrarToast(Textos.T(r.Dado ? ClavesTexto.AvisarGracias : ClavesTexto.AvisarYaAvisado));
                return;
            }
            if (abierta && r.Estado == EstadoAviso.NoPermitido) CerrarAvisar(); // sin sesión de cliente: no hay nada que repetir
            MostrarToast(Textos.T(ClavesTexto.AvisarError));
        }

        /// <summary>Cierra la hoja; vuelve la ficha con el foco en la bandera.</summary>
        void CerrarAvisar(bool enfocar = true)
        {
            var vista = AvisarVista;
            if (vista == null) return;
            AvisarVista = null;
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista);
            accesibilidad.Exclusivo = exclusivoAntesAvisar;
            exclusivoAntesAvisar = null;
            accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
            accesibilidad.Reconstruir();
            if (enfocar && FichaAbierta && ficha.AvisarVisible) accesibilidad.PedirFoco(ficha.BotonAvisar);
        }
    }
}
