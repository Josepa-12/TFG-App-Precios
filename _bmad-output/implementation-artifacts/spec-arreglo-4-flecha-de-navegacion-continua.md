---
title: 'Arreglo 4: la flecha de navegación se mueve de forma continua, sin teletransportarse'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Navegando, la flecha (y la cámara que la sigue) saltan de un punto GPS al siguiente (~1 lectura por segundo) en vez de deslizarse: se ve que se teletransporta. `PantallaMapa.PosicionMostrada` devuelve el punto real/proyectado de la última lectura, y `Update` lo pasa tal cual a `MarcadorPosicion.Actualizar` y a `SeguirCamara`.

**Approach:** Un suavizado de la posición mostrada: entre lectura y lectura, el punto mostrado avanza de forma continua (velocidad uniforme hacia la última lectura, sin parar y arrancar en cada una) y la cámara sigue ese punto suave. Solo hay salto directo si se pierde la señal y vuelve (`navegacion.SinSenal` de verdadero a falso), si el objetivo está a más de 100 m del punto mostrado, al empezar la ruta/cámara o con las animaciones quitadas en Accesibilidad (`animacionesQuitadas`).

## Boundaries & Constraints

**Always:** Lógica pura y probable en una clase pequeña de la capa UI o Aplicación (p. ej. `SuavizadoPosicion`, sin `UnityEngine.Time`: recibe `dt`). Sin reservar memoria por fotograma. `PosicionMostrada` sigue devolviendo el punto real/proyectado (lo usan las reglas y las pruebas); se añade `PosicionSuave` para dibujar y seguir. Solo navegando (`Navegando` o `RutaEnCamara`); fuera de la navegación el marcador no cambia. El punto suave no se adelanta nunca más de 1,5 s al último dato (si dejan de llegar lecturas, se detiene, no inventa camino); en coche a ≤ 40 m de la ruta el destino sigue siendo el punto proyectado sobre la línea.

**Never:** No tocar `ServicioNavegacion`, `ReglaNavegacion` ni el recálculo de rutas. No cambiar el filtro de la brújula ni el suavizado propio de `CamaraMapa.Seguir` (0,6 s) salvo que sea imprescindible, y entonces anotar por qué.

## I/O & Edge-Case Matrix

| Escenario | Estado | Resultado |
|---|---|---|
| Lecturas cada 1 s a 14 m/s | cada fotograma | el punto avanza ~uniforme; ningún fotograma mueve más de 2× el avance medio |
| Lectura a 150 m del punto mostrado | salto de GPS | salta directamente |
| Sin señal 10 s y vuelve | `SinSenal` true→false | salta a la posición recuperada (única excepción de teletransporte, pedida por el usuario) |
| Dejan de llegar lecturas | sin dato nuevo | se detiene en el último dato |
| `animacionesQuitadas` | siempre | sin suavizado (igual que hoy) |

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs` 2916-2927 (`PosicionMostrada`), 2971-2981 (`SeguirCamara`, usa `PosicionMostrada`), ~4019-4025 (`marcadorPosicion.Actualizar(mapa, PosicionMostrada, ...)` en el `Update`/`LateUpdate` que corresponda; buscar dónde se llama a `SeguirCamara` y de dónde sale `dt`) -- sitios a cambiar por `PosicionSuave`.
- `unity/PriceMap/Assets/Scripts/UI/MarcadorPosicion.cs` 115-195 (`Actualizar`) -- recibe la coordenada ya suavizada; no necesita cambios si es posible.
- `unity/PriceMap/Assets/Scripts/Vectorial/CamaraMapa.cs` 138-190 (`Seguir`, suavizado exponencial 0,6 s) -- se queda.
- `ServicioNavegacion.SinSenal` (Aplicación) -- para detectar la vuelta de la señal.
- Pruebas que miran el marcador o la cámara tras mover el GPS: `PruebasCamaraNavegacion.cs`, `PruebasFlechaYSenal.cs`, `PruebasNavegacion.cs`: deben seguir verdes (con `animacionesQuitadas` o avanzando el reloj/`dt`).

## Tasks & Acceptance

**Execution:**
- [x] `SuavizadoPosicion.cs` (nuevo, puro) -- `Actualizar(objetivo, dt, saltar)` → coordenada suave; velocidad uniforme hacia el objetivo, tope de 1,5 s de adelanto, salto > 100 m
- [x] `PantallaMapa.cs` -- `PosicionSuave`; usarlo en el marcador y en `SeguirCamara`; saltar al empezar ruta/cámara, al volver la señal y con `animacionesQuitadas`
- [x] `Assets/Tests/EditMode/PruebasSuavizadoPosicion.cs` -- las filas de la matriz con números; más una de pantalla: dos lecturas separadas 14 m, tras medio segundo el marcador está a medio camino

**Acceptance Criteria:**
- Given navegando en coche con lecturas cada segundo, when pasan fotogramas entre ellas, then la flecha avanza sin saltos visibles.
- Given pérdida de señal y recuperación, when vuelve, then la flecha salta a la posición nueva.
- Given Accesibilidad con animaciones quitadas, then no hay suavizado.

## Implementation Notes

Implementado el 2026-12-04 en la rama `unity`. Implementación y pruebas escritas; aceptación visual y ejecución EditMode en Unity pendientes. El bloque `frozen-after-approval` se conserva sin cambios.

### Matemática y decisión de no extrapolar

- Se elige interpolación lineal con horizonte fijo `T = 1 s`, acorde con la cadencia nominal del spec. Al recibir un objetivo distinto `q`, se guarda el punto visible `p₀`, se pone `t = 0` y, en cada fotograma, `t = min(T, t + dt)` y `p(t) = p₀ + (q − p₀) · t/T`. La velocidad del tramo es constante: `v = (q − p₀)/T`. El origen permanece fijo durante todo el tramo; repetir el objetivo no reinicia ni el origen ni el tiempo. No se usa `Lerp(p_actual, q, k·dt)` ni una curva de entrada/salida: ambos desacelerarían al aproximarse a cada lectura.
- Para `qₙ = q₀ + n·14 m` con lecturas cada segundo, al llegar `qₙ` el punto visible está en `qₙ₋₁`. Durante el siguiente segundo recorre 14 m a 14 m/s. La lectura siguiente llega cuando acaba ese tramo y conserva la misma velocidad: no hay fotograma obligatorio de reposo ni rampa de aceleración entre lecturas. A 60 FPS cada paso es aproximadamente `14/60 = 0,233333 m`; después de 0,5 s se han recorrido 7 m. El coste es un retraso visual nominal de un segundo.
- Si llega un objetivo antes de terminar el tramo, el nuevo origen es el punto visible actual, nunca la lectura anterior: no hay discontinuidad de posición. Puede cambiar la velocidad o la dirección con datos irregulares. Si la lectura tarda más de un segundo, se alcanza el último dato y se espera. Mantener velocidad indefinidamente en ese caso sería incompatible con detenerse en el último dato sin inventar camino; no se promete continuidad de velocidad con cadencias arbitrarias.
- No se predice ninguna posición más allá del objetivo: el adelanto es **0 s**, por tanto cumple el máximo de 1,5 s. Al agotarse el segundo se asigna exactamente `q`, sin deriva residual. Se interpola latitud/longitud por el lado corto del antimeridiano; para tramos locales de hasta 100 m es una aproximación métrica suficiente. La distancia del umbral se calcula mediante haversine desde el punto visible: **más de** 100 m salta inmediatamente, aunque `dt = 0`. Un `dt` negativo, NaN o infinito no avanza el tramo.

### Integración, capas y archivos

- Nuevo `unity/PriceMap/Assets/Scripts/UI/SuavizadoPosicion.cs`: clase pura pequeña, sin Unity ni reloj propio; recibe `dt`, usa campos de valor y no reserva memoria por actualización. Está en `PriceMap.UI`, que ya referencia `PriceMap.Dominio` (dueño de `Coordenada`). No usa tipos de Vectorial ni requiere modificar ningún asmdef.
- `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs`: añade `PosicionSuave` solo para dibujo y seguimiento. `PosicionMostrada`, `VaEnLinea`, las reglas y el rumbo conservan su semántica. En coche, el objetivo continúa siendo la proyección cuando corresponde (≤ 40 m de la ruta). Fuera de `RutaEnCamara`, se devuelve la posición de siempre.
- El avance sucede una vez por `ActualizarCapas`, llamado desde `LateUpdate`, con `Time.unscaledDeltaTime`. La sobrecarga con `dt` explícito permite pruebas deterministas. `SeguirPosicion` registra el nuevo objetivo con `dt = 0`, sin consumir tiempo extra. Mientras el punto cambia, se actualiza el objetivo de cámara cada fotograma; siguen respetándose la cámara suelta, la ficha abierta y el umbral de brújula a pie cuando está parado. El seguimiento propio de cámara conserva sus 0,6 s y su orden actual de Update/LateUpdate.
- Se salta al iniciar el acercamiento de cámara y al comenzar la navegación (ya con la proyección disponible). `SenalCambiada` avisa de recuperación **antes** de que el servicio actualice la proyección: solo deja un salto pendiente, consumido por `AlNavegar`/`ActualizarCapas` con el dato actualizado. Con animaciones quitadas se asigna directamente el objetivo; también se sincroniza al releer Accesibilidad durante una navegación. No se modifican `ServicioNavegacion`, `ReglaNavegacion`, el recálculo, el filtro de brújula, `MarcadorPosicion` ni `CamaraMapa`.
- Nuevo `unity/PriceMap/Assets/Tests/EditMode/PruebasSuavizadoPosicion.cs`: nueve casos numéricos contando parametrizaciones, con 20 lecturas a 30/60/120 FPS, avance mínimo y máximo (detecta también pausas), mitad a 7 m, parada durante 10 s sin datos, saltos, umbral desde la posición visible, cambio de objetivo a mitad, `dt` inválido y antimeridiano.
- `unity/PriceMap/Assets/Tests/EditMode/PruebasCamaraNavegacion.cs`: se reutiliza su montaje real de pantalla para cuatro pruebas de integración: marcador y objetivo de cámara a 7 m tras 0,5 s (GPS lateral proyectado), señal perdida durante 11 s y recuperación a menos de 100 m, accesibilidad/salida de navegación y marcador avanzando con cámara suelta. Una prueba existente de salida de ruta avanza ahora explícitamente un segundo antes de exigir que la cámara reciba el destino final.
- Se preservan los cambios previos del árbol, incluidos los otros arreglos presentes en `PantallaMapa.cs` y Vectorial. Sin commit, sin editar `.meta`, `.unity` o `.asset`, sin arrancar Unity. Los auxiliares y binarios de verificación quedan únicamente en `.scratch/suavizado-posicion/`.

### Verificación realizada y pendiente

- **Correcto:** compilación C# aislada de UI con Roslyn y las referencias locales de su respuesta Bee, añadiendo el archivo nuevo. Compilación del assembly EditMode contra esa UI correcta; único aviso de obsolescencia ya existente en `PruebasIconoApp.cs`. Hubo que compilar también Vectorial en scratch porque su binario cacheado no incluía `CambioDeGiro`, presente en los cambios previos del árbol; no se modificó su código.
- **Correcto:** ejecución directa de los nueve casos numéricos de `PruebasSuavizadoPosicion` con NUnit y el C# real (`Coordenada` y `SuavizadoPosicion`), en el runtime .NET local, sin ejecutar el editor. Resultado: `9 casos numericos correctos (C# real, sin ejecutar Unity).` Respuesta de compilación y ejecutable reproducibles en `.scratch/suavizado-posicion/compilar.rsp` y `Verificar.dll`.
- **Correcto:** `git diff --check` (solo advertencias de conversión LF/CRLF del árbol).
- **Pendiente:** ejecutar el filtro EditMode indicado abajo, incluidas las pruebas de pantalla, y comprobar en móvil el movimiento de flecha/cámara y la recuperación tras un túnel. La compilación aislada y las pruebas puras no acreditan el comportamiento visual de Unity. No se ha intentado ejecutar Unity porque la licencia por lotes está caída y el usuario lo ha prohibido.

## Verification

**Commands:**
- `-testFilter "PruebasSuavizadoPosicion|PruebasCamaraNavegacion|PruebasFlechaYSenal|PruebasNavegacion"` -- **pendiente**, no ejecutado (necesita licencia de Unity activa).

**Manual checks:**
- En el móvil, navegar en coche: flecha y cámara se deslizan; tras un túnel, salta al volver.
