---
title: 'Historia 4.10, parte 1: mandan los clientes (cálculo)'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '13e52ea9817a8c6e553a3992dd32fbebc68d782b'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `CalculadoraPrecio` (1.3) solo conoce web y declarado; los aportes de los clientes no cambian el precio (FR31, FR32, AD-3).

**Approach:** Ampliar el Dominio: con ≥ 3 aportes en 6 meses de un concepto o variante, el precio de los clientes sustituye al de la web o al declarado, con origen «según N clientes». Puro, con pruebas EditMode; nunca se guarda. Leer los aportes de Firestore y refrescar ficha y mapa es la 4.10b; las pastillas de «otro precio», la 4.10c.

## Boundaries & Constraints

**Decisiones (01/12, usuario):** 1) historia partida en tres (4.10a cálculo, 4.10b leer en tiempo real, 4.10c pastillas); el concepto propio del pionero sigue en `deferred-work`; 2) con 1 o 2 aportes no cambian ni precio ni frescura; 3) rangos al céntimo.

**Always:**
- **Aporte en el Dominio** (`AportePrecio`, nuevo): `ConceptoId` (concepto o `concepto@variante`), fijo (`ImporteCent`) o tramo (`MinCent`, `MaxCent` null = abierto), `Creado` (UTC). Entra en `FuentesPrecio` como lista opcional (por defecto vacía; nada existente cambia).
- **Ventana:** `Creado` en los últimos 183 días respecto a «ahora» (`ParametrosNegocio.VentanaAportesDias`). **Umbral:** ≥ 3 en la ventana (`ParametrosNegocio.MinAportesClientes`).
- **Forma del resultado** = la de la fuente oficial (declaración o web); sin fuente oficial con valor, fija. Si los aportes son tramos → rango.
- **Estadísticos** (`Estadisticos`, Dominio, puro, céntimos enteros; percentiles con interpolación lineal «R-7», redondeo al céntimo, medio céntimo hacia arriba):
  - Fijo: mediana de `ImporteCent` (par: media de los dos centrales).
  - Desde: P15 de `ImporteCent`.
  - Rango con aportes fijos: P25–P75 de `ImporteCent`.
  - Tramos: P25 de `MinCent` y P75 de `MaxCent`; si más de la mitad de los tramos son abiertos (`MaxCent` null), rango abierto desde el P25 de `MinCent`; si no, los abiertos cuentan con su `MinCent` para el P75.
- **Origen:** `TipoOrigen.Clientes` con N (los de la ventana) y la fecha del más reciente. **Frescura:** el más reciente es la última confirmación (FR33).
- **Variantes:** cada variante con sus propios aportes; los del concepto no cuentan para la variante ni al revés.
- **Menos de 3:** manda web o declarado como hoy, con su frescura.
- `ReglaResumen` y la ficha lo heredan sin cambios (ya llaman a `Calcular`).

**Never:** guardar el precio calculado; medias ponderadas por reputación; leer Firestore o tocar la UI (4.10b).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 2 aportes | Web 40 € fijo; aportes 45, 50 | 40 € «Publicado en su web» | N/A |
| 3 aportes fijo | 45, 50, 60 | 50 € «Según 3 clientes» | N/A |
| 4 aportes fijo | 40, 45, 50, 60 | 47,50 € | N/A |
| Tramos | [10–20]×3, [20–30]×1 | 10–22,50 € | N/A |
| Tramo abierto | [30–50]×1, [50–∞)×3 | Rango abierto desde 45 € | N/A |
| Uno abierto | [20–30]×3, [50–∞)×1 | 20–35 € (el abierto cuenta 50 para el P75) | N/A |
| Desde | Web «desde»; 20, 25, 30, 40 | desde 22,25 € | N/A |
| Rango oficial | Declarado 10–30; aportes 12, 15, 20, 25 | 14,25–21,25 € | N/A |
| Sin oficial | Sin web ni declarado; 10, 12, 14 | 12 € fijo «Según 3 clientes» | N/A |
| Antiguos | 3 aportes de hace 7 meses + web | Manda la web | N/A |
| Variante | 3 aportes `concepto@con-bono` | Solo cambia esa variante | N/A |
| Frescura | Último aporte hace 10 días (hostelería) | «Al día» | N/A |
| 1–2 aportes recientes | Web antigua + 2 aportes de ayer | Frescura de la web | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Dominio/FuentesPrecio.cs` (l.10-23; comentario l.7 reserva el sitio) -- parámetro opcional `IReadOnlyList<AportePrecio> aportes`.
- Nuevos `Scripts/Dominio/AportePrecio.cs` y `Scripts/Dominio/Estadisticos.cs`.
- `Scripts/Dominio/CalculadoraPrecio.cs` (l.21-44 prioridades; hueco anotado en l.19; frescura l.51-71, fechas en UTC l.15) -- clientes por delante de declaración y web cuando llegan al umbral.
- `Scripts/Dominio/ValorPrecio.cs` (l.24-31 `Fijo/Desde/Rango(min, max?)`), `Origen.cs` (l.26 `DeClientes(n)`, añadir la fecha si hace falta), `TipoOrigen.cs` (l.13 `Clientes`), `PrecioMostrado.cs` (constructor interno), `ParametrosNegocio.cs`.
- `Scripts/UI/FilaConcepto.cs` (l.69, `TextoOrigen` l.132-140 ya tiene `Clientes`) -- solo comprobar; sin cambios previstos.
- Pruebas: `Tests/EditMode/PruebasPrecio.cs` (fechas fijas l.11-12, patrón l.16-29, frescura l.132-210, variantes con `Var(...)` l.220-300) y nuevo `PruebasEstadisticos.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `AportePrecio`, `Estadisticos` y sus pruebas.
- [x] `FuentesPrecio` + `CalculadoraPrecio` con ventana, umbral, forma, origen y frescura.
- [x] Pruebas de cada fila de la matriz, con valores exactos en céntimos.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila pasa y nada de precio, ficha, resumen ni marcadores se rompe.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPrecio|PruebasEstadisticos|PruebasFicha|PruebasMarcadores|PruebasLugares|PruebasFiltro"` -- expected: todo en verde.
