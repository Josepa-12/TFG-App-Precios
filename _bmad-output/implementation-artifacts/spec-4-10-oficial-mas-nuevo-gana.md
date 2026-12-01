---
title: 'Historia 4.10: un precio oficial más nuevo que los aportes gana'
type: 'feature'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Con ≥ 3 aportes en 183 días mandan siempre los clientes (4.10a), aunque el negocio declare un precio nuevo o la web se consulte después del último aporte; la ficha enseña un precio que el negocio ya cambió.

**Approach:** Decisión del usuario (01/12): si la fuente oficial que manda (declaración válida más reciente o web con importe) tiene fecha estrictamente posterior al aporte más reciente de los usados, gana lo oficial con su origen y frescura; con la misma fecha o anterior, los clientes. Una web «a consultar» no tiene fecha de precio: siguen mandando los clientes. Los clientes vuelven a mandar en cuanto llega un aporte posterior. Solo `CalculadoraPrecio` y sus pruebas.

</frozen-after-approval>

## Implementation Notes

- Hecho directamente por Claude (cambio de pocas líneas en `CalculadoraPrecio.Calcular`); las dos fechas se comparan en UTC y limitadas a «ahora». Pruebas nuevas en `PruebasPrecio` (declaración y web posteriores, misma fecha, aporte posterior, web «a consultar», declaración con fecha futura). 176/176 (`PruebasPrecio|PruebasEstadisticos|PruebasFicha|PruebasMarcadores|PruebasLugares`).

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Fecha oficial futura gana a un aporte posterior | low | Los aportes se limitaban a «ahora» y la oficial no. | patch |
| 2 | La frescura del ganador oficial sin comprobar | low (gap) | Añadido a la prueba de la declaración. | patch |
| 3 | La fecha de la web es la de consulta, no la del cambio de precio | medium (producto) | Una web releída con el mismo precio taparía a los clientes; decidir con el usuario. | defer |
| 4 | Faltan casos (tramos, grupo no usado, `DateTimeKind` mezclados, web nueva con declaración vieja) | low | Siguen la regla ya probada; añadirlos no cambia el comportamiento. | reject |
| 5 | Al ganar lo oficial se pierde la información de los clientes | low | Diseño: las pastillas (4.10c) leerán los aportes aparte. | reject |
| 6 | Spec, CLAUDE.md y memoria sin actualizar; finales de línea | false | Se hace en el cierre; los avisos LF/CRLF son los de siempre del repositorio. | reject |

