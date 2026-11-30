using System;
using System.Collections.Generic;
using System.Linq;

namespace PriceMap.Dominio
{
    public sealed class OpcionPregunta
    {
        public string ConceptoId { get; }
        public string NombreConcepto { get; }
        public CondicionVariante Condicion { get; }
        public PrecioMostrado Precio { get; }
        public int? ImporteCent => Precio.Valor is ValorPrecio v &&
            (v.Forma == FormaPrecio.Fijo || v.Forma == FormaPrecio.Desde) ? v.ImporteCent : (int?)null;
        internal OpcionPregunta(string id, string nombre, CondicionVariante condicion, FuentesPrecio fuentes, DateTime ahora)
        { ConceptoId = id; NombreConcepto = nombre; Condicion = condicion; Precio = CalculadoraPrecio.Calcular(fuentes, ahora); }
    }

    /// <summary>Transiciones puras; no escribe ni conoce cuentas, reloj o servidor.</summary>
    public sealed class FlujoPregunta
    {
        readonly Stack<PasoPregunta> anteriores = new Stack<PasoPregunta>();
        public PasoPregunta Paso { get; private set; } = PasoPregunta.HasIdo;
        public IReadOnlyList<OpcionPregunta> Opciones { get; }
        public OpcionPregunta Elegida { get; private set; }
        /// <summary>Hostelería: tras «Sí» se pide el tramo de gasto por persona, aunque haya conceptos.</summary>
        public bool EsHosteleria { get; }
        public TramoGasto TramoElegido { get; private set; }
        public int? ImporteCent => Elegida?.ImporteCent;
        public int ImporteInicial => ImporteCent ??
            (Elegida?.Precio.Valor is ValorPrecio v && v.Forma == FormaPrecio.Rango
                ? v.MinCent : ParametrosNegocio.PrecioInicialCent);
        public FlujoPregunta(Lugar lugar, DateTime ahora)
        {
            if (lugar == null) throw new ArgumentNullException(nameof(lugar));
            var opciones = new List<OpcionPregunta>();
            foreach (var c in lugar.Conceptos)
            {
                opciones.Add(new OpcionPregunta(c.Id, c.Nombre, null, c.Fuentes, ahora));
                foreach (var v in c.Variantes)
                    opciones.Add(new OpcionPregunta(v.Id, c.Nombre, v.Condicion, v.Fuentes, ahora));
            }
            Opciones = opciones.AsReadOnly();
            EsHosteleria = lugar.Plantilla == Plantilla.Hosteleria;
        }
        void Ir(PasoPregunta paso) { anteriores.Push(Paso); Paso = paso; }
        void Exigir(PasoPregunta paso) { if (Paso != paso) throw new InvalidOperationException("Respuesta fuera de paso."); }
        public void HasIdo(bool si)
        {
            Exigir(PasoPregunta.HasIdo);
            if (!si) Ir(PasoPregunta.GraciasNoFui);
            else if (EsHosteleria) Ir(PasoPregunta.Tramo);
            else if (Opciones.Count == 0) Ir(PasoPregunta.Gracias);
            else if (Opciones.Count == 1) { Elegida = Opciones[0]; Ir(Precio()); }
            else Ir(PasoPregunta.QueUsaste);
        }
        PasoPregunta Precio() => ImporteCent.HasValue ? PasoPregunta.TeCosto : PasoPregunta.OtroPrecio;
        public void Elegir(string conceptoId)
        {
            Exigir(PasoPregunta.QueUsaste);
            Elegida = Opciones.FirstOrDefault(o => o.ConceptoId == conceptoId) ?? throw new ArgumentException("Opción desconocida.");
            Ir(Precio());
        }
        public void OtroPrecio() { Exigir(PasoPregunta.TeCosto); Ir(PasoPregunta.OtroPrecio); }
        /// <summary>Marca el tramo que se va a enviar; el paso no cambia hasta <see cref="Enviado"/>.</summary>
        public TramoGasto ElegirTramo(int indice)
        {
            Exigir(PasoPregunta.Tramo);
            if (indice < 0 || indice >= TramoGasto.Todos.Count) throw new ArgumentException("Tramo desconocido.");
            return TramoElegido = TramoGasto.Todos[indice];
        }
        public void Enviado()
        {
            if (Paso != PasoPregunta.OtroPrecio && Paso != PasoPregunta.Tramo) throw new InvalidOperationException("Respuesta fuera de paso.");
            Ir(PasoPregunta.Gracias);
        }
        public void Confirmar() { Exigir(PasoPregunta.TeCosto); Ir(PasoPregunta.Gracias); }
        /// <summary>False en el primer paso: la aplicación debe aplazar.</summary>
        public bool Atras()
        {
            if (Paso == PasoPregunta.Gracias || Paso == PasoPregunta.GraciasNoFui || anteriores.Count == 0) return false;
            Paso = anteriores.Pop();
            return true;
        }
    }
}
