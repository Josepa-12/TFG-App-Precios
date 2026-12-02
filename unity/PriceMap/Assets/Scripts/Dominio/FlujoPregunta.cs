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
        public PrecioMostrado Precio { get; private set; }
        /// <summary>Historia 7.2: su precio está en revisión (o el negocio puede haber cerrado); se fija al decir «Sí».</summary>
        public bool EnRevision => Precio.EnRevision;
        /// <summary>
        /// Historia 7.2: se pregunta «¿Sigue costando X €?»: en revisión y con un precio fijo. Con «desde», rango o tramo el
        /// paso del precio es el normal.
        /// </summary>
        public bool PideConfirmar => EnRevision && Precio.Valor is ValorPrecio v && v.Forma == FormaPrecio.Fijo;
        internal void PonerRevision(bool enRevision, bool posibleCierre) => Precio = Precio.ConRevision(enRevision, posibleCierre);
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
        public IReadOnlyList<OpcionPregunta> Opciones { get; private set; }
        public OpcionPregunta Elegida { get; private set; }
        /// <summary>Historia 7.2: el concepto elegido está en revisión.</summary>
        public bool EnRevision => Elegida?.EnRevision == true;
        /// <summary>Historia 7.2: el paso del precio pregunta «¿Sigue costando X €?» (en revisión y con precio fijo).</summary>
        public bool PideConfirmar => Elegida?.PideConfirmar == true;
        /// <summary>Hostelería: tras «Sí» se pide el tramo de gasto por persona, aunque haya conceptos.</summary>
        public bool EsHosteleria { get; }
        public IReadOnlyList<string> Criterios { get; }
        public TramoGasto TramoElegido { get; private set; }
        public int? ImporteCent => Elegida?.ImporteCent;
        public int ImporteInicial => ImporteCent ??
            (Elegida?.Precio.Valor is ValorPrecio v && v.Forma == FormaPrecio.Rango
                ? v.MinCent : ParametrosNegocio.PrecioInicialCent);
        /// <summary>Pionero (4.7): conceptos que se proponen si el sitio no tiene ninguno y no es de hostelería; si no, vacía.</summary>
        public IReadOnlyList<ConceptoSugerido> Sugeridos { get; }
        /// <summary>Tras «Sí» se pide el primer precio de un concepto sugerido.</summary>
        public bool EsPionero => Sugeridos.Count > 0;
        public ConceptoSugerido SugeridoElegido { get; private set; }
        readonly Func<Revision> revision;
        /// <summary>El negocio puede haber cerrado (historia 7.2), tal como estaba al decir «Sí»; false antes.</summary>
        public bool PosibleCierre { get; private set; }
        /// <param name="revision">
        /// Historia 7.2: qué está en revisión. Se lee al decir «Sí» (los avisos del lugar tardan en llegar tras abrir la
        /// pregunta) y entonces se queda: los conceptos en revisión salen primero en «Qué usaste».
        /// </param>
        public FlujoPregunta(Lugar lugar, DateTime ahora, IReadOnlyList<ConceptoSugerido> sugeridos = null, Func<Revision> revision = null)
        {
            this.revision = revision;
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
            Criterios = CriteriosValoracion.De(lugar.Plantilla);
            Sugeridos = EsHosteleria || opciones.Count > 0 || sugeridos == null
                ? (IReadOnlyList<ConceptoSugerido>)Array.Empty<ConceptoSugerido>()
                : sugeridos.Where(s => s != null).ToList().AsReadOnly();
        }
        void Ir(PasoPregunta paso) { anteriores.Push(Paso); Paso = paso; }
        void Exigir(PasoPregunta paso) { if (Paso != paso) throw new InvalidOperationException("Respuesta fuera de paso."); }
        // Historia 7.2: los conceptos en revisión primero (sin mover el resto) y con su marca
        void AplicarRevision()
        {
            Revision r;
            try { r = revision?.Invoke() ?? Revision.Ninguna; }
            catch (Exception) { r = Revision.Ninguna; }
            PosibleCierre = r.PosibleCierre;
            foreach (var o in Opciones) o.PonerRevision(r.EnRevision(o.ConceptoId), r.PosibleCierre);
            if (Opciones.Any(o => o.EnRevision))
                Opciones = Opciones.Where(o => o.EnRevision).Concat(Opciones.Where(o => !o.EnRevision)).ToList().AsReadOnly();
        }
        public void HasIdo(bool si)
        {
            Exigir(PasoPregunta.HasIdo);
            if (si) AplicarRevision();
            if (!si) Ir(PasoPregunta.GraciasNoFui);
            else if (EsHosteleria) Ir(PasoPregunta.Tramo);
            else if (Opciones.Count == 0) Ir(EsPionero ? PasoPregunta.Pionero : PasoPregunta.Gracias);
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
        /// <summary>Pionero: el concepto sugerido elegido; sigue con la regla de precio (10 € de partida).</summary>
        public void ElegirSugerido(string id)
        {
            Exigir(PasoPregunta.Pionero);
            SugeridoElegido = Sugeridos.FirstOrDefault(s => s.Id == id) ?? throw new ArgumentException("Sugerido desconocido.");
            Ir(PasoPregunta.OtroPrecio);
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
            Ir(Criterios.Count > 0 ? PasoPregunta.Valorar : PasoPregunta.Gracias);
        }
        public void Confirmar() { Exigir(PasoPregunta.TeCosto); Ir(Criterios.Count > 0 ? PasoPregunta.Valorar : PasoPregunta.Gracias); }
        public void Valorar() { Exigir(PasoPregunta.Valorar); Ir(PasoPregunta.Gracias); }
        public void Saltar() { Exigir(PasoPregunta.Valorar); Ir(PasoPregunta.Gracias); }
        /// <summary>False en el primer paso: la aplicación debe aplazar.</summary>
        public bool Atras()
        {
            if (Paso == PasoPregunta.Valorar) return false;
            if (Paso == PasoPregunta.Gracias || Paso == PasoPregunta.GraciasNoFui || anteriores.Count == 0) return false;
            Paso = anteriores.Pop();
            return true;
        }
    }
}
