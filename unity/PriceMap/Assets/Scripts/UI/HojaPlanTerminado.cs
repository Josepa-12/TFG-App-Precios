using System;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «¡Plan terminado!» (historia 9.3; maqueta: hoja inferior con la marca verde): el resumen («Has recorrido 3 paradas ·
    /// gasto estimado …»), «Cerrar» y «Vaciar plan». El plan se conserva hasta que se vacía. No toca el servicio: lanza
    /// eventos y PantallaMapa (PantallaMapaRecorrido) hace el resto.
    /// </summary>
    public sealed class HojaPlanTerminado : VisualElement
    {
        readonly IconoPlan marcaIcono;
        public Label Titulo { get; }
        public Label Resumen { get; }
        public Label Nota { get; }
        public Button Cerrar { get; }
        public Button Vaciar { get; }
        public event Action PedirCerrar, PedirVaciar;
        /// <summary>Cambió el tema: la marca se dibuja otra vez con el color nuevo.</summary>
        public void Repintar() => marcaIcono.MarkDirtyRepaint();
        public void PulsarCerrar() => PedirCerrar?.Invoke();
        public void PulsarVaciar() => PedirVaciar?.Invoke();

        public HojaPlanTerminado(string resumen, Func<string, string> textos = null)
        {
            textos ??= c => Textos.T(c);
            name = "plan-terminado";
            AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) PedirCerrar?.Invoke(); });
            var hoja = new VisualElement { name = "plan-terminado-hoja" };
            hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("plan-terminado");
            Add(hoja);
            var marca = new VisualElement { name = "plan-terminado-marca", pickingMode = PickingMode.Ignore }; marca.AddToClassList("plan-terminado__marca"); hoja.Add(marca);
            var icono = marcaIcono = new IconoPlan(GlifoPlan.Check); icono.AddToClassList("plan-terminado__icono"); marca.Add(icono);
            Titulo = HojaPregunta.Texto(textos(ClavesTexto.PlanTerminadoTitulo), "t-title"); Titulo.AddToClassList("plan-terminado__titulo"); hoja.Add(Titulo);
            Resumen = HojaPregunta.Texto(resumen, "t-body"); Resumen.AddToClassList("plan-terminado__resumen"); hoja.Add(Resumen);
            var botones = new VisualElement(); botones.AddToClassList("plan-terminado__botones"); hoja.Add(botones);
            Cerrar = new Button(() => PedirCerrar?.Invoke()) { name = "plan-terminado-cerrar", text = textos(ClavesTexto.PlanTerminadoCerrar) };
            Cerrar.AddToClassList("plan-boton-ruta"); Cerrar.AddToClassList("t-label"); botones.Add(Cerrar);
            Vaciar = new Button(() => PedirVaciar?.Invoke()) { name = "plan-terminado-vaciar", text = textos(ClavesTexto.PlanVaciar) };
            Vaciar.AddToClassList("plan-boton-ruta"); Vaciar.AddToClassList("plan-boton-ruta--principal"); Vaciar.AddToClassList("t-label"); botones.Add(Vaciar);
            Nota = HojaPregunta.Texto(textos(ClavesTexto.PlanTerminadoNota), "t-caption"); Nota.AddToClassList("plan-terminado__nota"); hoja.Add(Nota);
        }
    }
}
