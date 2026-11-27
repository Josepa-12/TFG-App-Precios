using System;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public sealed class BotonPendientes : BotonRedondo
    {
        /// <summary>Alto del botón (el de `.boton-pendientes` en el USS).</summary>
        public const float Alto = 56f;
        /// <summary>Separación entre la cápsula plegada y el botón.</summary>
        public const float Separacion = 12f;
        /// <summary>Lo que sube lo que va encima del botón (la atribución) cuando se ve.</summary>
        public const float Hueco = Alto + Separacion;
        public Label Numero { get; }
        public int Cantidad { get; private set; }
        public string Anuncio => Cantidad == 0 ? Textos.T(ClavesTexto.PreguntasNinguna)
            : Textos.Formatear(Textos.T(ClavesTexto.PreguntasAnuncio), Cantidad);

        public BotonPendientes(Action pulsar) : base(Icono.Euro, pulsar)
        {
            name = "boton-pendientes";
            AddToClassList("boton-pendientes");
            Numero = new Label { pickingMode = PickingMode.Ignore };
            Numero.AddToClassList("boton-pendientes__numero");
            Add(Numero);
            Poner(0);
        }
        public void Poner(int cantidad)
        {
            Cantidad = cantidad;
            SetEnabled(cantidad > 0);
            EnableInClassList("boton-pendientes--activo", cantidad > 0);
            Numero.text = cantidad > 9 ? "9+" : cantidad.ToString();
            Numero.style.display = cantidad > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }
    }
}
