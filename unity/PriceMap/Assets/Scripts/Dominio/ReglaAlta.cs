using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace PriceMap.Dominio
{
    /// <summary>Qué campo del alta de un local nuevo está mal (historia 8.2).</summary>
    public enum ErrorAlta { NombreCorto, NombreLargo, TipoNoValido, FueraDeZona, DireccionLarga, CorreoNoValido }

    /// <summary>
    /// Reglas puras del alta de un local nuevo (8.2a): nombre, tipo (los 29 de los datos, por plantilla), zona de Sanlúcar,
    /// dirección, correo e id. Las reglas de Firestore (<c>lugares/{id}</c>) repiten estos límites y estas listas.
    /// </summary>
    public static class ReglaAlta
    {
        public const int NombreMinimo = 3, NombreMaximo = 60, DireccionMaxima = 200, CorreoMaximo = 120;
        /// <summary>Rectángulo de Sanlúcar con margen (los datos reales caen en 36,749–36,809 y −6,397–−6,323).</summary>
        public const double LatitudMinima = 36.70, LatitudMaxima = 36.86, LongitudMinima = -6.46, LongitudMaxima = -6.25;
        /// <summary>Prefijo del id de un local dado de alta; el resto son 20 caracteres [a-z0-9].</summary>
        public const string PrefijoId = "alta-";

        static readonly Dictionary<Plantilla, string[]> TiposPorPlantilla = new Dictionary<Plantilla, string[]>
        {
            [Plantilla.ServicioLocal] = new[] { "Barbería", "Centro de belleza", "Clínica dental", "Clínica médica", "Clínica privada",
                "Fisioterapia", "Lavandería", "Peluquería", "Taller", "Veterinario" },
            [Plantilla.Hosteleria] = new[] { "Bar", "Cafetería", "Comida rápida", "Discoteca", "Heladería", "Pub", "Restaurante", "Taberna" },
            [Plantilla.Ocio] = new[] { "Aparcamiento", "Campo de fútbol", "Centro deportivo", "Cine", "Club de golf", "Club náutico",
                "Monumento", "Piscina", "Pista de pádel", "Recinto deportivo", "Visita turística" },
        };
        static readonly Regex Correo = new Regex(@"\A[^@\s]+@[^@\s]+\.[^@\s]+\z");
        static readonly Regex IdAlta = new Regex(@"\Aalta-[a-z0-9]{20}\z");

        /// <summary>Los tipos de esa plantilla, en el orden de la lista del formulario.</summary>
        public static IReadOnlyList<string> Tipos(Plantilla plantilla) => TiposPorPlantilla[plantilla];

        /// <summary>La plantilla del tipo, o null si no es uno de los 29.</summary>
        public static Plantilla? PlantillaDe(string tipo)
        {
            foreach (var par in TiposPorPlantilla) if (Array.IndexOf(par.Value, tipo) >= 0) return par.Key;
            return null;
        }

        /// <summary>El nombre de la plantilla en los datos y en Firestore: servicio, hosteleria u ocio.</summary>
        public static string Clave(Plantilla plantilla) =>
            plantilla == Plantilla.ServicioLocal ? "servicio" : plantilla == Plantilla.Hosteleria ? "hosteleria" : "ocio";

        public static Plantilla? DeClave(string clave) =>
            clave == "servicio" ? Plantilla.ServicioLocal : clave == "hosteleria" ? Plantilla.Hosteleria : clave == "ocio" ? Plantilla.Ocio : (Plantilla?)null;

        public static bool EnZona(Coordenada c) =>
            c.Latitud >= LatitudMinima && c.Latitud <= LatitudMaxima && c.Longitud >= LongitudMinima && c.Longitud <= LongitudMaxima;

        public static bool CorreoValido(string correo) => correo != null && correo.Length <= CorreoMaximo && Correo.IsMatch(correo);

        /// <summary>Todos los errores del formulario a la vez (para ponerlos junto a cada campo); vacío si vale. Nombre y correo se recortan.</summary>
        public static IReadOnlyList<ErrorAlta> Validar(string nombre, string tipo, Coordenada posicion, string direccion, string correo)
        {
            var errores = new List<ErrorAlta>(Validar(nombre, tipo, posicion, direccion));
            if (!CorreoValido((correo ?? "").Trim())) errores.Add(ErrorAlta.CorreoNoValido);
            return errores;
        }

        /// <summary>Campos del sitio comunitario: no necesita correo ni propietario.</summary>
        public static IReadOnlyList<ErrorAlta> Validar(string nombre, string tipo, Coordenada posicion, string direccion)
        {
            var errores = new List<ErrorAlta>();
            int largo = (nombre ?? "").Trim().Length;
            if (largo < NombreMinimo) errores.Add(ErrorAlta.NombreCorto);
            else if (largo > NombreMaximo) errores.Add(ErrorAlta.NombreLargo);
            if (PlantillaDe(tipo) == null) errores.Add(ErrorAlta.TipoNoValido);
            if (double.IsNaN(posicion.Latitud) || double.IsNaN(posicion.Longitud) || !EnZona(posicion)) errores.Add(ErrorAlta.FueraDeZona);
            if ((direccion ?? "").Trim().Length > DireccionMaxima) errores.Add(ErrorAlta.DireccionLarga);
            return errores;
        }

        public static bool EsIdAlta(string id) => id != null && IdAlta.IsMatch(id);

        /// <summary>Id nuevo: «alta-» y 20 caracteres [a-z0-9] (los ids de toda la app son [a-z0-9-]{1,60}).</summary>
        public static string NuevoId() => PrefijoId + Guid.NewGuid().ToString("N").Substring(0, 20);
    }
}
