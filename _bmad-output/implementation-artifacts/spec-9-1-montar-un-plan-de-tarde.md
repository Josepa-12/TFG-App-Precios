---
title: 'Historia 9.1: montar un plan de tarde'
type: 'feature'
created: '2026-11-18'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 9'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No se puede organizar una salida con varios sitios (FR54, FR10, UX-DR13).

**Approach:** "Añadir al plan" en la fila de acciones de la ficha (de un lugar o de un punto libre) añade la parada. Botón "Plan" en el mapa abre la tarjeta del plan (paradas ordenables, quitar, personas, qué se usará). `ServicioPlan` es dueño de `usuarios/<uid>.plan` (AD-18).

## Boundaries & Constraints

**Always:**
- **Modelo** (`Plan`, Dominio): `personas` (1–20, 1 por defecto), lista ordenada de `Parada`. Una `Parada` es **de lugar** (`lugarId` + lista de `conceptoId` elegidos, vacía al añadir) o **de punto** (`id` de 20 alfanuméricos, `nombre` ≤ 40, `lat`, `lon`, `direccion` opcional; sin conceptos). Un plan por usuario; máximo 8 paradas; un lugar no se repite; un punto no se repite si hay otro a menos de 5 m.
- **Guardado:** `usuarios/<uid>.plan` como mapa completo con actualización por campo (`Update("plan", …)`, AD-18). Sin cuenta: `ExigirCuenta`. Negocio: sin plan (ni botón ni campo).
- **Ficha:** "Añadir al plan" / "En tu plan" (seleccionado; tocar lo quita). Vale en la ficha de un lugar y en la de un punto libre o dirección buscada (`AbrirPunto`). Toast "Añadido al plan · Ver plan".
- **Nombre de un punto:** automático al añadir (nombre o dirección del resultado; si no hay, "Punto del mapa"); se puede renombrar en la tarjeta del plan (campo de 40 con contador, como `DialogoNombre`). Sin diálogo al añadir.
- **«¿Qué usarás?»** nace sin ningún concepto marcado. Sin marcas, 9.2 usará el resumen del lugar. Los puntos no tienen esa sección.
- **Botón "Plan"** en el mapa (pila izquierda bajo la píldora), solo con paradas, con su número. **Se oculta mientras se elige o se navega una ruta** y vuelve al terminar; "Añadir al plan" de la ficha funciona siempre.
- **Tarjeta del plan** (UX-DR13): hoja "Tu plan"; selector de personas (− / +, 48 dp); paradas con número, nombre, tipo y precio resumido; asa para arrastrar; "Subir"/"Bajar" visibles en cada fila (alternativa sin arrastre, las que usa TalkBack); "Quitar"; "¿Qué usarás?" despliega los conceptos del lugar con casillas. "Vaciar plan" con confirmación.
- **Parada huérfana** (lugar que ya no existe): se muestra tachada como "Lugar no disponible", sin precio ni acciones salvo "Quitar"; el orden no cambia solo y no se quita sola.
- **Mapa:** con la tarjeta abierta, cada parada muestra su número encima del marcador (los puntos, sobre una chincheta `ChinchetaPunto`).
- **Varios móviles:** `ServicioPlan` escucha el documento y aplica lo que llega sin volver a subirlo (como `ServicioAjustesNube`).
- **Sin conexión:** cambios en la cola de Firestore.
- TalkBack: "Parada 2 de 4, Bar Pepe" con acciones Subir/Bajar/Quitar.

**Never:** sin gasto (9.2), sin ruta (9.3), sin varios planes.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Añadir | "Añadir al plan" en Bar Pepe | Parada 1 sin conceptos marcados; aparece botón "Plan · 1" |
| Añadir punto | "Añadir al plan" en la ficha de un punto | Parada de punto con nombre automático; editable en la tarjeta |
| Repetido | Añadir otra vez | Botón ya en "En tu plan"; tocar lo quita |
| Punto cercano | Punto a < 5 m de otro del plan | Se trata como repetido |
| Máximo | Novena parada | "El plan admite 8 paradas" |
| Subir | "Subir" en la parada 3 | Pasa a 2 |
| Arrastrar | Parada 1 al final | Orden actualizado |
| Personas | + tres veces | 4 personas |
| Mínimo | − con 1 | Desactivado |
| Máximo personas | + con 20 | Desactivado |
| Qué usarás | Marca "Menú" | Guardado en la parada |
| Renombrar | Cambiar el nombre de un punto | Guardado; vacío o > 40 no se acepta |
| Huérfana | Lugar que ya no existe | Tachada, solo "Quitar" |
| Navegando | Ruta en curso | Botón "Plan" oculto; añadir desde la ficha sigue |
| Sin cuenta | Añadir | Hoja de cuenta y vuelta |
| Negocio | Cuenta de negocio | Sin "Añadir al plan" ni botón; reglas rechazan `plan` |
| Otro móvil | Cambio llega por la escucha | Se repinta sin volver a subir |
| Vaciar | Confirmar | Plan vacío; botón "Plan" desaparece |

</frozen-after-approval>

## Code Map

- (Reconciliado el 03/12/2026: se añadieron `BotonAnadirPlan`, `IconoPlan` y `PantallaMapaRecorrido`/9.3 amplió el chip.) Nuevos: `Dominio/Plan.cs`, `Dominio/Parada.cs`, `Dominio/ReglaPlan.cs` (añadir, mover, límites, repetido, punto cercano), `Aplicacion/IPlan.cs`, `Aplicacion/ServicioPlan.cs` (`cuentas.Plan`, como `ServicioAjustesNube`/`ServicioFavoritos`), `Adaptadores/Firebase/PlanFirestore.cs`, `UI/TarjetaPlan.cs`, `UI/BotonPlan.cs` (hereda de `BotonRedondo`), parcial `UI/PantallaMapaPlan.cs`.
- `UI/FilaAcciones.cs` y `UI/FichaLugar.cs` (botón "Añadir al plan", también en punto libre), `UI/CapaMarcadores.cs` (números), `UI/PantallaMapa.cs`, `PantallaMapa.uxml/.uss` (hueco `hueco-plan`), textos `plan.*` en `Textos_es-ES.asset` y `ClavesTexto`.
- `firebase/firestore.rules`: función `planValido(datos)` llamada desde la creación y la actualización de `usuarios/<uid>`. `personas` entero 1–20; `paradas` lista con `size() <= 8`; sin bucles en las reglas: comprobar cada posición 0–7 con `paradaValida(p)` guardada con `size()`. Cada parada, o `lugarId`+`conceptos`, o `id`+`nombre`+`lat`+`lon`(+`direccion`), con claves exactas y tamaños acotados. Negocio: `!('plan' in datos)`. Pruebas en `firebase/pruebas/plan.test.js`.
- Tests: `PruebasPlan.cs` (regla y servicio), `PruebasPlanEnPanel.cs` (tarjeta, botón, ficha, TalkBack).

## Tasks & Acceptance

**Execution:**
- [ ] **Maqueta primero** (regla del proyecto: cambio visual): página Artifact con el botón "Plan" en la pila izquierda, la tarjeta "Tu plan" (filas con asa, Subir/Bajar, Quitar, "¿Qué usarás?", huérfana tachada, punto renombrable) y "Añadir al plan" en la ficha; enlace en mensaje propio y preguntar en el turno siguiente (posición exacta del botón, aspecto de las filas).
- [ ] Modelo y `ReglaPlan` con pruebas.
- [ ] Servicio (escucha y cola) y adaptador; reglas con `plan.test.js` (`npm test`).
- [ ] Botón en la ficha (lugar y punto) y botón "Plan" (oculto navegando).
- [ ] Tarjeta con orden, personas, conceptos, renombrar y huérfana; TalkBack; captura "plan".

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

- 03/12/2026: preguntas resueltas con el usuario antes de implementar. (1) «¿Qué usarás?» sin marcas al añadir. (2) **Se admiten puntos libres además de lugares** (cambia el modelo de `Parada`, que ya no es solo `lugarId`; 9.2 y 9.3 deberán tratar paradas sin precio y 9.3 navegar a una coordenada). (3) Nombre del punto automático y editable luego. (4) Parada huérfana tachada con «Quitar». (5) Botón «Plan» oculto con ruta en curso; «Añadir al plan» sigue. Por defecto de Claude, sin preguntar: escucha entre móviles, punto repetido a < 5 m, id del punto de 20 alfanuméricos, la forma exacta de las reglas.
- 03/12/2026: maqueta (https://claude.ai/artifact/7gJPFL9HTtHakXWodvTDGk, `docs/diseno/plan/maqueta.html`, hecha a partir del prototipo `prototipo/extras.js`). Elegido por el usuario: **botón «Plan» opción A** (chip de cristal de 38 dp bajo la píldora del filtro, icono de lista y «Plan · N paradas») y **filas opción B** (compactas: una línea con número, nombre y asa; solo la fila tocada abre «¿Qué usarás?», Subir/Bajar/Quitar; la huérfana lleva «Quitar» en la línea). Ficha: fila `plan-row` del prototipo («Añadir al plan» / «En tu plan de tarde · parada N», «+»/check). Marcadores con insignia de número arriba a la izquierda (la derecha es del €); punto libre sobre `ChinchetaPunto`.

## Review Triage Log

- 03/12/2026, una ronda (subagente): 5 arreglos (acciones pendientes sin lectura → `ResultadoPlan.Error` con toast; movimientos y renombrado por id de parada; repintar al llegar las altas ajenas; dirección del punto recortada a 200; tarjeta que se cierra sin cuenta) y 7 pruebas nuevas. Aceptado: `Restaurar` no devuelve el plan si falla el borrado de la cuenta (igual que favoritos y ajustes). Sin prueba de «ruta eligiéndose» (la cubre `BotonPlanDebeVerse`). 568/568 filtradas, reglas 618/618.

## Verification

**Commands:**
- Filtro de pruebas de la épica 9: `-testFilter "PruebasPlan|PruebasPlanEnPanel|PruebasCuentas|PruebasArranque|PruebasFicha|PruebasMarcadores"`; `cd firebase/pruebas && npm test` (se toca `firebase/`); captura de PC con `-solo Plan`.
- **Reglas nuevas: el usuario las publica en la consola al terminar.**
