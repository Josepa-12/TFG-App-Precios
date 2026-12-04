using System;
using PriceMap.Dominio;

namespace PriceMap.UI
{
    /// <summary>
    /// Interpolación lineal hacia la última posición, sin extrapolar. Cada objetivo distinto
    /// abre un tramo de un segundo desde el punto visible; repetirlo no reinicia el tramo.
    /// No usa reloj, Unity ni asignaciones de memoria por actualización.
    /// </summary>
    public sealed class SuavizadoPosicion
    {
        const double DuracionSegundos = 1.0;
        const double SaltoMetros = 100.0;
        Coordenada origen, destino;
        double transcurrido;
        public Coordenada? Posicion { get; private set; }

        public Coordenada Actualizar(Coordenada objetivo, double dt, bool saltar)
        {
            if (!Posicion.HasValue || saltar || Posicion.Value.DistanciaMetros(objetivo) > SaltoMetros)
            {
                origen = destino = objetivo;
                transcurrido = DuracionSegundos;
                Posicion = objetivo;
                return objetivo;
            }
            if (objetivo != destino)
            {
                origen = Posicion.Value;
                destino = objetivo;
                transcurrido = 0;
            }
            if (dt > 0 && !double.IsInfinity(dt))
                transcurrido = Math.Min(DuracionSegundos, transcurrido + dt);
            if (transcurrido >= DuracionSegundos)
                Posicion = destino; // Exacto: tampoco deriva cuando dejan de llegar lecturas.
            else
            {
                double t = transcurrido / DuracionSegundos;
                // Camino corto también al cruzar el antimeridiano.
                double longitud = (destino.Longitud - origen.Longitud + 540) % 360 - 180;
                double interpolada = (origen.Longitud + longitud * t + 540) % 360 - 180;
                Posicion = new Coordenada(origen.Latitud + (destino.Latitud - origen.Latitud) * t, interpolada);
            }
            return Posicion.Value;
        }
    }
}
