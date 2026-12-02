using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    public enum NombreEventoEvaluacion { VisitaVerificada, PreguntaRespondida, PreguntaAplazada, AporteCreado, Confirmacion, CompraTienda }

    /// <summary>Lista cerrada de campos: no admite identificadores de personas ni lugares.</summary>
    public sealed class EventoEvaluacion
    {
        public IReadOnlyDictionary<string, object> Campos { get; }
        public EventoEvaluacion(NombreEventoEvaluacion nombre, Plantilla? plantilla = null,
            EstadoFrescura? frescura = null, string tipoAporte = null, string cosmeticoId = null)
        {
            string texto = nombre switch
            {
                NombreEventoEvaluacion.VisitaVerificada => "visita_verificada",
                NombreEventoEvaluacion.PreguntaRespondida => "pregunta_respondida",
                NombreEventoEvaluacion.PreguntaAplazada => "pregunta_aplazada",
                NombreEventoEvaluacion.AporteCreado => "aporte_creado",
                NombreEventoEvaluacion.Confirmacion => "confirmacion",
                NombreEventoEvaluacion.CompraTienda => "compra_tienda",
                _ => throw new ArgumentOutOfRangeException(nameof(nombre))
            };
            var campos = new Dictionary<string, object> { ["nombre"] = texto, ["creado"] = HoraServidor.Ahora };
            if (nombre == NombreEventoEvaluacion.CompraTienda)
            {
                if (CatalogoCosmeticos.De(cosmeticoId) == null || CatalogoCosmeticos.De(cosmeticoId).Gratis) throw new ArgumentException("Cosmético no válido.");
                campos["cosmeticoId"] = cosmeticoId;
            }
            else campos["plantilla"] = plantilla switch
            {
                Plantilla.ServicioLocal => "servicio_local", Plantilla.Hosteleria => "hosteleria", Plantilla.Ocio => "ocio",
                _ => throw new ArgumentException("Plantilla no válida.")
            };
            if (nombre == NombreEventoEvaluacion.AporteCreado || nombre == NombreEventoEvaluacion.Confirmacion)
                campos["frescura"] = frescura switch
                {
                    EstadoFrescura.AlDia => "al_dia", EstadoFrescura.PodriaHaberCambiado => "podria_haber_cambiado",
                    EstadoFrescura.Antiguo => "antiguo", null => "sin_precio",
                    _ => throw new ArgumentException("Frescura no válida.")
                };
            if (nombre == NombreEventoEvaluacion.AporteCreado)
            {
                if (tipoAporte != "confirmacion" && tipoAporte != "distinto" && tipoAporte != "pionero" && tipoAporte != "tramo")
                    throw new ArgumentException("Tipo de aporte no válido.");
                campos["tipoAporte"] = tipoAporte;
            }
            Campos = new ReadOnlyDictionary<string, object>(campos);
        }
    }
}
