using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// El texto del aviso de privacidad completo (historia 3.1), sin el título: lo ponen la bienvenida y Ajustes ▸ Privacidad
    /// (historia 3.5, parte 2) con los mismos textos. El nombre del responsable y el correo se pueden seleccionar.
    /// </summary>
    public static class AvisoPrivacidad
    {
        /// <summary>Lo puesto: los textos en el orden en que se leen (apartados, párrafos y el correo).</summary>
        public sealed class Partes
        {
            public List<Label> Textos { get; } = new List<Label>();
            public Label Responsable { get; internal set; }
            public Label Correo { get; internal set; }
        }

        /// <summary>Añade los apartados y el correo al final de ese contenedor.</summary>
        public static Partes Poner(VisualElement destino, Func<string, string> textos)
        {
            var partes = new Partes();
            Apartado(destino, textos, partes, ClavesTexto.AvisoDatosTitulo, ClavesTexto.AvisoDatos);
            Apartado(destino, textos, partes, ClavesTexto.AvisoSaleTitulo, ClavesTexto.AvisoSale);
            Apartado(destino, textos, partes, ClavesTexto.AvisoGuardaTitulo, ClavesTexto.AvisoGuarda);
            partes.Responsable = Apartado(destino, textos, partes, ClavesTexto.AvisoResponsableTitulo, ClavesTexto.AvisoResponsable);
            partes.Responsable.AddToClassList("bienvenida__responsable");
            partes.Correo = Texto(destino, textos, partes, "bienvenida-correo", "bienvenida__parrafo", "t-body", ClavesTexto.AvisoCorreo);
            Seleccionable(partes.Responsable);
            Seleccionable(partes.Correo);
            return partes;
        }

        static Label Apartado(VisualElement destino, Func<string, string> textos, Partes partes, string claveTitulo, string claveTexto)
        {
            Texto(destino, textos, partes, "bienvenida-apartado", "bienvenida__apartado", "t-heading", claveTitulo);
            return Texto(destino, textos, partes, "bienvenida-parrafo", "bienvenida__parrafo", "t-body", claveTexto);
        }

        static Label Texto(VisualElement destino, Func<string, string> textos, Partes partes, string nombre, string clase,
            string tipografia, string clave)
        {
            var l = new Label(textos(clave)) { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            destino.Add(l);
            partes.Textos.Add(l);
            return l;
        }

        /// <summary>Su texto se puede seleccionar (y copiar).</summary>
        public static void Seleccionable(Label l)
        {
            l.pickingMode = PickingMode.Position;
            l.selection.isSelectable = true;
        }
    }
}
