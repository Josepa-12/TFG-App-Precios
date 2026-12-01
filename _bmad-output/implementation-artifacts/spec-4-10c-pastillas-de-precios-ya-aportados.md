---
title: 'Historia 4.10, parte 3: pastillas con precios ya aportados en «otro precio»'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '3e70da729630aed2dcaa221c717cc4040a02b28f'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En el paso «otro precio» de la pregunta de llegada el cliente solo puede deslizar la regla o escribir el importe; FR25 y el criterio de la 4.5 piden además poder elegir uno de los precios que ya aportaron otros clientes.

**Approach:** Encima de la regla, hasta 3 pastillas con los importes fijos más repetidos de ese mismo concepto o variante en los aportes públicos del lugar de los últimos 6 meses; tocar una pone el número y la regla en ese importe (sin enviar). Los aportes salen de la escucha en tiempo real de la 4.10b; nada se guarda.

## Boundaries & Constraints

**Decisiones (01/12, usuario):** 1) historia partida en tres; esta es la 4.10c (pastillas); spec entero (~2.060 tokens); 2) basta 1 aporte para que un importe salga; 3) maqueta opción A (https://claude.ai/artifact/Hbvx66sW9SnxerNUXRzDNy): entre el texto de ayuda y la regla, rótulo «Lo que pagaron otros clientes» (`t-meta`) y una fila (que salta de línea) de pastillas redondas de 44 dp con solo el importe (`FormatoPrecio.Euros`), fondo `--color-surface-2` y borde `--color-border`; la elegida, borde de 2 dp `--color-accent`, texto `--color-accent-text` y una marca ✓ delante. Sin el número de clientes.

**Always:**
- **Regla pura** (Dominio, `ReglaPreciosAportados.MasRepetidos(aportes, conceptoId, ahora)`): solo aportes fijos válidos con `ConceptoId` exacto (`AportePrecio.De`) y `Creado` dentro de `ParametrosNegocio.VentanaAportesDias` (fechas futuras limitadas a «ahora», como `CalculadoraPrecio`); agrupa por importe exacto en céntimos; ordena por veces (desc) y, a igualdad, por el aporte más reciente (desc) y después por importe (asc); devuelve como mucho `ParametrosNegocio.PastillasMaximo` (3) pares importe/veces.
- **Concepto:** `Flujo.Elegida.ConceptoId` (ya trae `concepto@variante`) o, en pionero, `Flujo.SugeridoElegido.Id`, el mismo id que envía `EnviarOtro`.
- **Escucha:** mientras la hoja de la pregunta está abierta, su lugar se escucha (prioridad tras la ficha abierta, dentro del máximo de 30) aunque no se vea en el mapa; al cerrarla, vuelve la lista normal.
- **En vivo:** si llegan aportes con el paso abierto, solo se rehace la fila de pastillas (no se pierde lo escrito, el valor ni la edición).
- **Tocar una pastilla:** termina la edición si la había, pone `Valor` (número, regla y `Enviar` habilitado) y la marca como elegida; mover la regla o escribir otro importe la desmarca. Una pastilla cuyo importe es el valor actual sale marcada.
- **TalkBack:** el rótulo y cada pastilla (botón) en el orden del paso (tras el texto de ayuda, antes de la regla), con el importe hablado (`FormatoPrecio.Hablado`) y su estado elegido.
- Sin aportes (o sin servicio de aportes, sin conexión, escucha fallida): no hay fila y el paso queda igual que en la 4.5b.

**Never:** tramos de hostelería ni el paso «¿Te costó X €?»; enviar al tocar; escribir nada en Firestore; cambiar reglas de Firebase; cambiar `ReglaImporte` ni el cálculo de la 4.10a.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tres más repetidos | 14,50 ×4, 15 ×2, 13 ×2, 16 ×1 | 14,50 · 15 · 13 (15 más reciente que 13) | N/A |
| Variante | Aportes de `menu` y de `menu@noche`; pregunta de `menu@noche` | Solo los de `menu@noche` | N/A |
| Fuera de ventana | Un aporte de hace 200 días | No cuenta | N/A |
| Tramos | Aportes `gasto-persona` | Ignorados | N/A |
| Tocar | Pastilla 14,50 con la regla en 12 | Número y regla en 14,50; pastilla marcada; nada enviado | N/A |
| Escribiendo | Campo abierto y toque en pastilla | Edición terminada y valor 14,50 | N/A |
| Llega un aporte | Paso abierto con valor cambiado | Pastillas rehechas; valor y edición intactos | N/A |
| Lugar no visible | Pregunta de un lugar fuera de la vista | Se escucha y salen sus pastillas | N/A |
| Sin aportes | Ninguno o escucha fallida | Sin fila; paso como en la 4.5b | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Dominio/AportePrecio.cs` -- `De(lista, id)`, `EsValido`, `EsTramo`, `Creado` (reutilizar).
- `Scripts/Dominio/CalculadoraPrecio.cs` l.~72 -- cómo limita fechas y la ventana (`Comparable(ahora)`); copiar el criterio, no el código del cálculo.
- `Scripts/Dominio/ParametrosNegocio.cs` l.23-30 -- añadir `PastillasMaximo = 3`.
- Nuevo `Scripts/Dominio/ReglaPreciosAportados.cs` (+ par `PrecioAportado { ImporteCent, Veces }`).
- `Scripts/Aplicacion/ServicioAportesLugares.cs` l.71-113 -- `Actualizar(fichaId, …)` admite un segundo id prioritario (el de la pregunta) tras la ficha; `De(lugarId)` da los aportes; `Cambiado(id)`.
- `Scripts/UI/PantallaMapaAportes.cs` l.49-53 -- pasar `PreguntaVista?.Lugar?.Id` (o `visitasPreguntas.PreguntaAbierta.LugarId`) como segundo prioritario; en `AlCambiarAportes`, si es el lugar de la pregunta abierta, `PreguntaVista.RefrescarPastillas(...)` y redeclarar en TalkBack.
- `Scripts/UI/HojaPregunta.cs` `PintarPrecio` l.240-272 -- fila de pastillas (lista pública `Pastillas`, `ElegirPastilla(indice)`, `RefrescarPastillas`), tras `Aviso` y antes de `Regla` (maqueta A); la hoja recibe una función que devuelve los aportes del lugar (no conoce `ServicioAportesLugares` directamente si se evita fácil). `ActualizarPrecio` l.293 desmarca/marca.
- `Scripts/UI/PantallaMapaPreguntas.cs` `DeclararPrecio` l.224-250 -- declarar rótulo y pastillas tras `Aviso` y antes de `Regla`; construcción de la hoja l.162.
- Estilos en `Assets/UI/PantallaMapa.uss` (clases `pregunta-pastilla`, `pregunta-pastilla--elegida`), con tokens de `Estilos/Tokens.uss`; textos con clave (`ClavesTexto`, `PrepararInterfaz.TextosEs`, Localization).
- `Scripts/Arranque/CapturaPruebas.cs` rutina `Preguntas` -- capturas `pregunta-pastillas(-oscuro)` con aportes inventados solo en la captura (como `Clientes` de la 4.10b, l.~3244).
- Pruebas: regla en `PruebasPrecio` (o nueva `PruebasPreciosAportados`); servicio en `PruebasAportesLugares`; hoja en `PruebasPreguntasEnPanel`.

## Tasks & Acceptance

**Execution:**
- [x] `ReglaPreciosAportados` + parámetros -- importes más repetidos, puro.
- [x] `ServicioAportesLugares` + `PantallaMapaAportes` -- escuchar el lugar de la pregunta y avisar a la hoja.
- [x] `HojaPregunta` + `PantallaMapaPreguntas` + USS + textos -- fila de pastillas, tocar, refresco en vivo y TalkBack.
- [x] Captura `pregunta-pastillas(-oscuro)` en la rutina `Preguntas`.
- [x] Pruebas -- una por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y nada de la pregunta, la regla, la ficha ni los aportes se rompe.
- Dado TalkBack, cuando se recorre el paso, entonces las pastillas se leen tras el texto de ayuda con su importe y su estado.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Verdict | Evidencia | Ruta |
|---|----------|---------|-----------|------|
| 1 | Reloj de las pastillas fijo al arrancar (desempate por fecha roto en la sesión; ventana que no avanza) — Blind + Edge | medium | `PantallaMapa.ahora` se fija en `Inicializar` (l.193); `MasRepetidos` recorta lo posterior a ese instante | patch |
| 2 | Ninguna prueba cubre el pionero (`SugeridoElegido.Id`) — Verification + Blind | medium | Todas las `Pastillas_*` van por `AbrirOtro()` con `Elegida` | patch |
| 3 | `catch` sin registro en `RefrescarPastillas` | low | Una escucha rota se ve como «sin aportes» sin rastro en logcat; arreglo de una línea | patch |
| 4 | Doble aviso y foco al número al tocar una pastilla editando | low | `TerminarEdicion` + `ActualizarPrecio`; sin TalkBack el foco no se ve y con TalkBack se recupera | reject |
| 5 | La pastilla elegida crece con la marca y puede saltar de línea | low | 3 pastillas de ~80 dp caben en 350 dp; solo con letra muy grande; reservar el hueco descuadra la maqueta | reject |
| 6 | `PrecioAportado.Veces` sin uso en pantalla | low | El spec pide pares importe/veces; la maqueta A no muestra el número | reject |
| 7 | TalkBack solo lee el importe de la pastilla | low | El rótulo se lee justo antes; el spec pide el importe hablado | reject |
| 8 | Condición «válido» duplicada con `Enviar` | low | Sin daño nombrado hoy | reject |
| 9 | El lugar de la pregunta ocupa una escucha en todos los pasos | low | Una de 30; efecto despreciable | reject |
| 10 | Sin prueba de foco al bajar el número de pastillas ni con «enviando» | low | Caminos raros; el refresco con más pastillas sí se prueba | reject |
| 11 | La captura en oscuro depende del aporte de la vuelta en claro | low | La comprobación es genérica (`Aportados[0]`); solo afecta a la foto | reject |
| 12 | Faltan CLAUDE.md, memoria del TFG y sprint | false | Se actualizan al cerrar la historia (paso 5), no en el código | reject |
| 13 | Una pastilla enfocada cambia de importe en silencio al reordenarse | low | Requiere TalkBack en la pastilla justo cuando llega un aporte; el arreglo añade estado | reject |
| 14 | La fila aparece mientras se arrastra la regla y la desplaza | low | Solo si llegan aportes en mitad del arrastre; el valor sigue el dedo por la captura del puntero | reject |

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPrecio|PruebasAportes|PruebasPreguntas|PruebasFicha|PruebasArranque|PruebasTextos"` -- expected: todo en verde.
- Captura: `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: `pregunta-pastillas(-oscuro)` sin solapes.
