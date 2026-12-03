---
title: 'Historia 8.4: publicar ofertas'
type: 'feature'
created: '2026-12-03'
status: 'done'
baseline_commit: '7b7c496f8709dbc49e58af17980038c4ae7fa8e2'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-7-1-avisar-de-que-un-precio-esta-mal.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Los negocios no pueden anunciar ofertas, y el marcador no tiene la etiqueta "%" (FR46, FR3, UX-DR7, NFR-6).

**Approach:** El dueño verificado publica ofertas (texto, precio opcional, fecha de fin) en `lugares/<id>/ofertas`. El Dominio decide la vigencia (no caducada y < 3 avisos `oferta_caducada` posteriores). Bloque "Ofertas" en la ficha y etiqueta "%" en la esquina del marcador.

## Boundaries & Constraints

**Always:**
- **Oferta** `ofertas/{autoId}`: `{texto (5–120), precioCent? (> 0), fin (fecha, ≥ hoy, ≤ hoy + 90 días), creado}`. Reglas: dueño verificado; `precioCent` entero > 0 si existe (negativo o 0 rechazado: NFR-6); inmutable salvo borrar por el dueño.
- **Vigencia** (`ReglaOferta`, Dominio, pura): vigente si `ahora < fin` (fin del día local) y los avisos `oferta_caducada` con `conceptoId` = `oferta:<ofertaId>` creados después de la oferta son < 3 (cuenta de avisos, no peso; FR46 habla de 3 avisos).
- **Avisar caducada:** cada oferta en la ficha tiene "¿Ya no está vigente?", que crea un aviso de la 7.1 con `tipo: oferta_caducada` y `conceptoId: oferta:<id>` (peso como en la 7.1, aunque aquí se cuentan avisos).
- **Ficha:** bloque "Ofertas" bajo la fila de acciones: texto, precio ("Por 9,90 €") y "Hasta el 30/11".
- **Marcador:** etiqueta "%" de 18 dp, roja (`--color-danger`) con texto blanco y borde blanco de 2 dp, en la esquina superior **izquierda** (la derecha la ocupa el € amarillo; decisión del usuario 03/12, maqueta https://claude.ai/artifact/BCkbBFifFygtxcvRYYUubq) si hay alguna oferta vigente. TalkBack del marcador añade "con oferta".
- **Dueño:** publica y borra sus ofertas en una sección «Ofertas» dentro de la pantalla «Editar precios» de la 8.3 (lista con «Borrar» y «+ Nueva oferta»; decisión del usuario 03/12, opción B). La 8.5 podrá reutilizar la lista.

**Never:** sin ofertas de clientes, sin notificaciones de ofertas.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Publicar | "2x1 en cañas", sin precio, fin 30/11 | En la ficha y "%" en el marcador |
| Con precio | 9,90 € | "Por 9,90 €" |
| Precio negativo | -5 | Error junto al campo; regla denegada |
| Fin pasado | Fin ayer | Error |
| Caduca | `ahora` > fin | Desaparece de ficha y marcador |
| 3 avisos | 3 `oferta_caducada` | Desaparece |
| 2 avisos | 2 | Sigue |
| Avisar | "¿Ya no está vigente?" | Aviso creado; toast |
| Otro negocio | Publicar en local ajeno | Denegado |

</frozen-after-approval>

## Code Map

- `Dominio/TipoAviso.cs` -- `OfertaCaducada` ya existe; `ReglaRevision` ya lo ignora. No tocar.
- `Dominio/ResumenLugar.cs`, `ReglaResumen.cs` -- sin oferta hoy; la oferta NO va aquí (el resumen es de precio): `Lugar` recibe `Ofertas` aparte (como `ConAportes`/`ConDeclaraciones`, nada se guarda, AD-3).
- `Aplicacion/IDeclaraciones.cs`, `ServicioDeclaraciones.cs`, `Adaptadores/Firebase/DeclaracionesFirestore.cs` -- modelo a copiar para `IOfertas`/`ServicioOfertas`/`OfertasFirestore` (escucha por lugar, reintento, `Cambiado`, `Guardar/Borrar`); cableado en `Arranque.cs` ~l.346 con `cuentas.Almacen` (y `ServicioAportesLugares` decide qué lugares se escuchan).
- `Aplicacion/ServicioAvisos.cs` (`Avisar(lugarId, conceptoId, tipo)`) -- se reutiliza para «¿Ya no está vigente?».
- `firebase/firestore.rules` ~l.371 (`avisoValido`: `conceptoId` solo `[a-z0-9-]{1,60}`) y ~l.484-540 (`duenoVerificado`, `declaraciones`) -- regla nueva `lugares/{id}/ofertas/{ofertaId}` + `firebase/pruebas/ofertas.test.js`.
- `UI/EditorPrecios.cs`/`EditorConcepto.cs`/`PantallaMapaPrecios.cs` (donde va la sección «Ofertas»; `AbrirEditorPrecios(lugarId)`), `UI/FichaLugar.cs` (`RefrescarPrecios`, bloque de ofertas), `MarcadorLugar.cs` (`CambiarResumen`, `Anuncio`, `TextoAnuncio`), `AccesibilidadPantalla.cs`, `Textos`/`ClavesTexto` + `Textos_es-ES.asset`.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/Oferta.cs`, `ReglaOferta.cs` -- oferta, validación (texto 5–120, precio entero > 0, fin del día local ≥ hoy y ≤ hoy+90) y `Vigentes(ofertas, avisos, ahora)`: `ahora < fin` y < 3 avisos `oferta_caducada` con `conceptoId` = `oferta-<id>` posteriores a la oferta.
- [x] `Aplicacion/IOfertas.cs`, `ServicioOfertas.cs`, `Adaptadores/Firebase/OfertasFirestore.cs` -- leer en tiempo real, publicar y borrar; `Arranque.cs` lo crea.
- [x] `ServicioOfertas` + `ServicioAportesLugares`/avisos -- las ofertas vigentes de ficha y marcadores visibles (lee los avisos con `IAvisosPublicos`).
- [x] `firebase/firestore.rules`, `pruebas/ofertas.test.js` -- crear solo dueño verificado, inmutable, borrar solo dueño.
- [x] `UI/BloqueOfertas.cs` (ficha), `SeccionOfertasEditor.cs` (en `EditorPrecios`), `FichaLugar.cs`, `MarcadorLugar.cs`, `AccesibilidadPantalla.cs`, textos `oferta.*` -- bloque, «%», formulario y «¿Ya no está vigente?» (el «%» rojo arriba a la izquierda) (cuenta de cliente, toast).
- [x] `Tests/EditMode/PruebasOfertas.cs`, `CapturaPruebasOferta.cs` -- cada fila de la matriz; captura `oferta`.

**Acceptance Criteria:**
- Dada la suite filtrada `PruebasOfertas|PruebasDeclaraciones|PruebasAvisos|PruebasMarcadores|PruebasFicha|PruebasArranque` y `npm test`, cuando se ejecutan, entonces pasan todas las filas de la matriz.
- Dada la captura de PC `-solo Oferta`, cuando se abre, entonces el marcador tiene el «%» y la ficha el bloque de ofertas, en claro y oscuro y al 200 %.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| Hallazgo | Veredicto | Ruta y evidencia |
|---|---|---|
| Tope de 3 saltado si el lugar no está `Cargada` (Blind, Edge) | medium | patch: `Vigentes` da 0 sin lectura |
| Caducidad por reloj sin repintar (los tres) | medium | patch: `Cambiado` solo salta con datos o avisos |
| Fallo de lectura de avisos devuelve las ofertas quitadas (Blind, Edge) | medium | patch: se reinicia a «sin avisos» |
| `creado` nulo en una oferta en cola (Blind, Edge) | medium | patch: se ignora y esquiva el tope |
| `Arranque` sin prueba de cableado (Verification) | medium | patch |
| Falta prueba de 2.º aviso del día y límites 91 días/precio (Blind, Edge) | low | patch: añadir casos de reglas |
| Tres días de un solo usuario quitan la oferta (Blind, Edge) | medium | defer: los avisos públicos son anónimos (7.1), sin uid no se distingue; aceptado por diseño |
| Ofertas huérfanas al borrar cuenta o alta (Verification, Edge) | low | defer: igual que las declaraciones de la 8.3 |
| «%» en marcadores creados después (Blind, Edge) | maybe-false | defer: los marcadores persisten y `AlCambiarAportes` los repinta; solo afectaría a altas nuevas |
| Hora de cambio horario en el día 90 (Edge) | low | rechazado: caso rarísimo, solo error genérico del servidor |
| `DateTimeKind.Unspecified` (Edge) | false | `AportesPublicosAlmacen` usa la misma conversión; el valor llega en UTC |
| Editor no se repinta en el formulario, selector de día tras medianoche, formato de fecha sin año, textos con 3/90/5/120 fijos, rutina de captura frágil, lectura doble de avisos, historial sin límite (Blind, Edge) | low | rechazado: poco probable y el arreglo añade complejidad |
| Spec distinto del código (`oferta:` vs `oferta-`, 91 días, ficheros de la tabla) (Edge) | false | recogido en Design Notes; no se edita el spec |
| Captura sin «%» ni editor al 200 % (Edge) | maybe-false | se comprueba al hacer la captura `-solo Oferta` |

## Design Notes

Decisiones de Claude (sin impacto visible): la oferta se guarda con `fin` como marca de tiempo del final del día local (el móvil la calcula) y las reglas comprueban `fin > ahora` y `fin ≤ ahora + 91 días`; id de 20 caracteres `[a-z0-9]` y el aviso usa `conceptoId: oferta-<id>` porque las reglas de avisos (7.1) no admiten «:» ni mayúsculas, así no cambian; la app limita a 3 ofertas vigentes por local (las reglas no cuentan); un cliente solo puede avisar una vez al día de cada oferta (ya lo impone la copia privada del aviso).

## Verification

**Commands:**
- `-runTests -testFilter "PruebasOfertas|PruebasDeclaraciones|PruebasAvisos|PruebasMarcadores|PruebasFicha|PruebasArranque"` -- expected: todo en verde
- `cd firebase/pruebas && npm test` -- expected: todo en verde
- `PriceMap.exe -captura <carpeta> -solo Oferta` -- expected: `oferta*.png` sin solapes
