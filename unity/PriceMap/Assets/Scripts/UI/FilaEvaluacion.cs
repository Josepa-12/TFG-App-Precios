using System;
using PriceMap.Aplicacion;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Casilla de bienvenida e interruptor de Ajustes, con texto que crece y se desplaza.</summary>
    public sealed class FilaEvaluacion : VisualElement
    {
        readonly ServicioEvaluacion servicio;
        readonly Func<string, string> textos;
        public Toggle Casilla { get; }
        public Label Explicacion { get; }
        public event Action<VisualElement> EtiquetaCambiada;
        public FilaEvaluacion(ServicioEvaluacion servicio, Func<string, string> textos, bool interruptor = false)
        {
            this.servicio = servicio; this.textos = textos;
            AddToClassList("evaluacion");
            EnableInClassList("evaluacion--interruptor", interruptor);
            Casilla = new Toggle(textos(ClavesTexto.EvaluacionParticipar)) { name = "evaluacion-participar" };
            Casilla.AddToClassList("evaluacion__casilla"); Casilla.AddToClassList("t-body");
            Casilla.RegisterValueChangedCallback(e => servicio.Elegir(e.newValue));
            Add(Casilla);
            Explicacion = new Label(textos(ClavesTexto.EvaluacionExplicacion)) { name = "evaluacion-explicacion" };
            Explicacion.AddToClassList("evaluacion__explicacion"); Explicacion.AddToClassList("t-meta");
            Add(Explicacion);
            servicio.Cambiado += Actualizar;
            Actualizar();
        }
        public string Valor => textos(servicio.Participa ? ClavesTexto.EvaluacionSi : ClavesTexto.EvaluacionNo);
        public void Alternar() => servicio.Elegir(!servicio.Participa);
        void Actualizar()
        {
            Casilla.SetValueWithoutNotify(servicio.Participa);
            EnableInClassList("evaluacion--activa", servicio.Participa);
            EtiquetaCambiada?.Invoke(Casilla);
        }
        public void Olvidar() => servicio.Cambiado -= Actualizar;
        public PantallaBienvenida.ControlLector Control(Func<bool> visible) => new PantallaBienvenida.ControlLector
        {
            Elemento = Casilla, Etiqueta = () => textos(ClavesTexto.EvaluacionParticipar), Valor = () => Valor,
            Accion = Alternar, Seleccionado = () => servicio.Participa, Visible = visible,
            Rol = UnityEngine.Accessibility.AccessibilityRole.Toggle
        };
    }
}
