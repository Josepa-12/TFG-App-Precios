---
title: 'Arreglo 5: la hoja del buscador se anima al soltarla (ya no «se teletransporta»)'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En el móvil, al dar un tirón hacia arriba a la hoja del buscador (cápsula → mitad → completa), al soltar salta a su parada casi sin animación. `.buscador` declara una transición USS de 0,32 s, pero en el dispositivo no se nota; no sabemos por qué (no hay móvil a mano), y depender de ella ya ha fallado.

**Approach:** Animar por código. `FisicaHoja` sigue dando el estado lógico (la parada) al soltar; `HojaBuscador` mantiene una fracción *visual* que, al soltar, viaja desde donde estaba el dedo hasta la parada con una curva de salida suave (~0,3 s, algo más si el recorrido es largo, empezando con la velocidad del tirón si es sencillo), y `Aplicar` pinta con la fracción visual. Durante el arrastre, visual = lógica (1:1 con el dedo). Si el usuario toca la hoja a mitad de animación, la coge donde esté (interrumpible).

## Boundaries & Constraints

**Always:** Respetar «Quitar animaciones» (`ClaseSinTransicion` / `animacionesQuitadas`): sin animación, salto directo como hoy. El estado lógico (`Fraccion`, `Top`, `Destino`, eventos como `Desplegando`, foco del campo, teclado, TalkBack) cambia al soltar, no al terminar la animación. `Abrir()`, `Plegar()`, `Poner()` siguen siendo instantáneos (los usan las pruebas, la captura y otras ventanas). Mientras anima, la transición USS no debe sumarse (clase nueva con `transition-duration: 0s`, como `.buscador--arrastrando`). Sin reservar memoria por fotograma; el reloj tick por `schedule.Execute(...).Every(16)` o equivalente y se detiene al terminar.

**Never:** No cambiar `FisicaHoja` (paradas, cortes, `Destino(k, v)`, `MezclaHasta`) ni el gesto (`EscuchaGesto`). No animar la apertura al arrancar la app ni el pliegue cuando se abre una ficha.

## I/O & Edge-Case Matrix

| Escenario | Estado | Resultado |
|---|---|---|
| Tirón rápido de cápsula a completa | suelta con velocidad | la hoja sube animada ~0,3 s a la parada completa; sin saltos a mitad |
| Soltar entre paradas despacio | arrastre lento | anima a la parada más cercana |
| Tocar la cápsula | toque | se abre del todo con la misma animación |
| Tocar durante la animación | animando | la hoja se queda donde esté y obedece al dedo |
| Reducir animaciones | `sin-transicion` | salto directo |

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/HojaBuscador.cs` 429-459 (`Aplicar`: pinta con `fisica.Fraccion`; `style.top = Top`), 773-785 (`Soltar`), 787-805 (`AlBajar`), 463-488 (`Abrir/Poner/Plegar`), 49 (`ClaseSinTransicion`), 423 (`Top`) -- aquí va la fracción visual y el tick.
- `unity/PriceMap/Assets/Scripts/UI/FisicaHoja.cs` (`Soltar` devuelve `Suelta` con `Destino`, `Fraccion`, `EsToque`, `FueArrastre`; velocidad en `Lanzamiento` 0,6) -- solo se lee.
- `unity/PriceMap/Assets/UI/PantallaMapa.uss` 1223-1249 (`.buscador` + transición, `--arrastrando`, `--sin-transicion`) -- añadir `.buscador--animando { transition-duration: 0s; }`.
- Pruebas que miran `style.top`/`resolvedStyle` justo tras `Soltar` (`PruebasBuscador.cs`, `PruebasGestosEnPanel.cs`, `PruebasCerca.cs`): ajustar para que terminen la animación (método `internal TerminarAnimacion()`) o usen `ClaseSinTransicion`; la lógica (`Fraccion`, `Top`) no cambia.

## Tasks & Acceptance

**Execution:**
- [x] `HojaBuscador.cs` -- fracción visual, animación al soltar (toque y arrastre), interrupción al tocar, respeto a `ClaseSinTransicion`, `internal TerminarAnimacion()`
- [x] `PantallaMapa.uss` -- `.buscador--animando`
- [x] Función pura de la curva (p. ej. `FisicaHoja`-aparte o estática en `HojaBuscador`: `Curva(t)`, `DuracionMs(distancia)`) con pruebas: empieza en 0, acaba en 1, monótona, duración entre 220 y 380 ms
- [x] `PruebasBuscador.cs` -- (a) tras `Soltar` con destino completa, la fracción visual está entre origen y destino y llega a la parada tras avanzar el tiempo; (b) con `sin-transicion` salta directo; (c) un `PointerDown` a mitad la detiene; (d) la lógica (`Top`) ya es la final al soltar

**Acceptance Criteria:**
- Given la hoja arrastrada y soltada, when se suelta, then la hoja se desliza a su parada en ~0,3 s en vez de saltar.
- Given «Quitar animaciones», then no hay animación.
- Given una animación en curso, when toco la hoja, then se queda bajo el dedo sin saltar.

## Implementation Notes

- Implementación del 04/12/2026 en la rama `unity`; se conservan los cambios previos del árbol de trabajo.
- `unity/PriceMap/Assets/Scripts/UI/HojaBuscador.cs`: fracción visual separada durante la animación; fuera de ella sigue a `FisicaHoja`. La lógica y el foco cambian al soltar. Curva cúbica de salida sin sobrepasar el destino, duración `220 + 160 * abs(distancia)` ms (distancia limitada a 1). No se incorpora la velocidad inicial: se mantiene la curva sencilla y monótona; la velocidad sigue decidiendo la parada en la física intacta.
- Reloj reutilizable `schedule.Execute(...).Every(16)` con tiempo real independiente de la escala temporal; se pausa al terminar o interrumpir. El tick no crea delegados, colecciones ni elementos. `AvanzarAnimacion(ms)` permite probar el mismo paso con tiempo explícito; `TerminarAnimacion()` dibuja la parada sin repetir eventos.
- `PointerDown` y `Bajar` toman la última posición dibujada sin avanzar el reloj. `Abrir`, `Poner` y `Plegar` aplican su destino inmediatamente y cancelan el reloj anterior. Ocultar o separar del panel termina el viaje. La propiedad `SinTransicion` termina cualquier animación al activarse; añadir directamente la clase también evita animar al soltar y se comprueba en cada tick.
- `unity/PriceMap/Assets/UI/PantallaMapa.uss`: nueva clase `.buscador--animando` con duración cero para evitar sumar la transición USS al movimiento por código.
- Búsqueda previa de pruebas que observan estilo/posición después de `Soltar`: en `unity/PriceMap/Assets/Tests/EditMode/PruebasBuscador.cs` se termina explícitamente el viaje antes de comprobar el estilo final y antes del siguiente lanzamiento en la prueba de paradas consecutivas. Se añaden casos de curva, duración, lógica inmediata, posiciones intermedias/finales, toque, lanzamiento, interrupción, reducción de animaciones y operaciones directas.
- `unity/PriceMap/Assets/Tests/EditMode/PruebasGestosEnPanel.cs`: las pruebas anteriores ya usan `ClaseSinTransicion`; se añade una prueba con animación habilitada que envía un `PointerDown` real al panel, comprueba la interrupción y continúa arrastrando desde ahí. Se coloca aquí la comprobación de evento real del apartado (c), junto a una prueba determinista de `Bajar` en `PruebasBuscador`.
- Revisadas `PruebasCerca.cs` y la suelta de `PruebasBusqueda.cs`: comprueban estado lógico, contenido y accesibilidad, sin exigir posición visual final; no requieren cambios. `FisicaHoja` y `EscuchaGesto` no se modifican.
- Verificación estática: `git diff --check` sin errores de espacios. Bloque `frozen-after-approval` preservado byte a byte. Casillas de ejecución marcan código/pruebas escritos, no pruebas ejecutadas.
- Pendiente: compilar y ejecutar las pruebas en Unity y comprobar el movimiento/interrupción en móvil. No se ejecuta Unity por indicación del usuario (licencia por lotes caída). Sin commit ni cambios a `.meta`, `.unity` o `.asset`.

## Verification

**Commands:**
- `-testFilter "PruebasBuscador|PruebasCerca|PruebasGestosEnPanel|PruebasGestoDosDedos"` -- pendiente de ejecución (licencia de Unity por lotes caída; no ejecutado en esta implementación).

**Manual checks:**
- En el móvil, tirón hacia arriba de la cápsula: sube deslizando y frena suave; tocarla a mitad la detiene.

## Review Triage Log

- medium (arreglado por Claude): `AlBajar` interrumpia la animacion antes del chequeo de avatar/X; tocar el avatar a mitad dejaba la hoja congelada entre paradas. Ahora `InterrumpirAnimacion` va despues de ese chequeo.
