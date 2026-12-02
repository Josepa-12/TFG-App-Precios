---
title: 'Historia 4.11, parte 2: pantalla de recompensa'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: 'eda0dae30cb02009841a8c0ad375b5bbc52681c8'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Tras aportar solo sale un toast de «Gracias»; las monedas y la XP que ya se ganan (4.11a) no se ven (FR48, FR49, UX-DR11, UX-DR19).

**Approach:** Cuando la pregunta llega a `Gracias` con `ServicioAportes.Recompensa` no vacía, en lugar del toast se muestra una pantalla de recompensa: moneda «+N», «+N XP», barra del nivel, «¡Pionero!» o «¡Subes a nivel N!» si toca, aviso sin conexión y «Volver al mapa». El anillo del avatar es la 4.11c.

## Boundaries & Constraints

**Decisiones (02/12, usuario):** 1) la 4.11b se parte: pantalla de recompensa (esta) y anillo del avatar (4.11c, en `deferred-work`); 2) maqueta https://claude.ai/artifact/Xcqf6ZsLG4QvUoegrbNVBk, **opción B**: pantalla completa que tapa el mapa (fondo `bg`, moneda de 140 dp en el centro, botón abajo); 3) se cierra sola a los 5 s (o antes con el botón o Atrás); 4) con TalkBack activo (`AccesibilidadPantalla.LectorActivo`) no se cierra sola.

**Always:**
- Sale solo con recompensa (`Recompensa` no nula y no `EsNada`); «No he ido», «Sí» sin precio o lugar sin conceptos siguen con el toast de hoy.
- Contenido: moneda amarilla (`reward` de fondo, `reward-ink` encima) con «+{monedas}»; título «¡Pionero!» si `Recompensa.Pionero` (con «Eres el primero en dar el precio de {lugar}»), si no «¡Gracias!»; fila «Nivel N» | «+{xp} XP · {progreso}/150» y barra; «¡Subes a nivel N!» si el nivel de después supera al de antes; botón primario «Volver al mapa».
- Nivel antes = `Nivel.De(xpAntes)`, con `xpAntes` = `cuentas.Progreso.Xp` tomada al abrir la pregunta (el lote puede confirmarse antes de llegar a Gracias); después = `Nivel.De(xpAntes + Recompensa.Xp)`.
- Sin conexión (`EnvioPendiente`): misma pantalla con la nota «Se sumará al enviarse»; luego siguen los toasts de la 4.9a (`aporte.Publicado`/`Fallido`).
- Animación: la moneda sube y aparece (opacidad) y la barra se rellena de antes a después; con `AnimacionesQuitadas`, todo en su estado final y sin movimiento.
- Se cierra con «Volver al mapa», Atrás de Android (primero en `Atras`, como la hoja de la pregunta) o sola a los 5 s (`ParametrosNegocio` o constante de la UI) salvo con TalkBack; al cerrar, el mapa queda como tras el toast de hoy.
- TalkBack: modal exclusiva; al abrir anuncia «Has ganado {monedas} monedas y {xp} puntos de experiencia» (+ «¡Pionero!» / «¡Subes a nivel N!» si toca); foco en el título; botón leído como botón.
- Textos nuevos en `Textos_es-ES.asset` + `Textos Shared Data.asset` + `ClavesTexto` (y su lista); claro y oscuro; escala de fuente al 200 % sin solapes.

**Never:** «Ir a la tienda» (épica 5); anillo ni insignia del avatar (4.11c); sonido (5.5); cambiar la lógica de `ServicioAportes`, `ReglaRecompensa`, `ServicioProgreso` ni las reglas de Firestore.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Confirmar | 10/15, XP antes 0 | «+10», «+15 XP · 15/150», nivel 1, sin «Subes» | N/A |
| Pionero | 25/30, lugar ChemaBarber | «¡Pionero!» + texto con el lugar | N/A |
| Subir de nivel | XP antes 140, +15 | «¡Subes a nivel 2!», barra 5/150 | N/A |
| Con valoración | Confirmar + valorar | «+15», «+25 XP» (suma) | N/A |
| Sin conexión | `EnvioPendiente` | Pantalla + «Se sumará al enviarse» | Rechazo tardío: toast de la 4.9a |
| Sin recompensa | «No he ido» | Toast de hoy, sin pantalla | N/A |
| Reducir animaciones | Ajuste activo | Moneda y barra quietas en su valor final | N/A |
| Atrás | Pantalla abierta | Se cierra, mapa como tras el toast | N/A |
| Sola | 5 s sin tocar, sin TalkBack | Se cierra | N/A |
| Con TalkBack | 5 s, `LectorActivo` | Sigue abierta hasta el botón o Atrás | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/UI/PantallaMapaPreguntas.cs` l.134-155 `PintarPregunta`: hoy en `Gracias` elige texto, llama a `aportesPreguntas.MasTarde()` (→ `Limpiar` anula `Recompensa` y `Flujo`) y `MostrarToast`. Capturar `Recompensa`, `EnvioPendiente` y nombre del lugar **antes** de `MasTarde()`, y abrir la pantalla en vez del toast. TalkBack como en l.162-204 (`exclusivoAntesPreguntas`, `accesibilidad.Texto(…, enModal: true)`, `Boton`, `Exclusivo`, `ModalNuevo/Reconstruir/PedirFoco`), `AccesibilidadPantalla.Anunciar` (l.470). Guardar `xpAntes` al abrir la pregunta (`AbrirPregunta`).
- Nuevo `Scripts/UI/PantallaRecompensa.cs` (VisualElement a pantalla completa, patrón de `PantallaTipoCuenta`/`PantallaPerfil`; va en el hueco `hueco-preguntas`, encima de todo): `Mostrar(recompensa, nivelAntes, nivelDespues, lugar, pendiente, sinAnimar, cierreSolo)`, `Moneda`, `Titulo`, `Barra`, `Subes`, `NotaPendiente`, `Volver`, evento `Cerrada`; cierre a los 5 s con `schedule.Execute(...).StartingIn` (cancelado al cerrar antes). Animación con `schedule.Execute` o transiciones USS (no hay `experimental.animation` en el proyecto; ejemplo `Toast.cs:63`, clase `--sin-transicion` en `PantallaMapa.uss:1094-1107`).
- `PantallaMapa.cs`: `AnimacionesQuitadas` (l.~1693-1698); `Atras` → cerrar la recompensa primero.
- Dominio: `Recompensa` (`Monedas`, `Xp`, `Pionero`, `EsNada`), `Nivel.De(xp)` (`Numero`, `Progreso`, `Total`). `ServicioProgreso.Xp` por `cuentas.Progreso`.
- `UI/PantallaMapa.uss` + `Estilos/Tokens.uss` (`--color-recompensa` si no existe; amarillo solo de fondo). `PantallaMapa.uxml` solo si hace falta un hueco.
- `Scripts/UI/ClavesTexto.cs` l.84-94 y lista l.~693; `Localizacion/Textos_es-ES.asset` (l.~1664-1816) y `Textos Shared Data.asset` (l.~1635+).
- `Scripts/Arranque/CapturaPruebas.cs` `Preguntas()` l.3041: `pregunta-gracias` (l.3189) y `pregunta-pionero-gracias` (l.3220) pasan a capturar la pantalla; añadir `recompensa-nivel`, `recompensa-sin-conexion`, oscuro y 200 %.
- Pruebas `Tests/EditMode/PruebasPreguntasEnPanel.cs`: hoy esperan toast tras Gracias en l.290-303, 380, 392, 453, 505, 515, 526-599, 1042 → adaptar a la pantalla (y cerrarla) donde haya recompensa.

## Tasks & Acceptance

**Execution:**
- [x] Textos nuevos (asset, shared data, `ClavesTexto`).
- [x] `PantallaRecompensa` + estilos claro/oscuro, animación y versión quieta.
- [x] `PantallaMapaPreguntas` + `PantallaMapa`: abrir en vez del toast, `xpAntes`, Atrás, TalkBack.
- [x] Pruebas `PruebasRecompensaEnPanel` (una por fila de la matriz) y adaptar las de `PruebasPreguntasEnPanel`.
- [x] Captura `Preguntas` con las nuevas capturas.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y nada de preguntas, aportes ni cuentas se rompe.
- Dada la captura `-solo Preguntas`, cuando se revisa, entonces la pantalla se ve bien en claro, oscuro y 200 %, sin solapes.

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Pionero sin nombre de lugar: «Eres el primero en dar el precio de » vacío (blind, edge, verification) | low | `Mostrar` muestra `Primero` solo con `Pionero`; el toast anterior exigía nombre (`PantallaMapaPreguntas.cs:156`) | patch |
| 2 | `xpAntes` = 0 si el progreso aún no se ha leído al abrir la pregunta (blind, edge) | medium | `ServicioProgreso.Xp` vale 0 hasta la primera foto; al abrir desde la notificación en frío se queda «Nivel 1» | patch |
| 3 | XP de un aporte anterior en cola no incluida en `xpAntes` (blind, edge) | low | `ServicioProgreso` solo cuenta lo confirmado; nivel con un aporte de retraso, raro | rechazado |
| 4 | Rechazo tardío con la recompensa abierta: toast de fallo sobre las monedas (edge) | medium | `AvisarRechazado` (l.133) solo pone el toast; la pantalla sigue mostrando lo ganado | patch |
| 5 | Sin prueba de que abrir otra pregunta cierra la recompensa (verification) | medium | Quitar l.171 no rompe ninguna prueba | patch |
| 6 | Sin prueba del toast encima de la recompensa ni de su vuelta al sitio (verification, blind) | medium | Las pruebas cierran la recompensa a mano antes de resolver el envío | patch |
| 7 | Sin prueba de «reducir animaciones» desde la pantalla (verification) | medium | Solo se prueba `Mostrar(quieta: true)` directo | patch |
| 8 | Suma con valoración no probada de punta a punta (edge) | low | `ConValoracion` pasa 15/25 a mano; arreglo = dos asserts en la prueba de valorar | patch |
| 9 | Comentario de prueba desfasado («el toast es el de Gracias») (blind) | low | `PruebasPreguntasEnPanel.cs` sobre `Pionero_Tardio_RecompensaSinPionero` | patch |
| 10 | Moneda sin borde `reward-edge` de la maqueta B (Claude, captura) | low | `.recompensa__moneda` sin borde; el token existe | patch |
| 11 | `PlaceBehind(hueco-explicacion)` no devuelve el orden original (blind, edge) | false | En el UXML `zona-segura-toast` va justo antes de `hueco-explicacion` (l.55-57) | rechazado |
| 12 | Saltos de foco al pasar de la hoja a la recompensa (blind) | low | Todo en el mismo fotograma; el último `PedirFoco` (título) gana | rechazado |
| 13 | Recompensa abierta tras cerrar sesión o cambiar de cuenta (blind, edge, verification) | low | La recompensa tapa el perfil y Atrás la cierra antes; solo con cierre de sesión remoto | rechazado |
| 14 | «+10» sin unidad para TalkBack; orden de lectura título → moneda (blind) | low | El anuncio ya dice «Has ganado 10 monedas…»; foco en el título por spec | rechazado |
| 15 | Anuncio repite «¡Pionero!», sin la nota sin conexión, «0 monedas» (blind, edge) | false | Toda acción da monedas > 0 (`ReglaRecompensa`); la nota se lee al deslizar | rechazado |
| 16 | El cierre a los 5 s no se pausa al desplazar (blind) | low | Decisión 3 del usuario; con TalkBack no se cierra | rechazado |
| 17 | Moneda al 200 % sin comprobar (blind) | false | Captura `recompensa-200`: «+25» cabe en el círculo | rechazado |
| 18 | Toast de respaldo sin prueba (blind) | false | `Gracias_CierraYToast` con «Sí» comprueba toast y `RecompensaVista` nula | rechazado |
| 19 | Docs (CLAUDE.md, memoria, sprint) sin actualizar (blind) | low | Se hacen al cerrar la historia | defer (cierre) |
| 20 | Claves `PreguntaGraciasPionero`/`AportePendiente` casi muertas (blind) | low | Inofensivas; quitarlas toca los assets | rechazado |
| 21 | Re-entrada de `MasTarde` abre otra hoja y pisa `exclusivoAntesPreguntas` (edge) | low | Tras `MasTarde` no queda pregunta abierta; sin caso demostrado | rechazado |
| 22 | `OlvidarPreguntas` solo cancela la recompensa (edge) | low | Solo en `OnDestroy`, la pantalla desaparece igual | rechazado |
| 23 | TalkBack apagado tras los 5 s: ya no se cierra sola (edge) | low | Sigue cerrándose con el botón o Atrás | rechazado |
| 24 | Atrás sin comprobar `Exclusivo` (edge) | low | `QuitarHojaPreguntas` restaura el mismo estado que el toast | rechazado |

## Design Notes

`xpAntes` se toma al abrir la pregunta porque `ServicioProgreso` puede recibir el lote confirmado durante los 8 s de espera, y entonces «antes» ya incluiría lo ganado.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasRecompensa|PruebasPreguntas|PruebasAportes|PruebasCuentas|PruebasArranque"` -- expected: todo en verde.
- Build de PC y `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: capturas nuevas correctas.
