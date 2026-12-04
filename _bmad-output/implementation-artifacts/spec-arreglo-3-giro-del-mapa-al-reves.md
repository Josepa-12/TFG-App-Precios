---
title: 'Arreglo 3: el giro del mapa con dos dedos va al contrario de los dedos'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Al girar el mapa con dos dedos (rotar alrededor del centro, no inclinar), el mapa gira en sentido contrario al que mueven los dedos. La inclinación (perspectiva) va bien y no se toca.

**Approach:** Invertir el signo con que el ángulo entre los dos dedos cambia el rumbo de la cámara, de modo que el mapa siga a los dedos (dedos en sentido contrario a las agujas → mapa en sentido contrario a las agujas). Sacar ese cálculo a una función pura para poder probarlo.

## Boundaries & Constraints

**Always:** Solo cambia el signo del giro táctil. Zoom, inclinación, arrastre de un dedo, teclado (Q/E), ratón y el giro que pone `Seguir`/`OrientarNorte` quedan igual.

**Never:** No cambiar la convención de `giro` (rumbo en grados, 0 = norte arriba) ni `GestoDosDedos.Clasificar`.

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/Vectorial/CamaraMapa.cs` 370 (`ang = Atan2(b-a)`, y de `Input` crece hacia arriba, positivo = contrario a las agujas) y 383 (`giro -= Mathf.DeltaAngle(anguloDedosAnterior, ang)`) -- el signo que sobra. Con `rot = Quaternion.Euler(inclinacion, giro, 0)` (línea ~318), subir `giro` gira la cámara a la derecha, y el mapa se ve girar contra las agujas; por tanto dedos contra las agujas (ΔÁngulo > 0) ⇒ `giro += Δ`.
- `unity/PriceMap/Assets/Scripts/Vectorial/GestoDosDedos.cs` -- sitio posible de la función pura `CambioDeGiro(anguloAntes, anguloAhora)` (= `Mathf.DeltaAngle(antes, ahora)`).
- `unity/PriceMap/Assets/Tests/EditMode/PruebasGestosYTeselas.cs` -- pruebas del gesto (ya hay `GirarLosDedosEsGiroNoInclinacion`).

## Tasks & Acceptance

**Execution:**
- [x] `GestoDosDedos.cs` -- función pura `CambioDeGiro` con el signo correcto y `CamaraMapa.Tactil` la usa (`giro += CambioDeGiro(...)`)
- [x] `PruebasGestosYTeselas.cs` -- (a) ΔÁngulo +10° → `CambioDeGiro` = +10; −10° → −10; cruce 179°→−179° = +2 (lado corto). (b) Prueba visual de la convención: con la `CamaraMapa` real (mira cómo `PruebasCamaraNavegacion` crea una), subir `giro` 10° mueve un punto del suelo situado al este del centro hacia arriba en pantalla (el mapa gira contra las agujas).

**Acceptance Criteria:**
- Given dos dedos que giran contra las agujas del reloj, when se mueve el gesto, then el mapa gira contra las agujas (sigue a los dedos).
- Given dos dedos que giran a favor, then el mapa gira a favor.

## Implementation Notes

- Implementado el 2026-12-04 en la rama `unity`. Las tareas marcadas indican código y pruebas escritos; la ejecución de Unity y la aceptación en móvil siguen pendientes. Se mantiene `status: in-progress`.
- Convención comprobada matemáticamente **antes de escribir la prueba (b)**: `Geo` define este = +X, norte = +Z. Con inclinación `i`, giro `g` y `R = Ry(g) Rx(i)`, el vector arriba de cámara es `(sen(g) sen(i), cos(i), cos(g) sen(i))`. Para un punto `pivote + (r, 0, 0)`, su altura en cámara es `r sen(i) sen(g)` y su profundidad es `d + r cos(i) sen(g)` (factor de acercamiento inicial = 1). La proyección vertical crece hacia arriba y es proporcional a altura/profundidad. Desde `g = 0`, aumentar a +10° sube el este: confirma el signo positivo del Code Map, por lo que procede sustituir la resta por suma.
- Comprobación numérica independiente en PowerShell, sin Unity: `r = 100`, `d = 900`, `i = 50°`, FOV vertical = 60°. Con +10°, altura = 13,30222, profundidad = 911,16189 y Y normalizada pasa de 0,5 a 0,51264327.
- Archivos de producción: `unity/PriceMap/Assets/Scripts/Vectorial/GestoDosDedos.cs` añade `CambioDeGiro(anguloAntes, anguloAhora)` mediante `Mathf.DeltaAngle`; `unity/PriceMap/Assets/Scripts/Vectorial/CamaraMapa.cs` cambia únicamente la actualización del giro en `Tactil` a `giro += GestoDosDedos.CambioDeGiro(...)`. `Clasificar` y los demás controles permanecen intactos.
- Pruebas: `unity/PriceMap/Assets/Tests/EditMode/PruebasGestosYTeselas.cs` cubre +10°, −10° y ambos cruces de ±179°. La prueba visual crea un `GameObject` con `Camera` y `CamaraMapa`, como `PruebasCamaraNavegacion`; usa `CentrarEn` para aplicar la transformación real y `WorldToViewportPoint` (Y hacia arriba, independiente de resolución), comprobando subida con +10° y bajada con −10°. No replica la rotación en la prueba ni modifica el origen geográfico global; destruye el objeto en `finally`.
- Este spec registra las decisiones y la verificación. Bloque `frozen-after-approval` conservado. No se modifican `.meta`, `.unity` ni `.asset`, no se hace commit y se respetan los cambios previos del espacio de trabajo.
- Revisión estática del diff y `git diff --check` sin errores. No se ejecutó Unity ni se afirma compilación o pruebas verdes. Se corrige el filtro previsto: `PruebasGestosYTeselas` es un archivo, sus clases son `PruebasGestoDosDedos` y `PruebasPlanTeselas`.

## Verification

**Commands:**
- `git diff --check` -- realizado, sin errores de espacios.
- `-testPlatform EditMode -testFilter "PruebasGestoDosDedos;PruebasPlanTeselas;PruebasCamaraNavegacion"` -- pendiente; no ejecutado por instrucción del usuario (licencia por lotes caída).

**Manual checks:**
- Pendiente: en el móvil, girar el mapa con dos dedos en ambos sentidos; debe seguir a los dedos.
