---
title: 'Historia 4.10, parte 2: leer los aportes en tiempo real'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '35e0ff87654579e4474d651ba28ed22199089b70'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La 4.10a calcula el precio de los clientes, pero nada lee `lugares/<id>/aportes`: la ficha y el mapa siguen con los datos empaquetados y nadie ve los aportes de los demás (FR36, «lo ven todos» de la 4.9).

**Approach:** Escuchar en tiempo real los aportes públicos de la ficha abierta y de los lugares visibles (máximo 30), tenerlos solo en memoria y rehacer el `Lugar` con ellos al leer; la ficha y los marcadores se refrescan solos. Nada se guarda (AD-3).

## Boundaries & Constraints

**Decisiones (01/12, usuario):** 1) tramos de hostelería: fila nueva «Gasto por persona» al principio de la ficha (con ≥ 3 tramos) y cuentan para el marcador; 2) conceptos sugeridos (pionero) con ≥ 3 aportes: fila nueva con nombre y unidad del catálogo, también en el marcador; 3) spec entero (~1.900 tokens).

**Always:**
- **Escucha** (`IAportesPublicos`, Aplicación; adaptador sobre `IAlmacen.EscucharColeccion`): convierte cada documento público en `AportePrecio` (fijo: `importeCent`; tramo: `minCent`/`maxCent`; `creado`); documentos ilegibles se ignoran. Sin usuario ni sesión: la lectura es pública.
- **Qué se escucha** (`ServicioAportesLugares`, Aplicación): la ficha abierta siempre; después los lugares visibles más cercanos al centro de la pantalla hasta 30 en total. Al salir de la lista se deja de escuchar y se olvidan sus aportes. La lista se recalcula como mucho una vez por segundo.
- **Mezcla** (`ConAportes(Lugar)`): cada concepto y cada variante recibe los aportes con su id exacto (`AportePrecio.De`). Con ≥ 3 aportes válidos en la ventana: `gasto-persona` en hostelería → concepto nuevo «Gasto por persona» (unidad «por persona») al principio; un id del catálogo de sugeridos que el lugar no tiene → concepto nuevo al final con nombre y unidad del catálogo. Los demás ids desconocidos se ignoran.
- **Refresco:** al cambiar los aportes de un lugar, si su ficha está abierta se repinta con los datos nuevos sin cerrarse ni perder el desplazamiento; su marcador recalcula el resumen («desde»).
- **Nunca se guarda:** el adaptador solo lee (prueba de que no escribe nada en `lugares`).
- Sin conexión: lo que haya en la copia de Firestore; un fallo de una escucha no rompe nada (se ve lo empaquetado).

**Never:** pastillas de «otro precio» (4.10c); escribir precios; leer aportes de lugares no visibles; cambiar reglas de Firebase; concepto propio del pionero (`deferred-work`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ficha abierta | Llegan 3 aportes del concepto | La fila pasa a «Según 3 clientes» sin cerrar la ficha | N/A |
| Otro usuario | Aporte nuevo en un lugar con la ficha abierta | Se ve al llegar la foto de Firestore | N/A |
| Hostelería | 4 tramos en un bar | Fila «Gasto por persona» primera, rango y «Según 4 clientes» | N/A |
| Sugerido | 3 aportes de `corte-de-pelo` en una barbería sin conceptos | Fila «Corte de pelo · por servicio» | N/A |
| Id desconocido | Aportes de un id que no es concepto, variante, tramo ni sugerido | Ignorados | N/A |
| Marcador | 3 aportes más baratos que la carta | El «desde» del marcador baja | N/A |
| Más de 30 visibles | 40 lugares a la vista | 30 escuchas (ficha + los más cercanos al centro) | N/A |
| Sale de la vista | Un lugar deja de verse | Escucha parada y sus aportes olvidados | N/A |
| Fallo | La escucha falla | Precio empaquetado, sin error en pantalla | N/A |
| Nunca se guarda | Cualquier caso | Ninguna escritura en `lugares` | N/A |

</frozen-after-approval>

## Code Map

- Nuevos `Scripts/Aplicacion/IAportesPublicos.cs` y `Scripts/Aplicacion/ServicioAportesLugares.cs`; adaptador en `Scripts/Adaptadores/Firebase/` (reutilizar la lectura de campos de `AportesFirestore.Copia`/`Entero`, l.~39-72; ruta `lugares/<id>/aportes`).
- `Scripts/Dominio/AportePrecio.cs` (`Fijo`, `Tramo`, `De(lista, id)`), `FuentesPrecio.cs` (aportes opcionales), `Lugar.cs`/`Concepto.cs` (inmutables: rehacer con listas nuevas, l.39 y l.32), `ConceptoSugerido` y `ICatalogoConceptos` (4.7a) para nombre y unidad.
- `Scripts/Aplicacion/ServicioLugares.cs` (l.223-249 `Buscar`, `Resumen`) -- que el resumen use el `Lugar` con aportes.
- `Scripts/UI/PantallaMapa.cs` -- ficha abierta `AbrirFicha` (l.1828-1831), `ficha.Lugar`/`Abierta`; marcadores visibles: `capa.Marcadores.Where(m => m.Visible)` y `capa.Fijado` (`CapaMarcadores.cs` l.92-135, l.158), actualizado cada fotograma (l.3875); resumen de marcadores `ConResumen` (l.286, 3551-3555).
- `Scripts/UI/FichaLugar.cs` (`Abrir` l.200-236 rehace todo: conservar el desplazamiento) y `Scripts/UI/MarcadorLugar.cs` (l.41-46, resumen fijo en el constructor: permitir cambiarlo).
- `Scripts/Arranque/Arranque.cs` -- crear el servicio con el almacén de la cuenta (`AlmacenFirestore` o `AlmacenEnMemoria`) y el catálogo de sugeridos.
- Textos «Gasto por persona» y «por persona» con clave (`ClavesTexto`, `PrepararInterfaz.TextosEs`, Localization, `Todas`).
- Pruebas: servicio y mezcla con `AlmacenEnMemoria`; ficha («Según N clientes» y su anuncio de TalkBack, pendiente de la 4.10a) en `PruebasFicha`; marcadores en `PruebasMarcadores`.

## Tasks & Acceptance

**Execution:**
- [x] Puerto, adaptador y `ServicioAportesLugares` (escuchas, límite de 30, mezcla).
- [x] Filas nuevas (gasto por persona, sugeridos) y textos.
- [x] Refresco de la ficha abierta y del resumen de los marcadores.
- [x] Pruebas -- una por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila pasa y nada de ficha, marcadores, precios ni aportes se rompe.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPrecio|PruebasFicha|PruebasMarcadores|PruebasLugares|PruebasAportes|PruebasArranque|PruebasTextos|PruebasPantallaMapa"` -- expected: todo en verde.
