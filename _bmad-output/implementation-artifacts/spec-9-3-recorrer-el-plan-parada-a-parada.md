---
title: 'Historia 9.3: recorrer el plan parada a parada'
type: 'feature'
created: '2026-11-18'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 9'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-2-7-navegar-giro-a-giro.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-4-2-la-visita-queda-verificada-al-acercarme.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Con el plan hecho, hay que buscar cada parada a mano (FR56).

**Approach:** "Empezar ruta" en la tarjeta del plan inicia la navegación (2.7) a la primera parada. Al terminar cada una ("Finalizar ruta", 2.9), el plan queda en pausa con un toast; para seguir se toca el chip del plan y «Continuar plan» (reconciliado el 03/12/2026 con el Change Log). Cada parada con precios crea su visita como cualquier ruta (4.2), porque usa el mismo `ServicioNavegacion`.

## Boundaries & Constraints

**Always:**
- **Estado del recorrido** (`RecorridoPlan`, Aplicación): parada actual y hechas; en `IPreferencias` para retomar si se cierra la app ("Continuar el plan: parada 2 de 4").
- **Entre paradas:** sin tarjeta propia. Toast «Parada 1 hecha» y pausa; en la tarjeta del plan, «Continuar plan» (botón principal con el nombre de la siguiente, abre «Cómo llegar») y «Terminar el plan». Nunca arranca sola la siguiente.
- **Saltar:** "Saltar esta parada" en la tarjeta del plan durante el recorrido.
- **Fin:** tras la última, "¡Plan terminado!"; el plan se conserva (el usuario lo vacía si quiere).
- **Modo de viaje:** el de la fila de acciones (2.6) para todo el recorrido; cambiable entre paradas.
- **Visitas:** sin código especial; prueba de integración que encadena navegación falsa y `ServicioVisitas`.
- **Sin conexión** (UX-DR16): al abrir el plan, último gasto guardado (9.2); "Empezar ruta" usa la ruta aproximada de la 2.6 con su aviso.
- TalkBack: la tarjeta entre paradas toma el foco y se anuncia.

**Never:** sin optimizar el orden automáticamente (lo decide el usuario).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Empezar | Plan de 3 paradas | Navegación a la 1 |
| Llegar | "Has llegado" y «Finalizar ruta» | Toast «Parada 1 hecha»; el chip pasa a «Plan · parada 2 de 3» |
| Siguiente | «Continuar plan» en la tarjeta | «Cómo llegar» a la 2 |
| Saltar | "Saltar esta parada" en la 2 | Navegación a la 3 |
| Última | Termina la 3 | "¡Plan terminado!" |
| Cerrar app | Cerrada entre paradas | Al abrir: toast «Continuar el plan: parada 2 de 3» que abre la tarjeta |
| Visita | Parada con precios, restante ≤ 5 min | Visita creada |
| Punto sin precio | Parada sin plantilla de precio | Sin visita |
| Sin conexión | Abrir plan | Último total y ruta aproximada |

</frozen-after-approval>

## Code Map

- Nuevos: `Aplicacion/RecorridoPlan.cs`, `UI/PantallaMapaRecorrido.cs`, `UI/HojaPlanTerminado.cs` (sin `TarjetaEntreParadas`).
- `Aplicacion/ServicioPlan.cs`, `ServicioNavegacion.cs` (`RutaTerminada`), `ServicioVisitas.cs` (sin cambios; prueba de integración).
- `UI/TarjetaPlan.cs` ("Empezar ruta", "Saltar"), `UI/TarjetaLlegada.cs` (2.9).
- Tests: `PruebasRecorridoPlan.cs`.

## Tasks & Acceptance

**Execution:**
- [ ] `RecorridoPlan` con persistencia y pruebas.
- [ ] Tarjeta entre paradas, saltar y fin.
- [ ] Prueba de integración con visitas.
- [ ] Sin conexión y captura "recorrido".

**Acceptance Criteria:**
- Dada la suite EditMode, cuando se ejecuta, entonces cada fila de la matriz pasa.

## Spec Change Log

- 03/12/2026: maqueta https://claude.ai/artifact/4zUaHVC5ZjD6i5daWgWioZ (`docs/diseno/plan/maqueta-recorrido.html`). Decisiones del usuario: «Empezar ruta»/«Continuar plan» abren «Cómo llegar» (como «Ir»); puntos libres se navegan a su coordenada y no crean visita; el chip dice «Plan · parada N de M» durante el recorrido. **Renegociado por el usuario (anula la fila «Llegar» y la regla «Entre paradas» de la parte congelada):** al llegar a una parada NO se ofrece la siguiente de inmediato (la persona va a comer, etc.): tras «Finalizar ruta» (2.9) solo sale un toast «Parada 1 hecha» y el plan queda en pausa; para seguir, se toca el chip «Plan · parada 2 de 3» y en la tarjeta del plan se pulsa **«Continuar plan»** (botón principal con el nombre de la siguiente, abre «Cómo llegar»). Sin tarjeta `TarjetaEntreParadas` ni hoja entre paradas (se descarta del Code Map). La tarjeta del plan en recorrido: hecha en verde con check, «Ahora» con borde azul, «Saltar esta parada» y «Terminar el plan». Al terminar la última: «¡Plan terminado!» (hoja con resumen, «Cerrar» y «Vaciar plan»; el plan se conserva). Al abrir la app a mitad: toast «Continuar el plan: parada 2 de 3» que abre la tarjeta; no navega solo.

## Review Triage Log

- 03/12/2026, una ronda (Opus): 7 arreglos (toast de parada hecha tras el cierre automático; «¡Plan terminado!» diferido si se empieza otra ruta; quitar a mano lo pendiente no termina el plan con 0 hechas; huérfanas solo cuando los lugares han cargado; prueba de sin conexión con el total; icono del check al cambiar de tema; foco de TalkBack tras «Terminar el plan») y 9 pruebas nuevas. Aceptado: «llegado» solo en memoria si Android mata la app antes de «Finalizar». 839/839 filtradas, sin reglas nuevas.

## Verification

**Commands:**
- Pruebas EditMode por lotes; captura de PC "recorrido".

**Manual checks:**
- Recorrido real de dos paradas por Sanlúcar.
