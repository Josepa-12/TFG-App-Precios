using System;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Ofertas del negocio (historia 8.4): el bloque «Ofertas» de la ficha con «¿Ya no está vigente?» (un aviso de la 7.1 con
    /// el motivo «oferta caducada»), la etiqueta «%» del marcador y, para el dueño verificado, la sección «Ofertas» dentro de
    /// «Editar precios» con su formulario. Lo que decide qué oferta vale es <see cref="ServicioOfertas"/> al leer (AD-3).
    /// </summary>
    public partial class PantallaMapa
    {
        void CrearOfertas()
        {
            if (ficha != null)
            {
                ficha.OfertasDe = id => cuentas?.Ofertas?.Vigentes(id);
                ficha.PedirAvisarOferta += TocarAvisarOferta;
            }
            if (cuentas?.Ofertas == null) return;
            cuentas.Ofertas.Cambiado += AlCambiarOfertas;
            cuentas.Ofertas.EstadoCambiado += AlCambiarOfertas;
            cuentas.Ofertas.Rechazada += AlRechazarOferta;
        }

        void OlvidarOfertas()
        {
            if (ficha != null) ficha.PedirAvisarOferta -= TocarAvisarOferta;
            if (cuentas?.Ofertas == null) return;
            cuentas.Ofertas.Cambiado -= AlCambiarOfertas;
            cuentas.Ofertas.EstadoCambiado -= AlCambiarOfertas;
            cuentas.Ofertas.Rechazada -= AlRechazarOferta;
        }

        /// <summary>Marca el marcador con «%» si su lugar tiene alguna oferta vigente (lo llama el repintado de los aportes).</summary>
        void PonerOfertaMarcador(MarcadorLugar m) => m.CambiarOferta(cuentas?.Ofertas?.Hay(m.Lugar.Id) == true);

        // Las ofertas del editor se ponen al día (también lo que llega de otro móvil)
        void AlCambiarOfertas(string lugarId)
        {
            var v = EditorVista;
            if (v != null && v.Paso == PasoEditor.Lista && v.Dialogo == null && lugarId == v.Lugar.Id) MostrarListaEditor();
        }

        void AlRechazarOferta(string error) => MostrarToast(Textos.T(ClavesTexto.OfertaEditorRechazada));

        // «¿Ya no está vigente?»: sin cuenta, la pide y sigue al entrar; el aviso es el de la 7.1 sobre «oferta-<id>»
        void TocarAvisarOferta(Oferta oferta)
        {
            var lugar = ficha?.Lugar;
            if (lugar == null || oferta == null || !AvisosDisponibles) return;
            cuentas.ExigirCuenta(() =>
            {
                if (!FichaAbierta || ficha.Lugar != lugar || cuentas?.Avisos?.Puede != true) return;
                _ = EnviarAvisoOferta(lugar.Id, oferta);
            });
        }

        async Task EnviarAvisoOferta(string lugarId, Oferta oferta)
        {
            ResultadoAviso r;
            try { r = await cuentas.Avisos.Avisar(lugarId, ReglaOferta.ConceptoAviso(oferta.Id), TipoAviso.OfertaCaducada); }
            catch { r = new ResultadoAviso(EstadoAviso.Fallo); }
            MostrarToast(Textos.T(r.Dado ? ClavesTexto.AvisarGracias : r.Estado == EstadoAviso.YaAvisado ? ClavesTexto.AvisarYaAvisado : ClavesTexto.AvisarError));
        }

        // ---- Editor del dueño: sección «Ofertas» al final de «Editar precios» ----

        static string DetalleOferta(Oferta o) =>
            (o.PrecioCent.HasValue ? Textos.T(ClavesTexto.OfertaPrecio, FormatoPrecio.Euros(o.PrecioCent.Value)) + " · " : "")
            + Textos.T(ClavesTexto.OfertaHasta, BloqueOfertas.Fecha(ReglaOferta.UltimoDia(o)));

        void PintarOfertasEditor()
        {
            var v = EditorVista; var s = cuentas?.Ofertas;
            if (v == null || s == null) return;
            var id = v.Lugar.Id;
            var items = s.Publicadas(id).Select(o => new ItemOferta(o.Id, o.Texto, DetalleOferta(o))).ToList();
            v.MostrarOfertas(items, o => { _ = BorrarOfertaEditor(o); }, NuevaOfertaEditor, s.Estado(id), () => s.Reintentar(id));
        }

        bool OfertasCargadas => EditorVista != null && cuentas?.Ofertas != null && cuentas.Ofertas.Estado(EditorVista.Lugar.Id) == EstadoLectura.Cargada;

        void NuevaOfertaEditor()
        {
            var v = EditorVista; if (v == null || v.Ocupada || !OfertasCargadas || !cuentas.Ofertas.Puede) return;
            v.MostrarOferta(new EditorOferta(cuentas.Ofertas.Ahora.ToLocalTime(), () => { _ = PublicarOfertaEditor(); }));
            accesibilidad.PedirFoco(v.Titulo);
        }

        async Task PublicarOfertaEditor()
        {
            var v = EditorVista; var e = v?.Oferta;
            if (v == null || e == null || v.Ocupada || v.Paso != PasoEditor.Oferta) return;
            CamposEditor.PonerError(e.ErrorEnvio, null);
            if (!OfertasCargadas) { CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.OfertaEditorNoCargado)); return; }
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.Ofertas.Publicar(v.Lugar.Id, e.Texto.value, e.LeerPrecio(), e.Fin.Dia);
                if (EditorVista != v) return;
                if (r.Estado == EstadoOferta.Invalida) { e.MostrarErrores(r.Errores); return; }
                if (r.Estado == EstadoOferta.Demasiadas) { CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.OfertaEditorTope)); return; }
                if (r.Ok)
                {
                    MostrarToast(Textos.T(r.Estado == EstadoOferta.EnCola ? ClavesTexto.OfertaEditorPublicadaCola : ClavesTexto.OfertaEditorPublicada));
                    MostrarListaEditor(); accesibilidad.PedirFoco(v.Titulo);
                }
                else if (r.Estado == EstadoOferta.NoPermitido) { CerrarEditorPrecios(); MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso)); }
                else CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.OfertaEditorError));
            }
            catch { if (EditorVista == v) CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.OfertaEditorError)); }
            finally { if (EditorVista == v) v.PonerOcupada(false); }
        }

        async Task BorrarOfertaEditor(ItemOferta item)
        {
            var v = EditorVista;
            if (v == null || v.Ocupada || v.Paso != PasoEditor.Lista || v.Dialogo != null) return;
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.Ofertas.Borrar(v.Lugar.Id, item.Id);
                if (EditorVista != v) return;
                if (r.Ok) { MostrarToast(Textos.T(ClavesTexto.OfertaEditorBorrada)); MostrarListaEditor(); accesibilidad.PedirFoco(v.Titulo); }
                else if (r.Estado == EstadoOferta.NoPermitido) { CerrarEditorPrecios(); MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso)); }
                else MostrarToast(Textos.T(ClavesTexto.OfertaEditorError));
            }
            catch { if (EditorVista == v) MostrarToast(Textos.T(ClavesTexto.OfertaEditorError)); }
            finally { if (EditorVista == v) v.PonerOcupada(false); }
        }
    }
}
