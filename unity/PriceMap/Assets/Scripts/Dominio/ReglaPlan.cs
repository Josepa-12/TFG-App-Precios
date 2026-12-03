using System;
using System.Collections.Generic;
using System.Linq;

namespace PriceMap.Dominio
{
    public enum ResultadoPlan { Hecho, Lleno, Repetido, NoValido, Error }

    /// <summary>
    /// Reglas puras del plan de tarde (historia 9.1): añadir (máximo 8, un lugar no se repite, un punto a menos de 5 m de otro
    /// es el mismo), quitar, mover, personas (1–20), conceptos y nombre de los puntos (1–40 letras, sin espacios sobrantes).
    /// </summary>
    public static class ReglaPlan
    {
        const string Alfanumericos = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        public const int LongitudIdPunto = 20;

        /// <summary>Índice de la parada de ese lugar o punto (por id), o -1.</summary>
        public static int IndiceDe(Plan plan, string id)
        {
            if (plan == null || id == null) return -1;
            for (int i = 0; i < plan.Paradas.Count; i++)
                if (plan.Paradas[i].Id == id) return i;
            return -1;
        }

        /// <summary>Índice del lugar en el plan, o -1.</summary>
        public static int IndiceDeLugar(Plan plan, string lugarId)
        {
            if (plan == null || lugarId == null) return -1;
            for (int i = 0; i < plan.Paradas.Count; i++)
                if (!plan.Paradas[i].EsPunto && plan.Paradas[i].Id == lugarId) return i;
            return -1;
        }

        /// <summary>Índice del punto del plan a menos de 5 m de esa posición, o -1.</summary>
        public static int IndiceDePuntoCerca(Plan plan, Coordenada posicion)
        {
            if (plan == null) return -1;
            for (int i = 0; i < plan.Paradas.Count; i++)
                if (plan.Paradas[i].EsPunto
                    && plan.Paradas[i].Posicion.DistanciaMetros(posicion) < ParametrosNegocio.PlanPuntoRepetidoMetros) return i;
            return -1;
        }

        public static bool NombreValido(string nombre) =>
            nombre != null && nombre.Trim().Length >= 1 && nombre.Trim().Length <= ParametrosNegocio.PlanNombreMaximo;

        public static bool IdPuntoValido(string id)
        {
            if (id == null || id.Length != LongitudIdPunto) return false;
            foreach (var c in id) if (Alfanumericos.IndexOf(c) < 0) return false;
            return true;
        }

        /// <summary>Id nuevo de un punto: 20 alfanuméricos al azar.</summary>
        public static string NuevoIdPunto()
        {
            var bytes = new byte[1]; var letras = new char[LongitudIdPunto];
            using (var azar = System.Security.Cryptography.RandomNumberGenerator.Create())
                for (int i = 0; i < letras.Length; i++)
                { do { azar.GetBytes(bytes); } while (bytes[0] >= 248); letras[i] = Alfanumericos[bytes[0] % Alfanumericos.Length]; }
            return new string(letras);
        }

        public static ResultadoPlan Anadir(Plan plan, Parada parada, out Plan nuevo)
        {
            nuevo = plan;
            if (plan == null || parada == null || string.IsNullOrEmpty(parada.Id)) return ResultadoPlan.NoValido;
            if (parada.EsPunto)
            {
                if (!IdPuntoValido(parada.Id) || !NombreValido(parada.Nombre)
                    || parada.Posicion.Latitud < -90 || parada.Posicion.Latitud > 90
                    || parada.Posicion.Longitud < -180 || parada.Posicion.Longitud > 180
                    || (parada.Direccion ?? "").Length > 200) return ResultadoPlan.NoValido;
                if (IndiceDePuntoCerca(plan, parada.Posicion) >= 0 || IndiceDe(plan, parada.Id) >= 0) return ResultadoPlan.Repetido;
                parada = Parada.DePunto(parada.Id, parada.Nombre.Trim(), parada.Posicion, parada.Direccion);
            }
            else if (IndiceDeLugar(plan, parada.Id) >= 0) return ResultadoPlan.Repetido;
            if (plan.Cuenta >= ParametrosNegocio.PlanParadasMaximo) return ResultadoPlan.Lleno;
            nuevo = new Plan(plan.Personas, plan.Paradas.Concat(new[] { parada }).ToArray());
            return ResultadoPlan.Hecho;
        }

        public static Plan Quitar(Plan plan, int indice)
        {
            if (plan == null || indice < 0 || indice >= plan.Cuenta) return plan;
            var lista = plan.Paradas.ToList();
            lista.RemoveAt(indice);
            return new Plan(plan.Personas, lista);
        }

        /// <summary>Pasa la parada de la posición «de» a la posición «a» (las demás se corren).</summary>
        public static Plan Mover(Plan plan, int de, int a)
        {
            if (plan == null || de < 0 || de >= plan.Cuenta || a < 0 || a >= plan.Cuenta || de == a) return plan;
            var lista = plan.Paradas.ToList();
            var parada = lista[de];
            lista.RemoveAt(de);
            lista.Insert(a, parada);
            return new Plan(plan.Personas, lista);
        }

        public static Plan Subir(Plan plan, int indice) => Mover(plan, indice, indice - 1);
        public static Plan Bajar(Plan plan, int indice) => Mover(plan, indice, indice + 1);

        /// <summary>Cambia las personas, entre 1 y 20 (fuera de eso, se queda como está).</summary>
        public static Plan Personas(Plan plan, int personas)
        {
            if (plan == null || personas < ParametrosNegocio.PlanPersonasMinimo || personas > ParametrosNegocio.PlanPersonasMaximo
                || personas == plan.Personas) return plan;
            return new Plan(personas, plan.Paradas);
        }

        /// <summary>Marca o desmarca un concepto de la parada de un lugar (sin duplicar; los puntos no tienen conceptos).</summary>
        public static Plan AlternarConcepto(Plan plan, int indice, string conceptoId)
        {
            if (plan == null || indice < 0 || indice >= plan.Cuenta || string.IsNullOrEmpty(conceptoId)) return plan;
            var parada = plan.Paradas[indice];
            if (parada.EsPunto) return plan;
            var conceptos = parada.Conceptos.ToList();
            if (!conceptos.Remove(conceptoId)) conceptos.Add(conceptoId);
            return Cambiar(plan, indice, parada.ConConceptos(conceptos));
        }

        /// <summary>Renombra un punto; un nombre vacío o de más de 40 no se acepta (el plan queda igual).</summary>
        public static Plan Renombrar(Plan plan, int indice, string nombre)
        {
            if (plan == null || indice < 0 || indice >= plan.Cuenta || !plan.Paradas[indice].EsPunto || !NombreValido(nombre)) return plan;
            return Cambiar(plan, indice, plan.Paradas[indice].ConNombre(nombre.Trim()));
        }

        static Plan Cambiar(Plan plan, int indice, Parada parada)
        {
            var lista = plan.Paradas.ToList();
            lista[indice] = parada;
            return new Plan(plan.Personas, lista);
        }
    }
}
