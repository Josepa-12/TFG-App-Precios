using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;

namespace PriceMap.Adaptadores.Datos
{
    /// <summary>
    /// Conceptos sugeridos para el primer precio (historia 4.7), de Assets/Datos/Resources/conceptos-sugeridos.json:
    /// por tipo de lugar y, si el tipo no está, el grupo por defecto de su plantilla. Si el fichero no se puede leer,
    /// solo el grupo por defecto (que también está aquí). Se lee una vez.
    /// </summary>
    public class CatalogoConceptosJson : ICatalogoConceptos
    {
        public const string Recurso = "conceptos-sugeridos";

        static readonly IReadOnlyList<ConceptoSugerido> ServicioPorDefecto = new[] { new ConceptoSugerido("servicio", "Servicio", "servicio") };
        static readonly IReadOnlyList<ConceptoSugerido> OcioPorDefecto = new[] { new ConceptoSugerido("entrada", "Entrada", "persona") };

        readonly string texto, recurso;
        bool leido;
        Dictionary<string, IReadOnlyList<ConceptoSugerido>> porTipo = new Dictionary<string, IReadOnlyList<ConceptoSugerido>>();
        Dictionary<Plantilla, IReadOnlyList<ConceptoSugerido>> porPlantilla = new Dictionary<Plantilla, IReadOnlyList<ConceptoSugerido>>();

        /// <summary>Lee el JSON empaquetado en Resources.</summary>
        public CatalogoConceptosJson() : this(Recurso, true) { }

        /// <summary>Lee este texto JSON (pruebas).</summary>
        public CatalogoConceptosJson(string texto) { this.texto = texto; }

        /// <summary>Lee otro recurso de Resources (pruebas). El bool solo distingue esta firma.</summary>
        internal CatalogoConceptosJson(string recurso, bool desdeRecurso) { this.recurso = recurso; }

        /// <summary>Falso si el fichero no se pudo leer (solo hay grupos por defecto).</summary>
        public bool Leido { get { Leer(); return porTipo.Count > 0; } }

        public IReadOnlyList<ConceptoSugerido> Sugeridos(string tipo, Plantilla plantilla)
        {
            if (plantilla == Plantilla.Hosteleria) return Array.Empty<ConceptoSugerido>();
            Leer();
            if (tipo != null && porTipo.TryGetValue(tipo, out var deTipo)) return deTipo;
            if (porPlantilla.TryGetValue(plantilla, out var deFichero)) return deFichero;
            return plantilla == Plantilla.Ocio ? OcioPorDefecto : ServicioPorDefecto;
        }

        void Leer()
        {
            if (leido) return;
            leido = true;
            try
            {
                var json = texto;
                if (recurso != null)
                {
                    var asset = Resources.Load<TextAsset>(recurso);
                    if (asset == null) { Avisar($"no se encuentra el recurso '{recurso}'"); return; }
                    json = asset.text;
                    Resources.UnloadAsset(asset);
                }
                var datos = JsonUtility.FromJson<DatosJson>(json ?? "");
                if (datos?.tipos == null || datos.tipos.Length == 0) throw new FormatException("no tiene la lista 'tipos'");
                var tipos = new Dictionary<string, IReadOnlyList<ConceptoSugerido>>();
                foreach (var g in datos.tipos)
                {
                    if (g == null || string.IsNullOrWhiteSpace(g.tipo)) throw new FormatException("hay un grupo sin tipo");
                    if (tipos.ContainsKey(g.tipo)) throw new FormatException($"tipo repetido '{g.tipo}'");
                    tipos[g.tipo] = Conceptos(g.conceptos, g.tipo);
                }
                var plantillas = new Dictionary<Plantilla, IReadOnlyList<ConceptoSugerido>>();
                if (datos.porDefecto != null)
                    foreach (var g in datos.porDefecto)
                    {
                        Plantilla p;
                        switch (g?.plantilla)
                        {
                            case "servicio": p = Plantilla.ServicioLocal; break;
                            case "ocio": p = Plantilla.Ocio; break;
                            default: throw new FormatException($"plantilla por defecto desconocida ('{g?.plantilla}')");
                        }
                        if (plantillas.ContainsKey(p)) throw new FormatException($"plantilla repetida '{g.plantilla}'");
                        plantillas[p] = Conceptos(g.conceptos, g.plantilla);
                    }
                porTipo = tipos; porPlantilla = plantillas;
            }
            catch (Exception e) { Avisar("el fichero está dañado: " + e.Message); }
        }

        static IReadOnlyList<ConceptoSugerido> Conceptos(ConceptoJson[] conceptos, string grupo)
        {
            if (conceptos == null || conceptos.Length == 0) throw new FormatException($"'{grupo}' no tiene conceptos");
            var lista = new List<ConceptoSugerido>(conceptos.Length);
            var ids = new HashSet<string>();
            foreach (var c in conceptos)
            {
                if (c == null) throw new FormatException($"'{grupo}' tiene un concepto vacío");
                var s = new ConceptoSugerido(c.id, c.nombre, c.unidad);   // lanza si el id no cumple el patrón
                if (!ids.Add(s.Id)) throw new FormatException($"'{grupo}' repite '{s.Id}'");
                lista.Add(s);
            }
            return lista.AsReadOnly();
        }

        // Aviso y no error: sin catálogo la app sigue con el grupo por defecto
        static void Avisar(string motivo) =>
            Debug.LogWarning("PriceMap: conceptos sugeridos por defecto: " + motivo + ".");

#pragma warning disable 0649
        [Serializable] class DatosJson { public GrupoJson[] porDefecto; public GrupoJson[] tipos; }
        [Serializable] class GrupoJson { public string tipo; public string plantilla; public ConceptoJson[] conceptos; }
        [Serializable] class ConceptoJson { public string id; public string nombre; public string unidad; }
#pragma warning restore 0649
    }
}
