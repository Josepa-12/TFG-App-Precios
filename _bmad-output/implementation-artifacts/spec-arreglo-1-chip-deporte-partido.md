---
title: 'Arreglo 1: el chip «Deporte» del buscador no debe partirse en dos líneas'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En el móvil, con el buscador desplegado, el chip «Deporte» sale con el texto partido («Deport» / «e») y el chip sigue estrecho. Pasa porque `.buscador__chip-texto` tiene `white-space: normal` y `flex-shrink: 1`, y Unity mide el texto un pelo más estrecho que su ancho real al colocar los chips en la fila con salto de línea.

**Approach:** Que el chip tome el ancho de su contenido y nunca parta una palabra: texto sin salto (`nowrap`) y chip sin encogerse. Si un chip no cabe en la fila, salta a la siguiente fila (ya lo hace `.buscador__chips` con `flex-wrap`). No tocar el resto del buscador.

## Archivos y pistas

- `unity/PriceMap/Assets/UI/PantallaMapa.uss` líneas ~1522 (`.buscador__chip`) y ~1558 (`.buscador__chip-texto`). El chip lo crea `HojaBuscador.cs` ~282–295 (no hace falta cambiarlo).
- `PildoraPrecios.cs` reutiliza las clases `buscador__chip-icono/-glifo`, no `-texto`: no se ve afectada.
- Con fuente escalada al 200 % un chip no puede salirse de la fila: debe llevar `max-width: 100%` y el texto un recorte con puntos suspensivos (`text-overflow: ellipsis`, `overflow: hidden`) solo como último recurso.

## Criterios

- Dado el buscador desplegado en un móvil de 360 dp, cuando se ven los ocho chips, entonces ninguno parte una palabra en dos líneas y todos tienen la misma altura.
- Dado el 200 % de fuente, cuando un chip es más ancho que la fila, entonces salta a otra fila y no se sale del panel.
- Los textos y el orden de los chips no cambian (`PruebasBuscador` líneas ~466 sigue igual).

</frozen-after-approval>

## Implementation Notes

- El chip conserva su ancho de contenido con `flex-shrink: 0` y queda limitado a la fila con `max-width: 100%`. El texto usa `nowrap`; conserva `flex-shrink: 1` para permitir el recorte con `overflow: hidden` y `text-overflow: ellipsis` cuando no cabe al 200 %.
- Prueba `EnPanelMovilLosChipsOcupanUnaSolaLinea` en `PruebasBuscador`: panel real de 1080 × 2400 a escala 3 (360 dp), fuente al 100 % y al 200 %, estilos y textos reales. Comprueba las ocho etiquetas, alto positivo inferior a dos líneas medidas con la misma fuente, altura uniforme y chips dentro de la fila; al 100 % exige además texto sin puntos suspensivos. Libera el panel y la caché de escala al terminar.
- No se cambian textos, orden, creación de chips ni el bloque congelado.

## Verification

**Commands:**
- Prueba nueva en `Assets/Tests/EditMode/PruebasBuscador.cs`: implementada para 100 % y 200 %; pendiente de ejecución.
- `-testFilter "PruebasBuscador|PruebasCerca"`: intentado con Unity 6000.3.28f1 en modo batch y editor cerrado. Bloqueado antes de ejecutar las pruebas: Package Manager no pudo conectar al canal IPC `Upm-25236` tras 30 segundos; Unity terminó con código 1 sin generar XML de resultados. Log: `.scratch/chip-deporte/t.log`.
- `git diff --check`: sin errores de espacios.
- Captura `-solo` de la rutina del buscador (claro y al 200 %): pendiente; no se ha validado visualmente.
