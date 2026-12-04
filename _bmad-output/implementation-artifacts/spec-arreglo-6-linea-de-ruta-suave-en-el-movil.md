---
title: 'Arreglo 6: la línea de la ruta (y el mapa) se ven con dientes de sierra en el móvil'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En el móvil la línea de navegación (y las calles) se ve pixelada. La línea es una malla propia (`MapaVectorial.ConstruirRuta`, borde + relleno) y se pinta sin suavizado de bordes: en `ProjectSettings/QualitySettings.asset`, Android usa el nivel «Medium» (`m_PerPlatformDefaultQuality: Android: 2`) con `antiAliasing: 0`, mientras que PC usa «Very High» con MSAA ×2. Por eso en las capturas de PC se ve fina y en el móvil no. Render integrado (sin SRP), cámara sin `allowMSAA` desactivado.

**Approach:** Activar MSAA ×4 en el nivel de calidad que usa Android. Es global (calles, ruta, edificios), no toca el código de la línea. Si tras probarlo en el móvil aún no basta, se plantea un borde difuminado en la malla como historia aparte.

## Archivos y pistas

- `unity/PriceMap/ProjectSettings/QualitySettings.asset` — nivel «Medium» (el tercero, `antiAliasing: 0`) → `4`. Comprobar que ningún script lo pisa (`QualitySettings.antiAliasing`, `allowMSAA` en `Assets/Scripts`).
- Prueba de EditMode que lea `QualitySettings` y compruebe que el nivel de Android (`m_PerPlatformDefaultQuality`) tiene `antiAliasing` ≥ 4 (leer el `.asset` como texto o con `QualitySettings.names`/`SetQualityLevel` en el editor), para que nadie lo vuelva a bajar sin querer.

## Verification

- `-testFilter "PruebasMapaVectorial|PruebasEscenaPrincipal"` -- verde; APK compilada y comprobación visual en el móvil (línea y calles más finas).

</frozen-after-approval>

## Implementation Notes

- Activado MSAA ×4 (`antiAliasing: 4`) únicamente en Medium de `unity/PriceMap/ProjectSettings/QualitySettings.asset`. Android conserva el índice predeterminado 2. iPhone y tvOS también usan Medium y reciben el mismo suavizado.
- Añadida `PruebasMapaVectorial.ElNivelPredeterminadoDeAndroidTieneAlMenosMsaa4`: lee únicamente `QualitySettings.asset`, resuelve el índice de Android desde `m_PerPlatformDefaultQuality` y exige al menos 4 muestras en ese nivel. Comprueba también que existan la asignación, el nivel y su campo `antiAliasing`; no cambia la calidad activa del editor. Incluida en el filtro de pruebas indicado en Verification.
- Revisados los scripts de `Assets/Scripts`: no hay referencias a `antiAliasing` ni a `allowMSAA`, ni cambios de nivel de calidad; las referencias a `QualitySettings` solo ajustan sombras.
- Verificación estática del cambio y del caso de regresión (MSAA 0/2 y cambio de índice de Android). No se ha ejecutado Unity ni compilado una APK. Quedan pendientes las pruebas de EditMode con el filtro indicado y la comprobación visual en el móvil por el usuario.
- No se han leído otros archivos `.asset` ni realizado commits. El contenido original del bloque congelado se conserva íntegro; se añade su etiqueta de cierre ausente para situar estas notas fuera del bloque.
