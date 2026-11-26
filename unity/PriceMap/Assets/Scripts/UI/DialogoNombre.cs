using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace PriceMap.UI
{
    public sealed class DialogoNombre : ExplicacionUbicacion
    {
        readonly Action<string> guardar;
        public TextField Campo { get; }
        public Label Contador { get; }
        public DialogoNombre(string nombre, Action<string> guardar, Action cancelar, Func<string, string> textos = null)
            : base("favorito-nombre", ClavesTexto.FavoritosGuardar,
                ("guardar", ClavesTexto.FavoritosNombreGuardar, null),
                ("cancelar", ClavesTexto.FavoritosNombreCancelar, cancelar), textos)
        {
            this.guardar = guardar;
            var t = textos ?? Textos.T;
            AddToClassList("dialogo-nombre");
            var caja = new VisualElement(); caja.AddToClassList("cuenta-form__caja");
            Campo = new TextField { name = "favorito-nombre-campo", maxLength = 40, value = nombre.Length > 40 ? nombre.Substring(0, 40) : nombre };
            Campo.AddToClassList("cuenta-form__texto"); Campo.AddToClassList("t-body");
            caja.Add(Campo); Tarjeta.Insert(1, caja);
            Contador = new Label(); Contador.AddToClassList("t-caption"); Contador.AddToClassList("dialogo-nombre__contador");
            Tarjeta.Insert(2, Contador);
            void Actualizar()
            {
                if (Campo.value.Length > 40) Campo.SetValueWithoutNotify(Campo.value.Substring(0, 40));
                Contador.text = Textos.Formatear(t(ClavesTexto.FavoritosNombreContador), Campo.value.Length);
                Principal.SetEnabled(!string.IsNullOrWhiteSpace(Campo.value));
            }
            Campo.RegisterValueChangedCallback(_ => Actualizar());
            Campo.RegisterCallback<FocusInEvent>(_ => TecladoAndroid.PasarToques(true), TrickleDown.TrickleDown);
            Campo.RegisterCallback<FocusOutEvent>(_ => TecladoAndroid.PasarToques(false), TrickleDown.TrickleDown);
            Principal.clicked += Guardar;
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));
            schedule.Execute(() =>
            {
                float escala = panel == null || Screen.height == 0 ? 1f : panel.visualTree.worldBound.height / Screen.height;
                AjustarTeclado(TecladoAndroid.Alto * escala);
            }).Every(200);
            Actualizar(); Mostrar(true);
        }
        public void Enfocar() { Campo.Focus(); Campo.SelectAll(); }
        public void Guardar() { if (Principal.enabledSelf) guardar(Campo.value.Trim()); }
        public void AjustarTeclado(float alto) => style.paddingBottom = alto;
        public void Cerrar()
        {
            Campo.Blur();
            if (Campo.touchScreenKeyboard != null) Campo.touchScreenKeyboard.active = false;
            TecladoAndroid.PasarToques(false);
            EscalaFuente.Olvidar(this); RemoveFromHierarchy();
        }
    }
}
