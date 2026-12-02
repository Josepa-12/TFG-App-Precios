---
title: 'Historia 5.4: mi reputación'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: '1a3ad9f968171239415fd60321b4c5c1203fdc96'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-5-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Todos los clientes pesan igual; la épica 7 necesita la reputación para pesar los avisos (FR52, FR34).

**Approach:** `ReglaReputacion` (Dominio) saca Nueva (< 5 aportes), Fiable (5–19) o Experta (≥ 20) de un contador `aportes` en `usuarios/<uid>`, que sube +1 en el mismo lote que cada aporte. El perfil la muestra junto al nivel y la recompensa avisa al subir.

## Boundaries & Constraints

**Always:**
- **Umbrales y pesos** (Fiable 5, Experta 20; ×1, ×1,5, ×2) solo en `ParametrosNegocio`.
- **Solo cuentan los aportes de precio** (cualquier tipo: confirmar, otro precio, tramo, pionero); las valoraciones no.
- **Contador `aportes`:** `Increment(1)` en el lote del aporte (`AportesFirestore.Crear`), lo lee `ServicioProgreso` junto a monedas y XP. La reputación no se guarda aparte: sale del contador, en la app y en las reglas de la 7.x (así no se falsea ni se descuadra con lotes en cola).
- **Reglas:** `aportes` solo sube +1, y solo si el mismo lote crea una copia privada de aporte nueva (como `recompensaValida`); nunca baja; un lote de valoración no lo toca. Prueba de emulador por cada caso.
- **Perfil (cliente):** junto al nivel, etiqueta con la reputación (icono dibujado + texto); al tocar, qué pesa y cuánto falta para la siguiente. Experta: sin «te faltan».
- **Recompensa:** si el aporte cruza un umbral, «¡Ahora eres Fiable!» (o Experta) en la pantalla de recompensa; TalkBack lo anuncia.
- **Aportes anteriores:** no cuentan; el contador nace en 0 (decisión del usuario, 02/12).
- Negocio o sin cuenta: sin reputación.

**Never:** bajar de reputación; guardar un campo `reputacion` aparte; pesar avisos (7.x); maqueta sin visto bueno antes de la pantalla.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Nueva | 4 aportes | Nueva |
| Fiable | Quinto aporte | Fiable; «¡Ahora eres Fiable!» |
| Experta | Aporte 20 | Experta |
| Perfil | Fiable con 12 | «Fiable · te faltan 8 para Experta» |
| Solo valoración | Valoración sin aporte nuevo | Contador igual |
| Contador falso | `aportes: Increment(5)` o bajar | Denegado |
| Sin copia nueva | `aportes +1` sin aporte en el lote | Denegado |

</frozen-after-approval>

## Code Map

- Nuevos: `Dominio/Reputacion.cs` (enum + pesos), `Dominio/ReglaReputacion.cs` (`De(aportes)`, `Faltan`), `UI/EtiquetaReputacion.cs`.
- `Aplicacion/ServicioProgreso.cs` (lee `aportes`; `Aportes`, `Reputacion`; `Cambiado`), `Dominio/ParametrosNegocio.cs`.
- `Adaptadores/Firebase/AportesFirestore.cs` (`AnadirRecompensa`: `aportes` +1 solo en `Crear`).
- `UI/PantallaPerfil.cs` + `PantallaMapaPerfil.cs` (junto a `NivelTexto`/`HuecoProgreso`), `UI/PantallaRecompensa.cs`, `PantallaMapaPreguntas.cs` (`MostrarRecompensa`), `ClavesTexto`/`Textos` (`reputacion.*`).
- `firebase/firestore.rules` (`recompensaValida`, `usuarios/{uid}`) y `firebase/pruebas/` (`recompensas.test.js`).
- Pruebas: `PruebasReputacion.cs`; `CapturaPruebas.cs` (grupo `Reputacion`).

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/ReglaReputacion.cs`, `ParametrosNegocio.cs` -- umbrales, pesos y faltan -- una sola fuente (AD-14)
- [x] `AportesFirestore.cs`, `firestore.rules`, `recompensas.test.js` -- contador +1 con copia nueva -- no se falsea
- [x] `ServicioProgreso.cs` -- `Aportes` y `Reputacion` -- el perfil y la recompensa los leen
- [x] Maqueta (Artifact) de la etiqueta del perfil y del aviso; con su visto bueno, `PantallaPerfil`/`PantallaRecompensa` -- se ve y se anuncia
- [x] `PruebasReputacion.cs`, captura `Reputacion` (claro/oscuro, 200 %) -- cada fila de la matriz

**Acceptance Criteria:**
- Dada la suite filtrada de la épica 5 y las reglas (`npm test`), cuando se ejecutan, entonces cada fila de la matriz pasa.
- Dada una cuenta con «reducir animaciones», cuando sube de reputación, entonces el aviso aparece sin animación.

## Implementation Notes

- Primera pasada (02/12): solo lógica y reglas (tareas 1 a 3, sin ninguna UI ni textos). Las tareas de pantalla y captura esperan a la maqueta con el visto bueno del usuario.
- Maqueta aprobada por el usuario (02/12, opción A): https://claude.ai/artifact/FGrbhuVLHwJimXU4iS89rK. Perfil: píldora de 48 dp bajo la barra de nivel (escudo + reputación + «N aportes · faltan M para la siguiente»; Experta sin «faltan»). Al tocarla, hoja con «Eres X», peso de los avisos, barra «N de 20» y los tres escalones (Nueva ×1, Fiable ×1,5 con 5, Experta ×2 con 20). Recompensa: tarjeta «¡Ahora eres Fiable!» + «Tus avisos cuentan ×1,5» entre la XP y los botones, solo si el aporte cruza un umbral. Escudo relleno con marca = Fiable/Experta; vacío = Nueva. Sin animación con «reducir animaciones».

## Spec Change Log

## Review Triage Log

| # | Hallazgo (capa) | Veredicto | Evidencia / ruta |
|---|----------------|-----------|------------------|
| 1 | El ascenso de la recompensa no se prueba por el flujo real; las pruebas inyectan `aportesAntes` (gap, edge, blind) | medium | `PruebasReputacionEnPanel` llama a `MostrarRecompensa` por reflexión; nada recorre pregunta → `Confirmar` → recompensa. patch: prueba de extremo a extremo (aportes 4 → Fiable, 3 → sin tarjeta) |
| 2 | `desdeReputacion` queda a true si el perfil se cierra con la hoja abierta (edge) | low | `PantallaMapaPerfil.cs:130`, solo se limpia al volver al perfil; en un perfil nuevo robaría el primer foco. patch de una línea |
| 3 | La tarjeta de ascenso no tiene captura al 200 % (blind) | low | solo hay `reputacion-200` y `reputacion-hoja-200`; la tarjeta es nueva y sin `flex-wrap`. patch: añadirla a la captura |
| 4 | Se puede inflar `aportes` creando visitas con `lugarId` inventado y aportando a cada una (Opus) | high | reglas 4.1: la visita solo exige forma válida y los lugares no están en Firestore (`exists` no sirve); ya valía para monedas y XP (4.11). Anterior a esta historia: defer; solo lo cierra un servidor que verifique la visita |
| 5 | Aporte sin recompensa que cruza umbral no avisa (gap, edge, blind) | false | `ReglaRecompensa` siempre da > 0 a un aporte de precio; la rama sin recompensa de `AportesFirestore` es defensiva |
| 6 | `+1` fijo en `Asciende(antes, antes + 1)` si la recompensa viniera de una valoración (blind, gap, edge) | false | `FlujoPregunta.Valorar()` solo ocurre tras un aporte de precio del mismo flujo; no hay recompensa sin aporte |
| 7 | `aportesAntes` erróneo o perfil «Nueva · 0» antes de leer el servidor (edge, blind) | false / low | `ActualizarXpAntes` sigue al progreso hasta enviar; en el perfil es igual que el nivel y las monedas (0 hasta la primera foto) |
| 8 | Aviso de ascenso con envío pendiente (blind) | low | la nota «Se sumará al enviarse» ya va debajo de la tarjeta; rechazada: arreglo con más lógica |
| 9 | Recuento negativo sin recortar en la hoja (edge, blind) | false | `ServicioProgreso.Numero` ya hace `Math.Max(0, …)`; no llega un negativo |
| 10 | TalkBack no refresca la hoja abierta (blind) | false | los textos se leen con lambda; los aportes solo cambian con la pregunta, que es exclusiva |
| 11 | Separadores « · ×» fuera de Localization (blind) | low | puntuación en `PantallaPerfil.cs:572` y `EtiquetaReputacion.cs:93`; rechazada: clave nueva y regenerar los assets por un punto medio |
| 12 | Umbrales copiados a las reglas de la 7.x sin enlace (blind) | false | no hay consumidor aún; la 7.x los leerá de `ParametrosNegocio` |
| 13 | Prueba de reglas por texto frágil; guardia `UnSoloCamino` relajada (blind) | low | el emulador ya prueba el comportamiento; la guardia sigue prohibiendo `/aportes/` en `ServicioProgreso` |
| 14 | Las reglas no exigen el +1 (blind) | false | un cliente que lo omite solo se perjudica a sí mismo; no hay versiones antiguas |
| 15 | Reutilizar `recompensaId`, lote sin documento de usuario, `Escrituras` de pruebas (edge, gap) | false | `copiaNueva` exige que no exista; todo cliente tiene `usuarios/<uid>` con tipo; la suite filtrada (750/750) ya cuenta las escrituras |
| 16 | Prueba de `PruebasPerfil` más floja; nombres de `[TestCase]` engañosos (blind) | low | rechazada: cosmético |

## Verification

**Commands:**
- `-testFilter "PruebasReputacion|PruebasTienda|PruebasRecompensa|PruebasCuentas|PruebasAportes|PruebasArranque"` -- expected: todas en verde
- `cd firebase/pruebas && npm test` -- expected: todas en verde (se tocan las reglas)
