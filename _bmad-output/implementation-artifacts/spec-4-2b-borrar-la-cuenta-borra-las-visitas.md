---
title: 'Historia 4.2, parte 2: borrar la cuenta borra las visitas'
type: 'feature'
created: '2026-11-26'
status: 'done'
baseline_commit: '35971b3b8df5afcfa220968555ad456f1551be04'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-4-2-la-visita-queda-verificada-al-acercarme.md'
  - '{project-root}/firebase/LEEME.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Desde la 4.2 la cuenta guarda visitas en `usuarios/<uid>/visitas`, y «Borrar cuenta» promete borrar todo (3.5, RGPD); hoy solo borra favoritos y `usuarios/<uid>`. Las reglas publicadas (4.1, decisión 2) solo dejan borrar una visita cuando `usuarios/<uid>` ya no existe.

**Approach:** `ServicioVisitas` conoce los ids de las visitas de la sesión (escucha de la colección, como `ServicioFavoritos`) y `ServicioCuentas` los borra **después** de `usuarios/<uid>` y antes de la cuenta de Auth.

## Boundaries & Constraints

**Always:**
- Orden de `DocumentosDe`: favoritos → `usuarios/<uid>` → visitas. Auth solo si se borró todo.
- Antes de empezar a borrar se espera la lectura de las visitas (como la de favoritos, con el mismo plazo); si falla, no se borra nada y se informa el error como hoy.
- Si falla una visita sin conexión: `Restaurar` (como hoy) y error; el siguiente intento vuelve a borrar primero `usuarios/<uid>`, así que nada queda bloqueado.
- Mientras `Borrando`, la falta de tipo de `usuarios/<uid>` no abre la pantalla de tipo de cuenta (`Eligiendo` no pasa a true).
- Solo se borran visitas de la sesión que borra (nunca de otro uid).

**Never:** sin cambiar las reglas; sin borrar aportes públicos; sin pantallas nuevas.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Con visitas | Cliente con 1 favorito y 2 visitas | Borra favorito, `usuarios/<uid>`, las 2 visitas y luego Auth, en ese orden |
| Sin visitas | Cuenta sin visitas | Igual que antes de la 4.2 |
| Lectura falla | La escucha de visitas da error o no llega en plazo | No se borra nada; error de borrado |
| Visita sin conexión | Falla el borrado de una visita (`SinConexion`) | `Restaurar`, error, Auth intacta |
| Reintento | Tras el fallo anterior, borrar otra vez | Vuelve a borrar `usuarios/<uid>` antes que las visitas |
| Sin pantalla de tipo | `usuarios/<uid>` desaparece durante el borrado | `Eligiendo` sigue false |
| Negocio | Cuenta de negocio (sin visitas) | Borra como antes |

</frozen-after-approval>

## Code Map

- `Aplicacion/ServicioCuentas.cs` -- `DocumentosDe(uid, favoritos)` l.443-449; `Borrar` l.538-572 (confirmar → `Favoritos.EsperarLectura()` con `ConPlazo` → `sinVuelta` → borrar de uno en uno → Auth; `Restaurar` l.577-584); `Favoritos` (enganche que pone `ServicioFavoritos`); `AlLeerUsuario` l.~410-432 pone `Eligiendo = true` si el servidor dice que no hay tipo: no hacerlo con `Borrando`.
- `Aplicacion/ServicioVisitas.cs` (4.2) -- añadir la escucha de `usuarios/<uid>/visitas` por sesión (`SesionCambiada`), `Documentos` (ids) y `EsperarLectura()`, y engancharse en `ServicioCuentas` (p. ej. propiedad `Visitas`) como hace `ServicioFavoritos`.
- `Aplicacion/IVisitas.cs` + `Adaptadores/Firebase/VisitasAlmacen.cs` -- si la escucha va por el puerto, añadir `Escuchar(uid, …)` sobre `IAlmacen.EscucharColeccion`.
- `Aplicacion/ServicioFavoritos.cs` l.29-50 -- patrón de escucha, `Documentos` y `EsperarLectura`.
- Pruebas: `Assets/Tests/EditMode/PruebasPerfil.cs` (borrado de la cuenta, 3.5a), `PruebasVisitas.cs` (4.2), `AlmacenEnMemoria.Borrados/ResponderBorrar`.

## Tasks & Acceptance

**Execution:**
- [x] `Aplicacion/ServicioVisitas.cs` (+ puerto si hace falta) -- escucha de ids por sesión, `EsperarLectura`, enganche en `ServicioCuentas`.
- [x] `Aplicacion/ServicioCuentas.cs` -- `DocumentosDe(uid, favoritos, visitas)` con el orden nuevo; esperar la lectura de visitas; sin `Eligiendo` durante `Borrando`.
- [x] `Assets/Tests/EditMode/PruebasPerfil.cs` (o `PruebasVisitas.cs`) -- una prueba por fila de la matriz; actualizar las de `DocumentosDe` que fijaban el orden viejo.

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe ninguna prueba de cuentas, perfil, visitas ni arranque.

## Spec Change Log

## Review Triage Log

Revisión conjunta de la 4.2 y la 4.2b (26/11). Arreglos de un subagente de Claude (Codex en su límite).

| # | Hallazgo | Veredicto | Ruta |
|---|----------|-----------|------|
| 1 | Fallo o cambio de sesión tras borrar `usuarios/<uid>` sin `Restaurar` (los tres) | medium: cuenta viva sin tipo, vuelve la pantalla de tipo | patch |
| 2 | Cambio de sesión durante `EsperarLectura` sale como error (casos límite) | low, arreglo directo | patch |
| 3 | `visitas.pendiente` conserva las del uid tras «Borrar cuenta» (ciego, casos límite) | medium: historial en el móvil | patch |
| 4 | Sesión o tipo llegan con la ruta ya a ≤ 300 s: no se evalúa (ciego) | low, arreglo directo | patch |
| 5 | `Componer` sin `cuentas.Visitas == null` y con `PreferenciasLocales` nuevas (los tres) | low: doble enganche, PlayerPrefs del editor en pruebas | patch |
| 6 | `VisitasAlmacen.Crear` con copia del móvil sin probar (ciego, huecos) | medium: sin prueba de la protección | patch |
| 7 | Nada prueba que la pantalla pase el lugar (huecos, ciego) | medium: sin él no hay visitas y nada falla | patch |
| 8 | Nada prueba que `Componer` cree el servicio (huecos) | medium | patch (con 5) |
| 9 | `VisitaSegundosRestantes` sin `<summary>` (ciego) | low | patch |
| 10 | Lectura previa al borrado puede venir solo de la copia del móvil; escucha con error no se recupera (ciego, casos límite) | medium, sin verificar; mismo patrón que favoritos | defer |
| 11 | Leer «no existe» de la copia del móvil y escribir pisa una visita gastada (ciego) | false: la regla rechaza el update en el servidor y el pendiente se quita con SinPermiso | rechazado |
| 12 | Leer y escribir no es atómico (ciego) | false: las reglas solo dejan crear | rechazado |
| 13 | Un negocio no puede leer su colección de visitas (ciego) | false: `read: if esDueno(uid)` | rechazado |
| 14 | Ids de lugar sin validar (ciego, casos límite) | false: todos los de `lugares.json` cumplen `^[a-z0-9-]{1,60}$` | rechazado |
| 15 | Sin reintento al volver la conexión ni caducidad de pendientes (ciego, casos límite) | low: la cola de Firestore envía sola; las fechas viejas las rechaza la regla y se quitan | rechazado |
| 16 | Nadie escucha `VisitaCreada` (ciego) | false: es para la 4.3 | rechazado |
| 17 | `HaLlegado` + `RutaIniciada` evalúan dos veces (casos límite) | low: acaba en `Exito(false)`, inofensivo | rechazado |

## Verification

**Commands:**
- Unity por lotes con el editor cerrado: `-runTests -testPlatform EditMode -testFilter "PruebasVisitas|PruebasCuentas|PruebasPerfil|PruebasArranque"` -- expected: todo en verde.

## Resultado de implementación (26/11/2026)

- Implementado sobre la parte 1 sin commit: escucha por sesión mediante `IVisitas.Escuchar`, ids completos (también documentos mal formados), espera de lectura y borrado favorito → usuario → visitas → Auth. Los avisos de sesiones anteriores se ignoran y la escucha se libera al cambiar sesión o disponer el servicio.
- Pruebas de todas las filas de la matriz en `PruebasVisitas`, además del orden de `DocumentosDe` y el aislamiento entre sesiones.
- Verification ejecutada con Unity 6000.3.28f1 por lotes, editor cerrado y únicamente el filtro indicado: **397/397 pasadas**, 0 fallos y 0 omitidas. Resultados: `Logs/visitas-borrado-resultados.xml`; log: `Logs/visitas-borrado-unity.log`.
- Sin comprobación contra Firebase real; las pruebas usan almacén en memoria y puertos controlados. Sin cambios de reglas ni aportes públicos, sin commit ni push.
