---
title: 'Historia 7.1: avisar de que un precio está mal'
type: 'feature'
created: '2026-11-18'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 7'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-5-4-mi-reputacion.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Si un precio está mal, nadie puede avisar (FR34, FR10).

**Approach:** En la ficha, "¿Algún precio está mal?" (fila de acciones o al pie de los conceptos) abre una hoja: concepto (o "todo el negocio") y motivo: "El precio ha cambiado", "Ya no se ofrece este servicio" o "El negocio ha cerrado". Aviso anónimo en `lugares/<id>/avisos` con peso por reputación, validado en reglas contra `usuarios/<uid>.reputacion`.

## Boundaries & Constraints

**Always:**
- **Aviso** (AD-17): exactamente `lugarId`, `conceptoId` (o `*` para "el negocio ha cerrado"), `tipo` ('precio_cambiado'|'no_se_ofrece'|'cerrado'|'oferta_caducada' para la 8.4), `peso` (1|1.5|2), `creado` (= `request.time`). Sin autor.
- **Peso** (`ReglaPeso`, Dominio): Nueva 1, Fiable 1,5, Experta 2 (`ParametrosNegocio`).
- **Reglas:**
  - Solo clientes (`esCliente()`).
  - `peso` coincide con `get(usuarios/uid).reputacion`.
  - Un aviso por usuario, concepto y día: copia privada `usuarios/<uid>/avisos/<lugarId>_<conceptoId>_<AAAAMMDD>` en el mismo lote (`getAfter`), que no puede existir antes. Mismo `avisoId` en público y privado (patrón de la 4.1).
  - Inmutable (AD-4).
- **Sin cuenta:** `ExigirCuenta` (3.3). **Negocio:** no ve la acción.
- **Confirmación:** toast "Gracias, lo revisaremos con otros avisos" y anuncio.
- **Sin conexión:** cola de Firestore.
- TalkBack: hoja modal con foco al título; opciones como botones de radio.

**Never:** sin texto libre en el aviso, sin estado "en revisión" (7.2).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Avisar | Fiable, "Sesión" → precio cambiado | Aviso con `peso: 1.5` |
| Cerrado | "El negocio ha cerrado" | `conceptoId: *` |
| Sin cuenta | Toque | Hoja de cuenta y vuelta a la acción |
| Negocio | Cuenta de negocio | Sin acción |
| Segundo aviso | Mismo concepto el mismo día | Mensaje "Ya avisaste hoy de este precio" |
| Regla peso falso | Nueva con `peso: 2` | Denegado |
| Regla autor | Campo `uid` | Denegado |
| Regla modificar | Update | Denegado |

</frozen-after-approval>

## Code Map

- Nuevos: `Dominio/Aviso.cs`, `Dominio/TipoAviso.cs`, `Dominio/ReglaPeso.cs`, `Aplicacion/IAvisos.cs`, `Aplicacion/ServicioAvisos.cs`, `Adaptadores/Firebase/AvisosFirestore.cs`, `UI/HojaAvisar.cs`.
- `UI/FichaLugar.cs` / `FilaAcciones.cs`.
- `firebase/firestore.rules` y pruebas. Tests: `PruebasAvisos.cs`.

## Tasks & Acceptance

**Execution:**
- [x] Modelo y peso con pruebas.
- [x] Puerto, servicio y adaptador con lote.
- [x] Reglas y pruebas.
- [x] Hoja de avisar en la ficha; captura "avisar".

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

- 02/12 (usuario, preguntas abiertas): (1) Sin campo `reputacion` (la 5.4 no lo guarda): las reglas deducen el peso de `usuarios/<uid>.aportes` con los umbrales de `ReglaReputacion` (Nueva <5 → 1, Fiable 5–19 → 1,5, Experta ≥20 → 2); una prueba vigila que Dominio y reglas coincidan. (2) El inflado del contador `aportes` con visitas inventadas se acepta como límite del TFG (sin servidor que verifique la visita); se documenta en la memoria. (3) La historia va entera, sin partir (decisión del usuario, 02/12): lógica, reglas y pantalla, con maqueta antes de la pantalla (sitio del «¿Algún precio está mal?»).

- 02/12 (fase 1; las decisiones son del subagente, aceptadas por el usuario (02/12)): la 7.1 NO se parte (esto sí, del usuario); lo hecho (lógica, servicio, adaptador, reglas y pruebas) es la primera fase y falta la pantalla. Decisiones de la fase 1: id público = 20 alfanuméricos al azar y copia privada `<lugar>_<concepto>_<AAAAMMDD>` con `avisoId` (un id único por aviso no podía ser el de la copia, que se repite entre usuarios); día UTC exacto (sin margen de ayer); `ServicioAvisos` saca el peso de `ServicioProgreso.Aportes`; las copias privadas de avisos no se añaden a `DocumentosDe` (igual que las de aportes y valoraciones, en `deferred-work`).

- 02/12 (pantalla; opción B elegida por el usuario): icono de bandera en la cabecera de la ficha (a la izquierda del corazón y de la X; solo lugares, no con cuenta de negocio; sin cuenta pide cuenta). Hoja «¿Qué está mal?» modal en su hueco `hueco-avisar` (debajo del toast, que sale delante). Decisiones de la pantalla, a tu visto bueno: (1) como `Aviso` exige «*» solo con «cerrado», con conceptos el primero queda elegido al abrir; «cerrado» pasa a «Todo el negocio» y desactiva los conceptos; elegir «Todo el negocio» quita un motivo de precio; marcar un motivo de precio estando en «Todo el negocio» pasa al primer concepto; un lugar sin conceptos solo admite «cerrado». (2) Subtítulo «Tu aviso es anónimo» (el de la maqueta). (3) Textos con prefijo `avisar.` porque `aviso.` ya era del aviso de privacidad. (4) Un fallo deja la hoja abierta para repetir; «Gracias» y «Ya avisaste hoy» la cierran. (5) Los radios usan rol Button con estado seleccionado (Unity no tiene rol de radio). Abierto: los ids de concepto de `lugares.json` llevan «/» (p. ej. `fisioterapia/sesion-de-fisioterapia`) y `Aviso` (y `Aporte`) solo admiten `[a-z0-9-]`: un aviso (o aporte) sobre esos conceptos da `NoValido` y sale el error genérico.

## Review Triage Log

## Verification

**Commands:**
- Pruebas EditMode por lotes; `npm test` de reglas; captura de PC "avisar".
