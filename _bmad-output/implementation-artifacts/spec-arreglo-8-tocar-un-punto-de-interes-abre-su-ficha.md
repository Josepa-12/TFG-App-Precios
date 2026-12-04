---
title: 'Arreglo 8: tocar un punto de interés en el mapa abre su ficha con «Ir»'
type: 'feature'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Tocar en el mapa un punto de interés sin precio (centro comercial, supermercado…) no hace nada: hay que buscarlo en el buscador para abrir su ficha e ir.

**Approach:** Tocar el icono de un punto de interés visible abre su ficha igual que cuando se elige en el buscador (`PantallaMapa.AbrirPunto(posicion, ResultadoBusqueda.DePunto(...))`, con «Ir» y modos de viaje).

## Boundaries & Constraints

**Always:** Misma zona de toque que los marcadores (menos de 24 dp del icono visible). Si hay a la vez un marcador de lugar y un punto cerca, gana el marcador. Con la ficha abierta (de lugar o de punto), tocar otro punto cambia de ficha (como con los marcadores, arreglo 2). El resto de modos de `TocarMapa` (elegir ruta, menú, voz, ubicación) no cambia. Categoría y «sanidad pública» del resultado se calculan con las mismas reglas que el buscador (`ReglaPuntosInteres`/`ServicioBusqueda`); distancia (`Metros`) respecto al usuario o centro del mapa como hace `PuntoCercania()`.

**Never:** No tocar la capa de puntos (visibilidad, solapes) — eso es el arreglo 9. Sin cambios en TalkBack salvo lo que ya haga `AbrirPunto`.

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs` ~1843-1885 (`TocarMapa`, `TocarConFicha`; el comentario dice «tocar un punto de interés en el mapa no abre nada»), ~1964-1975 (`AbrirPunto(Coordenada, ResultadoBusqueda)`), ~1553 (el buscador lo llama con el resultado) — aquí se enlaza.
- `unity/PriceMap/Assets/Scripts/UI/CapaPuntosInteres.cs` (`Vistas`, `Visibles`, `PuntoInteresVista.Punto/Categoria/Visible/Candidata`) — añadir `MasCercano(Vector2 puntoDp, float radioDp)` espejo de `CapaMarcadores.MasCercano`.
- `unity/PriceMap/Assets/Scripts/Aplicacion/ResultadoBusqueda.cs` 65 (`DePunto(punto, categoria, sanidadPublica, metros, puntuacion)`); `ReglaPuntosInteres` (categoría y sanidad).
- Pruebas: `PruebasPuntosInteres.cs`, `PruebasFicha.cs`, `PruebasPuntoLibre.cs` (patrón de `Tocar(...)`).

## Tasks & Acceptance

**Execution:**
- [x] `CapaPuntosInteres.cs` — `MasCercano`
- [x] `PantallaMapa.cs` — `TocarMapa`/`TocarConFicha`: sin marcador cerca, probar punto; abrir ficha de punto con su `ResultadoBusqueda`; actualizar el comentario
- [x] Pruebas: tocar un punto visible abre su ficha (título = nombre, «Ir» presente); lejos de todo, no abre; marcador y punto juntos → marcador; ficha abierta + otro punto → cambia; punto oculto (solape o categoría filtrada) no responde

**Acceptance Criteria:**
- Given un punto de interés visible, when lo toco, then se abre su ficha con la opción de ir.
- Given un lugar de la app y un punto a la vez, when toco entre los dos, then se abre el lugar.

## Verification

- `-testFilter "PruebasPuntosInteres|PruebasFicha|PruebasPuntoLibre|PruebasMarcadores|PruebasComoLlegar"` -- verde; captura `-solo` de la ficha de un punto tocado.

## Implementation Notes

- Implementado el 04/12/2026 en la rama `unity`. Las casillas de ejecución indican código y pruebas escritos; la ejecución de las pruebas y la captura siguen pendientes del usuario, que ha pedido no ejecutar Unity. El estado permanece `in-progress` hasta esa verificación.
- Archivos modificados: `unity/PriceMap/Assets/Scripts/UI/CapaPuntosInteres.cs`, `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs`, `unity/PriceMap/Assets/Tests/EditMode/PruebasPuntosInteres.cs` y este spec.
- `MasCercano` solo considera vistas visibles y su posición dibujada (`Posicion`, no `Candidata`). Mide estrictamente menos de 24 dp desde el borde del círculo de `IconoDp`, coherente con la distancia a la figura que usa actualmente `CapaMarcadores`; el nombre no amplía la zona. En empate conserva el orden de las vistas. No modifica visibilidad ni solapes.
- El marcador tiene prioridad incluso con una ficha abierta o si el punto está más cerca. Sin marcador, se reutiliza `AbrirPunto` con `ResultadoBusqueda.DePunto`: categoría y sanidad pública de la vista, calculadas por `ReglaPuntosInteres`, distancia desde `PuntoCercania()` y puntuación 0 (no hay consulta textual). Tocar el mismo punto seleccionado cierra la ficha, como el marcador fijado.
- Pruebas añadidas al archivo de puntos para evitar interferir con las pruebas de fichas que ya tenían cambios ajenos: título, «Ir», modos, categoría/subclase, sanidad pública y exclusión veterinaria, distancia, conversión px/dp, cambio desde ficha de lugar o punto, prioridad del marcador con/sin ficha, toque vacío, puntos ocultos por categoría o solape, límite estricto del radio y elección del más cercano.
- Verificación estática: revisión del flujo y `git diff --check` sin errores de espacios. No se ha ejecutado Unity ni se ha generado captura; no se afirma que la batería esté verde.
- Se conserva el bloque `frozen-after-approval`. Sin commits ni ediciones de `.meta`, `.unity`, `.asset`, `MarcadorLugar.cs`, `CapaMarcadores.cs` o `PantallaMapa.uss`. `PantallaMapa.cs` se consultó por rangos y búsquedas dirigidas. Los demás cambios preexistentes pertenecen al usuario/otro agente.
- Verificación 04/12 (ejecutadas las pruebas): el producto estaba bien; los fallos eran de las pruebas. (1) `PuntoOcultoPorCategoriaOSolapeNoResponde`: `Punto(...)` usa por defecto la coordenada del lugar y `MapaFalso.proyecciones` se indexa por coordenada, así que `En(...)` sustituía la proyección del marcador del lugar por (200,300) y su zona tapaba el punto; ahora usa `lat: 36.70`. (2) `TocarPuntoVisibleAbreFichaConDatosEIr` fallaba en `AccionesVisibles` (el toque sí funcionaba): sin `ServicioRutas` la ficha no enseña «Ir»; `PantallaConPuntos` pasa ahora un `ServicioRutas` con `RutasSinConexion`. (3) `PruebasFicha.TocarUnPuntoDeInteresNoAbreNada` pasa a `TocarUnPuntoDeInteresAbreSuFicha` (toque → ficha abierta con el nombre). Con `PruebasPuntosInteres|PruebasFicha`, 157/161; las 4 que fallan son de `PruebasFichaEnPanel.LaFichaTraspasaElTamanoDelMarcador...` (otro agente, marcador seleccionado grande).
