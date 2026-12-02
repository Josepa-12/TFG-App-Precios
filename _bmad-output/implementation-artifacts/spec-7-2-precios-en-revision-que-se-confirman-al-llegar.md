---
title: 'Historia 7.2: precios en revisión que se confirman al llegar'
type: 'feature'
created: '2026-11-18'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 7'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-7-1-avisar-de-que-un-precio-esta-mal.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Los avisos no tienen efecto visible y nadie confirma el precio dudoso (FR35, AD-3).

**Approach:** El Dominio calcula "en revisión" al leer (avisos del concepto posteriores al último aporte con peso ≥ 3). La ficha muestra "En revisión" con explicación. La pregunta de llegada pide confirmar ese concepto primero. Confirmar o aportar otro cierra la revisión (el aporte nuevo deja los avisos anteriores fuera del cálculo).

## Boundaries & Constraints

**Always:**
- **Regla** (`ReglaRevision`, Dominio, pura): por concepto (o variante), `suma(peso de avisos con creado > fecha del último aporte del concepto)` ≥ 3 (`ParametrosNegocio`) → en revisión. Avisos `*` (cerrado) cuentan para todos los conceptos del lugar; `oferta_caducada` no cuenta aquí. Sin aportes, cuentan todos los avisos de los últimos 6 meses.
- **Nunca se guarda** (AD-3): avisos leídos con listeners como los aportes (4.9) y pasados al Dominio.
- **Ficha:** etiqueta "En revisión" (color de aviso + icono + texto, no solo color) junto al precio; al tocarla: "Varios clientes dicen que este precio ha cambiado. Si vas, confírmalo y ganarás monedas." Si es por "cerrado", la cabecera muestra "Puede que haya cerrado".
- **Pregunta de llegada** (`FlujoPregunta`): si algún concepto está en revisión, `QueUsaste` lo propone el primero con la etiqueta "En revisión" y `TeCosto` dice "¿Sigue costando X €?". Confirmar = aporte con el mismo valor (cierra la revisión); otro precio = aporte nuevo.
- **Cálculo** con pruebas EditMode (AD-14).
- El marcador del mapa no cambia (no está en DESIGN).

**Never:** sin ocultar el precio en revisión (se sigue mostrando, con la etiqueta).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| 2 avisos ×1 | Tras el último aporte | No en revisión |
| 3 avisos ×1 | Tras el último aporte | En revisión |
| 2 avisos ×1,5 | Fiables | En revisión (3) |
| Avisos viejos | 3 avisos antes del último aporte | No en revisión |
| Cerrado | 2 avisos `*` de Expertas (4) | Todos los conceptos en revisión; "Puede que haya cerrado" |
| Pregunta | Concepto en revisión | Primero en QueUsaste; "¿Sigue costando 40 €?" |
| Confirmar | Sí | Aporte nuevo; ya no en revisión |
| Sin aportes | 3 avisos en 6 meses | En revisión |
| Oferta caducada | 3 avisos `oferta_caducada` | No afecta a los precios |

</frozen-after-approval>

## Code Map

- Nuevos: `Dominio/ReglaRevision.cs`.
- `Dominio/CalculadoraPrecio.cs` / `PrecioMostrado.cs` (`EnRevision`, `PosibleCierre`), `FuentesPrecio.cs` (avisos).
- `Aplicacion/IRepositorioAportes.cs` (o nuevo `IRepositorioAvisos`) con listeners; `ServicioLugares.cs`.
- `Dominio/FlujoPregunta.cs`; `UI/FichaLugar.cs`, `UI/HojaPregunta.cs`.
- Tests: `PruebasRevision.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `ReglaRevision` y pruebas de la matriz.
- [x] Avisos como fuente y listeners.
- [x] Etiqueta en la ficha y explicación.
- [x] Orden y texto en la pregunta.
- [x] Captura "revision".

**Acceptance Criteria:**
- Dada la suite EditMode, cuando se ejecuta, entonces cada fila de la matriz pasa.

## Spec Change Log

- **Decididas por el usuario (02/12/2026):** etiqueta según la opción A de `docs/diseno/revision/maqueta.html`: chip «En revisión» (icono + texto + color de aviso) en el sitio de la línea de frescura; al tocarlo se despliega bajo la fila «Varios clientes dicen que este precio ha cambiado. Si vas, confírmalo y ganarás monedas.»; con cierre, «Puede que haya cerrado» bajo el nombre y todos los conceptos en revisión. Pregunta de llegada: el concepto en revisión primero y marcado en «Qué usaste»; en el paso del precio, «¿Sigue costando X €?» con «Sí, X €» (aporte `confirmacion` con el mismo valor) y «Otro precio».
- **Decididas por Claude, aceptadas por el usuario (02/12):** (1) los avisos se escuchan solo para el lugar de la ficha abierta y el de la pregunta (no para los 30 marcadores; el marcador no cambia). (2) Los avisos `*` (cerrado) se comparan con el último aporte de cualquier concepto del lugar; los de un concepto, con el último aporte de ese concepto (id exacto; los avisos de cierre no suman a los del concepto). (3) «¿Sigue costando X €?» solo con precio fijo; con «desde», rango o tramo se ve la etiqueta y el orden, pero el paso del precio es el normal. (4) La regla se calcula al leer (`ReglaRevision`, `ParametrosNegocio.RevisionPuntos` 3 y `RevisionMeses` 6), nunca se guarda; fechas en UTC y recortadas a «ahora» como en la 4.10; `oferta_caducada` no cuenta; `no_se_ofrece` cuenta como `precio_cambiado`; un aporte posterior (confirmación u otro precio) deja fuera los avisos anteriores, así que la etiqueta desaparece sola al llegar el aporte publicado.
- **Decididas durante la implementación (Claude, aceptadas por el usuario (02/12)):** (5) la ventana de 6 meses vale también con aportes (no solo sin ellos), para que un aviso muy viejo no cuente tras un aporte antiquísimo. (6) La revisión de la pregunta se lee al decir «Sí» (los avisos del lugar tardan en llegar tras abrirla) y se queda fija mientras se contesta. (7) «Puede que haya cerrado» va en una fila de ancho completo entre la cabecera y las acciones (no dentro de la columna del nombre, que al 200 % es estrecha). (8) Solo hay revisión por concepto en la ficha (la hoja «Avisar» solo avisa de conceptos, no de variantes); la regla ya admite ids de variante.
- **Hallazgo previo a la 7.2:** con la bandera de la 7.1, la cabecera de la ficha al 200 % y 360 dp deja el área de precios sin alto (en `favoritos-200` de antes de la 7.1 aún cabía). La 7.2 añade una línea más con el aviso de cierre. No se ha tocado.

## Review Triage Log

Pendiente de revisión.

## Verification

**Commands:**
- Pruebas EditMode por lotes: `-testFilter "PruebasRevision|PruebasAvisos|PruebasAportes|PruebasFicha|PruebasFichaEnPanel|PruebasPreguntasEnPanel|PruebasPrecio|PruebasArranque|PruebasCuentas|PruebasCapas|PruebasTextos|PruebasContraste"` (1103 con `PruebasFlujoPregunta`/`PruebasMarcadores`; pasan, tras actualizar `PruebasFicha.LaFilaDeAccionesVaVaciaBajoLaCabecera` por la fila nueva).
- Captura de PC: `PriceMap.exe -captura <carpeta> -solo Revision` (`revision(-oscuro)`, `revision-cierre`, `revision-200`, `revision-pregunta(-200)`, `revision-confirmar`; datos inventados solo en la captura).
