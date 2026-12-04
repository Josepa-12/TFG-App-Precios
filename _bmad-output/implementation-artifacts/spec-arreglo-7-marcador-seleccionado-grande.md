---
title: 'Arreglo 7: el marcador seleccionado se ve grande; los demás, con el tamaño pequeño'
type: 'feature'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Un lugar con precio (p. ej. Clínica Areas) sale siempre más grande que los demás, y al abrir la ficha de uno no se nota cuál es el seleccionado.

**Approach:** El tamaño grande (el actual del marcador con precio: `--marcador`, borde 2,5, punta 12×8) pasa a ser el modelo del **marcador seleccionado** (el de la ficha abierta, `CapaMarcadores.Fijado`). El resto de marcadores, con o sin precio, usan el tamaño pequeño de hoy de los «sin precio». Decisiones: los que tienen precio conservan su insignia € y su opacidad completa (así se distinguen de los sin precio, que siguen atenuados al 0,7); el seleccionado siempre va a opacidad completa y delante de los demás.

## Boundaries & Constraints

**Always:** El cambio de tamaño ocurre al abrir/cerrar/cambiar de ficha (y al pasar de ficha a ficha). `MarcadorLugar.ZonaDp`/`LadoDp` reflejan el tamaño real (los solapes y el toque cercano usan esa zona; el seleccionado nunca se oculta por solape). La insignia € y la «%» de oferta y el número del plan (9.1) siguen bien colocados en ambos tamaños, también con fuente al 200 %. Tokens USS en `Tokens.uss`.

**Never:** No cambiar colores de plantilla, el logo, TalkBack ni la lógica de `ResumenLugar`.

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/MarcadorLugar.cs` 83-100 (`CambiarResumen`: clase `marcador--sin-precio` según `TienePrecio`), 193 (`ZonaDp`/`LadoDp`) — nuevo estado `Seleccionado` con clase `marcador--seleccionado`.
- `unity/PriceMap/Assets/Scripts/UI/CapaMarcadores.cs` (`Fijado`, `FijadoSiempre`, `Prioridad`) — al cambiar `Fijado`, avisar a los marcadores (`PonerSeleccionado`).
- `unity/PriceMap/Assets/UI/PantallaMapa.uss` 272-355 (`.marcador*`), `Assets/UI/Estilos/Tokens.uss` (`--marcador`, `--marcador-sin-precio`, logos) — el tamaño pequeño pasa a ser el base de todos; `.marcador--seleccionado` restaura el grande y `opacity: 1`.
- `PantallaMapa.AbrirFicha` (línea ~1876: `capa.Fijado = marcadorFicha`) — ya fija el marcador.
- Pruebas: `PruebasMarcadores.cs`, `PruebasFicha.cs`, `PruebasContraste` si miran tamaños.

## Tasks & Acceptance

**Execution:**
- [x] `MarcadorLugar.cs` / `CapaMarcadores.cs` / `.uss` — estado seleccionado y estilos
- [x] Pruebas implementadas (ejecución pendiente en Unity): con ficha abierta de A (con precio) su `Cuerpo` mide el grande y los demás el pequeño; al cerrar, A vuelve al pequeño; un marcador con precio no seleccionado mide igual que uno sin precio; la insignia € sigue dentro del cuerpo pequeño; ficha→ficha traspasa el tamaño

**Acceptance Criteria:**
- Given ninguna ficha abierta, then todos los marcadores tienen el mismo tamaño (los con precio, con su €).
- Given la ficha de un lugar abierta, then su marcador se ve claramente más grande, a opacidad completa.

## Verification

- `-testFilter "PruebasMarcadores|PruebasFicha|PruebasCerca|PruebasPlanEnPanel"` -- verde; captura `-solo` de la ficha con marcador seleccionado (claro y oscuro).

## Implementation Notes

- Implementado el 04/12/2026 en la rama `unity`. Estado pendiente de validación en Unity por el usuario; no se ha ejecutado Unity ni generado capturas ni hecho commit. El bloque `frozen-after-approval` queda intacto.
- `Assets/Scripts/UI/MarcadorLugar.cs`: nuevo `Seleccionado` y `PonerSeleccionado`; `LadoDp`, `PuntaDp` y, por derivación, `ZonaDp` y la distancia de toque cambian inmediatamente con la selección (32 + 6 dp frente a 42 + 8 dp). Cambiar el resumen mantiene la selección. Los valores geométricos C# quedan contrastados con los tokens mediante pruebas.
- `Assets/Scripts/UI/CapaMarcadores.cs`: el setter de `Fijado` deselecciona el anterior y selecciona el nuevo; `null` lo restaura y `Quitar` limpia el estado del retirado. El seleccionado va delante al fijarlo y en la ordenación posterior. Se conservan `FijadoSiempre`, los filtros y la prioridad existente contra solapes; estos usan la nueva zona en la siguiente actualización habitual de la capa.
- `Assets/UI/PantallaMapa.uss` y `Assets/UI/Estilos/Tokens.uss`: base pequeña para todos; la clase seleccionada recupera cuerpo, borde 2,5 dp, logo y punta 12×8 del modelo grande y opacidad 1, incluso sin precio. Los no seleccionados sin precio siguen al 0,7; los que tienen precio siguen sin atenuar. Se mantienen los nombres de tokens existentes para evitar romper referencias, documentando que `sin-precio` ahora es el tamaño base.
- Insignias: € vectorial de 12 dp dentro de la esquina superior derecha del cuerpo pequeño; seleccionado recupera los 18 dp y desplazamiento exterior originales. Oferta y número mantienen sus tamaños; cuando coinciden, `marcador--con-numero` sitúa la oferta abajo a la izquierda para evitar que el número la tape. No se modifican colores de plantilla, dibujo del logo, TalkBack ni lógica de `ResumenLugar`.
- Pruebas en `Assets/Tests/EditMode/PruebasMarcadores.cs`: geometría y tokens, distancia de toque, selección repetida, cambio de resumen, transferencia, retirada, cierre, orden de dibujo y vecino que solo se solapa al crecer el seleccionado. Actualizadas las expectativas antiguas de tamaño por precio.
- Pruebas en `Assets/Tests/EditMode/PruebasFicha.cs`: transferencia al tocar otro marcador, incluyendo toque desde el velo y ratón. En `PruebasFichaEnPanel.cs`: abrir A con precio, pasar a B sin precio y cerrar; medidas resueltas de ambos cuerpos/puntas, opacidad, € contenido y separación entre insignias, en claro/oscuro y fuente 100/200 %. El mapa falso no proyecta: esta prueba hace visibles los dos elementos expresamente para medir su disposición real.
- Revisión estática: `git diff --check` de los archivos de esta implementación sin errores. `PruebasContraste` no contiene expectativas de tamaño que requieran cambios. No se afirma que las pruebas estén verdes: queda ejecutar el filtro de Verification (incluye `PruebasFichaEnPanel` por el prefijo `PruebasFicha`) y revisar las capturas `-solo` en ambos temas, especialmente la legibilidad del € pequeño y las tres insignias juntas.
- Todos los caminos `Assets/...` anteriores son relativos a `unity/PriceMap/`. No se ha editado `PantallaMapa.cs` ni ningún `.meta`, `.unity` o `.asset`; se respetan los cambios preexistentes y el trabajo concurrente.
- Ejecución en Unity (04/12): `PruebasFichaEnPanel|PruebasMarcadores` 42/42. Los 4 fallos de `LaFichaTraspasaElTamanoDelMarcadorYConservaLasInsignias` eran expectativas de la prueba, no de la colocación: (1) el panel de prueba va a 2,75 px/dp y el diseño ajusta a píxeles enteros (6 dp → 5,82; 42 dp → 42,18), así que lado y punta se comparan con tolerancia de medio píxel; (2) la prueba ponía el número 12 en el marcador, imposible (un plan tiene como mucho 8 paradas) y su etiqueta ancha pisaba el €; ahora 8. La insignia queda dentro del cuerpo pequeño y sin pisar € / % / número, en claro y oscuro y al 100 y 200 %. Sin cambios de código de producción ni de USS.
