using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.UI
{
    /// <summary>
    /// Lo equipado en la tienda, en el mapa (historia 5.2): el cosmético de posición en el marcador de la posición y el de
    /// ruta en la línea de la ruta (también la elegida en «Cómo llegar»). Se aplica al momento al cambiar el progreso
    /// (equipar aquí o en otro dispositivo, un rechazo) y la sesión; sin sesión, negocio o algo no comprado, las clásicas.
    /// </summary>
    public partial class PantallaMapa
    {
        ServicioProgreso progresoCosmeticos; // el que se escucha (puede cambiar de instancia; en algunas pruebas no hay)

        /// <summary>El cosmético de posición que toca: el equipado de un cliente con sesión; si no, la clásica.</summary>
        public string CosmeticoPosicion => Equipado(TipoCosmetico.Posicion, CatalogoCosmeticos.PosicionClasica);

        /// <summary>El cosmético de ruta que toca: el equipado de un cliente con sesión; si no, la clásica.</summary>
        public string CosmeticoRuta => Equipado(TipoCosmetico.Ruta, CatalogoCosmeticos.RutaClasica);

        string Equipado(TipoCosmetico tipo, string clasica)
        {
            var progreso = cuentas?.Progreso;
            if (cuentas?.Usuario == null || !cuentas.EsCliente || progreso == null) return clasica;
            return progreso.Equipados != null && progreso.Equipados.TryGetValue(tipo, out var id) && id != null ? id : clasica;
        }

        // Se engancha al progreso de la cuenta (puede cambiar de instancia con la sesión) y aplica lo equipado
        void SeguirCosmeticos()
        {
            var actual = cuentas?.Progreso;
            if (actual != progresoCosmeticos)
            {
                SoltarCosmeticos();
                progresoCosmeticos = actual;
                if (actual != null) actual.Cambiado += AplicarCosmeticos;
            }
            AplicarCosmeticos();
        }

        void SoltarCosmeticos()
        {
            if (progresoCosmeticos != null) progresoCosmeticos.Cambiado -= AplicarCosmeticos;
            progresoCosmeticos = null;
        }

        void AplicarCosmeticos()
        {
            marcadorPosicion?.PonerAspecto(CosmeticoPosicion);
            mapa?.PonerAspectoRuta(CosmeticoRuta);
        }
    }
}
