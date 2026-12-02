---
title: 'Historia 4.11, parte 1: ganar monedas y XP (lógica)'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '343650f1a5c9b470d384eb01f3cb40d260c7d90e'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Aportar no da nada a cambio (FR48, FR49): no hay monedas, XP ni nivel.

**Approach:** Una regla pura calcula monedas y XP de cada envío; se suman con incremento atómico en `usuarios/<uid>` **dentro del mismo lote** que el aporte o la valoración, así que solo cuentan si el servidor acepta el lote (también en cola sin conexión). Un servicio lee el saldo y el nivel. Sin pantalla: la recompensa y el anillo del avatar son la 4.11b.

## Boundaries & Constraints

**Decisiones (01/12, usuario):** 1) historia partida en lógica (4.11a) y pantalla (4.11b); 2) reglas con tope por lote (+35 monedas, +40 XP) y solo junto a un aporte o valoración nuevos propios, sin copiar la tabla; 3) tramo de hostelería: «confirmar» si se solapa con la fila «Gasto por persona» del lugar (4.10b), si no o sin fila, «distinto»; 4) pionero de verdad: solo si la app no ve ningún aporte público de ese concepto en ese lugar al enviar; si ya hay, cuenta como «distinto» (y el toast «¡Pionero!» sigue la misma regla).

**Always:**
- **Tabla** (`ParametrosNegocio`), monedas/XP: confirmar +10/+15 (extra +5 monedas si el precio estaba «podría haber cambiado», +10 si «antiguo»; solo con tipo `confirmacion`, que incluye «otro precio» igual al mostrado); distinto +15/+20; pionero +25/+30; valorar +5/+10 (en su propio lote).
- **Nivel** (Dominio): `nivel = 1 + xp / 150`, progreso `xp % 150` de 150.
- **Escritura:** valor especial de incremento en `IAlmacen` (como `HoraServidor`) → `FieldValue.Increment` en Firestore; `AlmacenEnMemoria` suma. El lote del aporte y el de la valoración añaden `usuarios/<uid>` con `monedas`, `xp` y un campo que nombra el aporte o la valoración de ese lote (para que las reglas no dejen reutilizarlo).
- **Reglas** (`firebase/firestore.rules`): el update de `usuarios/<uid>` solo deja subir `monedas` y `xp` (nunca bajar; un campo ausente vale 0) si es cliente, entre +1 y el tope, y si en el mismo lote nace la copia privada (`usuarios/<uid>/aportes/<id>` o `/valoraciones/<id>`) que nombra (`!exists` antes, `existsAfter` después). El resto de reglas no cambia.
- **Pionero y tramo** se deciden al enviar: los aportes públicos del lugar salen de `ServicioAportesLugares.De` (la hoja de la pregunta ya escucha su lugar, 4.10c) y la fila «Gasto por persona», del lugar con aportes.
- **Servicio de progreso** (Aplicación): escucha `usuarios/<uid>` de la sesión; expone monedas, XP, nivel, progreso y un evento al cambiar; sin sesión o negocio, todo a 0 y sin escucha.
- **Recompensa del envío:** `ServicioAportes` deja a la vista lo ganado en la pregunta en curso (monedas, XP, si fue pionero), sumando la valoración, para la pantalla de la 4.11b.
- **Negocio:** nunca recibe recompensas (no hay pregunta para negocios y las reglas lo impiden).

**Never:** pantalla de recompensa, anillo del avatar ni textos nuevos (4.11b); tienda ni restar monedas (5.1); insignias (5.3); sonido (5.5); publicar reglas en la consola.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Confirmar al día | Confirmación, frescura al día | +10 / +15 | N/A |
| Confirmar podría | Frescura «podría haber cambiado» | +15 / +15 | N/A |
| Confirmar antiguo | Frescura «antiguo» | +20 / +15 | N/A |
| Otro precio igual | `EnviarOtro` con el importe mostrado, antiguo | +20 / +15 | N/A |
| Distinto | Otro precio | +15 / +20 | N/A |
| Pionero | Sugerido sin aportes públicos de ese id | +25 / +30, pionero | N/A |
| Pionero tardío | Sugerido con 1 aporte público de ese id | +15 / +20, no pionero | N/A |
| Valorar | Tras confirmar al día | Lote de la valoración +5 / +10; recompensa 15 / 25 | N/A |
| Tramo solapado | «Gasto por persona» 10–20 €, elige 10–20 | +10 / +15 | N/A |
| Tramo distinto | Fila 10–20 €, elige 30–50 (o sin fila) | +15 / +20 | N/A |
| Nivel | XP 140 + 15 | Nivel 2, progreso 5 / 150 | N/A |
| Sin conexión | Lote en cola | Saldo del servidor sin sumar hasta que se envíe | N/A |
| Rechazo | Lote rechazado | Nada sumado | N/A |
| Trampa | +500, o sin aporte nuevo en el lote, o restar, o negocio | Denegado (emulador) | N/A |
| Reutilizar | Segundo incremento con el id de un aporte ya existente | Denegado (emulador) | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/IAlmacen.cs` l.93-97 (`HoraServidor`): añadir el valor de incremento junto a él. `Adaptadores/Firebase/ValoresFirestore.cs` l.19-40 (`AFirestore`; prohibido dentro de listas, `DeLista`) y `AlmacenEnMemoria.cs` l.195-215 (`Valor`/`Juntar`: sumar al anterior).
- `Scripts/Adaptadores/Firebase/AportesFirestore.cs` l.12-26 (lote del aporte) y l.77-79 (lote de la valoración): añadir `usuarios/<uid>` al lote; `IAportes` (`Aplicacion/IAportes.cs` l.7-16) recibe la recompensa a sumar.
- `Scripts/Aplicacion/ServicioAportes.cs`: `Confirmar` l.~229, `EnviarOtro` l.233-242 (tipo), `ElegirTramo` l.~244, `Valorar` l.248-268, `EnviarPrecio` l.281-328. Frescura en `Flujo.Elegida.Precio.Frescura?.Estado` (`EstadoFrescura` `AlDia/PodriaHaberCambiado/Antiguo`). Constructor l.53: añadir los aportes públicos (`Func<string, IReadOnlyList<AportePrecio>>`) y el lugar con aportes (`ServicioLugares.BuscarConAportes`, l.56).
- `Scripts/Dominio/FlujoPregunta.cs` (`EsPionero`, `ElegirTramo` l.83-88, `TramoGasto.Todos`); `Dominio/Aporte.cs` (`Tipo`). El tipo «pionero» no se guarda en Firestore (no cambiar eso).
- Nuevos en Dominio: `ReglaRecompensa` (+`Recompensa` monedas/XP/pionero) y `Nivel`; en Aplicación `ServicioProgreso` sobre `IAlmacen.Escuchar(ServicioCuentas.RutaUsuario(uid))` (no reutilizar `ServicioCuentas.AlLeerUsuario` l.~401-430: ignora las fotos tras leer el tipo). Lo crea `Arranque` (l.~328-335), que debe crear `ServicioAportesLugares` antes que `ServicioAportes`.
- `PantallaMapaPreguntas.cs` l.144: el toast «¡Pionero!» usa la recompensa (pionero de verdad) en vez de `flujo.EsPionero`.
- `firebase/firestore.rules` l.52-60 (`usuarios/{uid}` update prohíbe hoy `monedas`/`xp`, l.58), copias privadas l.178 y l.217. Pruebas nuevas en `firebase/pruebas/recompensas.test.js` (emulador, patrón de `aportes.test.js`).
- Pruebas EditMode: `PruebasRecompensa.cs` (regla, nivel, servicio de progreso, lotes con `AlmacenEnMemoria`), ampliar `PruebasAportes` donde toque.

## Tasks & Acceptance

**Execution:**
- [x] `ReglaRecompensa`, `Recompensa`, `Nivel` y parámetros -- tabla y nivel, puros.
- [x] Incremento en `IAlmacen`, `ValoresFirestore` y `AlmacenEnMemoria`.
- [x] `ServicioAportes` + `AportesFirestore` -- recompensa por envío (pionero de verdad, tramo, frescura) en el mismo lote; toast «¡Pionero!».
- [x] `ServicioProgreso` + `Arranque`.
- [x] Reglas y `recompensas.test.js`.
- [x] Pruebas EditMode -- una por fila de la matriz.

**Acceptance Criteria:**
- Dadas la suite filtrada y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa y nada de aportes, valoraciones, visitas ni cuentas se rompe.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Sin prueba de `Incremento` → `FieldValue.Increment` ni del rechazo en listas (verification-gap, blind) | medium | `PruebasFirebase` solo prueba `HoraServidor`; quitar el brazo no rompe nada | patch |
| 2 | Sin prueba del toast con pionero tardío (verification-gap) | medium | Las pruebas de panel no pasan `aportesPublicos`: `EsPionero` y `Recompensa.Pionero` coinciden siempre | patch |
| 3 | Sin prueba del cableado de `Arranque` (`aportesPublicos`, `conAportes`, `ServicioProgreso`) (verification-gap, blind) | medium | `PruebasArranque` no mira `Progreso` ni el pionero tardío | patch |
| 4 | La recompensa sigue a la vista si el servidor rechaza el lote tras los 8 s (verification-gap, blind, edge) | medium | `Observar` (l.390-396) pone `Error` pero no toca `Recompensa`; la pantalla de la 4.11b la mostraría | patch |
| 5 | `ServicioProgreso` muestra 0 al abrir con el documento `PorEnviar` (lote o ajustes en cola) (edge) | medium | `Seguir` pone 0 y `AlCambiar` ignora toda foto `PorEnviar`, aunque no haya visto aún ninguna del servidor | patch |
| 6 | Tope 35/40 escrito en C# y en las reglas sin prueba que los ate (blind) | low | Si se sube la tabla, el servidor deniega todos los lotes y nada lo avisa; arreglo = una prueba | patch |
| 7 | Las reglas solo miran el tope, no lo que da cada acción (blind) | false | Decisión 2 del usuario: tope por lote, sin copiar la tabla | rechazado |
| 8 | Pionero falso si los aportes del lugar aún no han llegado (blind, edge) | false | Decisión 4: pionero si «la app no ve» ninguno; la hoja ya escucha su lugar (4.10c) | rechazado |
| 9 | `ServicioProgreso` no recibe la confirmación del lote (blind) | false | `AccesoFirestore.Escuchar` usa `MetadataChanges.Include` (l.45) | rechazado |
| 10 | `ServicioProgreso` no reintenta tras un fallo de lectura (blind) | low | Una escucha de Firestore solo falla por permisos; reintentar añade temporizador | rechazado |
| 11 | `AlmacenEnMemoria` acepta `Incremento` en listas (blind) | low | Nadie lo hace; arreglo = guarda nueva | rechazado |
| 12 | Borrado fallido de la cuenta pierde monedas y XP (blind) | low | Solo si el borrado falla tras quitar el documento y el usuario está borrando su cuenta; arreglo de diseño | rechazado |
| 13 | Falta actualizar CLAUDE.md y la memoria del TFG (blind) | low | Se hace al cerrar la historia | defer (cierre) |
| 14 | Las pruebas de 4.10 solo cambian 3 → 4 escrituras (blind) | low | Las de `PruebasAportesRecompensa` miran la cuarta | rechazado |
| 15 | Huecos en `recompensas.test.js` (colección cruzada, sin tipo, decimales previos) (blind) | low | `copiaNueva` usa la colección nombrada; sin tipo `cliente` se deniega | rechazado |
| 16 | Lote denegado entero si `usuarios/<uid>` tiene ajustes o números no válidos (edge) | false | Las reglas validan ajustes y números al escribirlos; un cliente siempre tiene documento con tipo | rechazado |
| 17 | `CalculadoraPrecio` lanza con `Fuentes` null en `FilaGasto` (edge) | false | `Concepto` exige `fuentes` (l.30) | rechazado |
| 18 | Double enorme en `monedas` → 0 (edge) | false | Las reglas solo dejan enteros | rechazado |
| 19 | `Incremento` dentro de un mapa dentro de una lista (edge) | low | Nadie lo construye | rechazado |
| 20 | Frescura de la web y no la de los clientes (edge) | false | La pregunta muestra `Flujo.Elegida.Precio`: la recompensa usa la misma frescura que se ve | rechazado |

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasRecompensa|PruebasAportes|PruebasPreguntas|PruebasCuentas|PruebasFirebase|PruebasArranque"` -- expected: todo en verde.
- `cd firebase/pruebas && npm test` (PowerShell, puerto 8080 libre) -- expected: todo en verde.
