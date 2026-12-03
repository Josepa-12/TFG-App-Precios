---
title: 'Historia 8.2: dar de alta un local nuevo'
type: 'feature'
created: '2026-11-18'
status: 'in-progress'
route: 'dispatch'
baseline_commit: 'd66b5e9738e49aee01e093b1101f6a2c0b3b61cb'
review_loop_iteration: 1
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1b-servicio-de-propiedad-y-correo-verificado.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Un negocio que no está en los datos base no puede aparecer en el mapa (FR44, AD-11).

**Decisiones (usuario, 03/12/2026):** tope de **un** local nuevo por cuenta (contador `altas` en `usuarios/<uid>`, límite 1 en las reglas); ubicación reutilizando buscador 2.3, «Usar mi posición» y punto libre 2.5 (sin minimapa); **revisión del 03/12:** el `email` del local NO va en `lugares/<id>` (legible por cualquier sesión) sino solo en el espejo `usuarios/<uid>/locales/<id>` (solo lo lee el dueño); el local dado de alta **se borra con la cuenta** (regla de borrado del dueño solo si ya no existe `usuarios/<uid>`, y entra en `DocumentosDe`/`BorrarCuenta`); el tope se ata al lugar concreto con un campo `altaId` junto a `altas`; historia partida: **esta spec cubre solo 8.2a (lógica, sin pantalla)**; la pantalla (formulario, entrada en el perfil, etiqueta «Pendiente de verificar», maqueta) es la 8.2b, en `deferred-work`.

**Approach:** Formulario de alta para cuentas de negocio (pantalla en 8.2b). Un lote escribe `lugares/<id de alta>`, `propiedad/<id>` pendiente (8.1) y su espejo `usuarios/<uid>/locales/<id>` (8.1b). `ServicioLugares` mezcla los dados de alta con los empaquetados; salen en el mapa con el logo de su tipo y sin precio.

## Boundaries & Constraints

**Always:**
- **Formulario:**
  - Nombre: 3–60 caracteres.
  - Tipo: uno de los 29 que ya existen en los datos (`IconosLugar`), agrupados por plantilla (Servicio local 10, Hostelería 8, Ocio 11). Sin tipos nuevos.
  - Ubicación: buscador de dirección (2.3), «Usar mi posición» y punto del mapa (ver pregunta 2).
  - Dirección (texto, de Photon o escrita).
  - Correo del local (formato válido).
  - Errores junto a cada campo; nada se borra al fallar (NFR-6 en espíritu).
- **Documento** `lugares/<id>`: `{nombre, tipo, plantilla, lat, lon, direccion, dueno: uid, creado}` (sin `email`: va en el espejo `locales`). Reglas: solo `esNegocio()`, `dueno == uid`, campos exactos, `plantilla` coherente con `tipo` (lista en las reglas), coordenadas dentro de un rectángulo de Sanlúcar con margen, y tope de altas por cuenta (pregunta 1). Lectura con sesión; sin editar desde la app; solo se borra al borrar la cuenta del dueño.
- **Lote de alta** (`IAlmacen.EscribirLote`): el lugar, `propiedad/<id>` en estado `pendiente` y el espejo `locales`. El correo escrito por el propio dueño no prueba nada: la propiedad queda pendiente hasta la aprobación manual.
- **Mapa:** además de los JSON, un lector de `lugares` de Firestore (listener, ids de alta) mezclado en `ServicioLugares`; visibles para todos con el logo de su tipo y sin precio. En la ficha, «Pendiente de verificar» mientras la propiedad esté pendiente (8.1c ya enseña «Tu solicitud está en revisión» al dueño).
- **Sin conexión:** el alta se encola y ya se ve en el mapa del dueño (como los aportes).

**Never:** sin editar ni borrar lugares de los datos base, sin fotos, sin tipos nuevos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Alta | Negocio, «Bar Pepe», Bar, posición actual, correo | Lote escrito; marcador en el mapa del dueño y de todos |
| Nombre corto | «Ba» | Error junto al campo |
| Correo mal | «pepe@» | Error junto al campo |
| Fuera de zona | Coordenadas de Madrid | «La ubicación tiene que estar en Sanlúcar» |
| Tope de altas | Cuenta que ya alcanzó el tope | «Ya diste de alta un local» |
| Cliente | Cuenta de cliente | Sin acceso al alta |
| Ficha | Lugar de alta pendiente | «Pendiente de verificar» |
| Regla tipo-plantilla | `tipo: Bar`, `plantilla: ocio` | Denegado |
| Sin conexión | Alta sin red | Se encola y se ve ya en el mapa del dueño |

</frozen-after-approval>

## Open Questions

Resueltas por el usuario (03/12/2026):

1. **Tope de altas: uno por cuenta de negocio.** El contador `altas` en `usuarios/<uid>` sube en el lote y las reglas lo limitan a 1. Reclamar locales ya existentes (8.1) sigue permitiendo varios.
2. **Ubicación: reutilizar lo que hay.** Buscador de dirección (2.3), «Usar mi posición» y punto libre del mapa principal (2.5). Sin minimapa en el formulario.
3. **Se parte en 8.2a y 8.2b.** 8.2a: lógica (`ReglaAlta`, reglas de Firestore y pruebas, `ServicioAltas`/`LugaresFirestore`, mezcla en `ServicioLugares`). 8.2b: pantalla (formulario, entrada en el perfil, etiqueta «Pendiente de verificar», maqueta antes).

## Code Map

- **Hallazgos de la revisión del 03/12 (antes de empezar):**
  - **Id del alta:** las reglas de toda la app (`identificadorValido`: `^[a-z0-9-]{1,60}$`) rechazan `alta:<autoId>` (el `:` y las mayúsculas de un autoId de Firestore). Decisión de Claude (no visible para el usuario, se anota en el Spec Change Log): id `alta-` + 20 caracteres en minúscula y dígitos, generado por la app como los ids de aportes. Así valen sin tocar `propiedad`, aportes, avisos, vigilados ni valoraciones. Corregir también AD-11 en la arquitectura.
  - **Sin regla de `lugares/<id>`:** hoy solo hay subcolecciones; hay que abrir el documento (lectura con sesión, creación con lote cruzado `getAfter` de `propiedad` y `locales`).
  - **`IRepositorioLugares.Cargar()` es síncrono** y `ServicioLugares` carga una vez: hace falta una vía para sumar lugares después (p. ej. `ServicioLugares.AgregarAltas` con evento) y que `CapaMarcadores`, el buscador y `Buscar(id)` los vean.
  - **Datos reales:** 124 lugares entre lat 36,749–36,809 y lon −6,397–−6,323; el rectángulo de las reglas se propone en 36,70–36,86 y −6,46–−6,25.
- Modelos a copiar: `ServicioNegocio`/`NegocioFirestore` (lote y espejo), `Aplicacion/ServicioAvisos` (resultado), `UI/HojaReclamar`/`PantallaMapaNegocio` (hoja modal y hueco), `UI/PantallaPerfil` (entrada «Dar de alta mi local» solo para negocio), punto libre 2.5 (`ChinchetaPunto`, `FichaLugar.AbrirPunto`), buscador 2.3 (`BuscadorDirecciones`).
- Nuevos: `Dominio/ReglaAlta` (validación y tipo→plantilla), `Aplicacion/ServicioAltas`, `Adaptadores/Firebase/LugaresFirestore`, `UI/PantallaAlta` y su parcial en `PantallaMapa`.
- `firebase/firestore.rules` y `firebase/pruebas/altas.test.js` (añadir a `npm test`); tests `PruebasAlta.cs`.

## Tasks & Acceptance

**Execution:**
**8.2a (lógica, sin pantalla):**
- [x] `ReglaAlta` (pura) y pruebas -- validación y tipo→plantilla
- [x] Reglas de `lugares/<id>` y `usuarios/<uid>.altas` (tope 1), y pruebas
- [x] `ServicioAltas`/`LugaresFirestore` y mezcla en `ServicioLugares` -- lote, lectura y mapa

**8.2b (pantalla, después):**
- [ ] Pantalla de alta, entrada en el perfil y etiqueta «Pendiente de verificar» -- con maqueta antes

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

- 03/12/2026: de la matriz, la fila «Ficha» (etiqueta «Pendiente de verificar») y la parte de pantalla de «Sin conexión» son de la 8.2b; la 8.2a cubre las demás filas con pruebas de lógica y reglas.
- 03/12/2026: resueltas las tres Open Questions (tope 1, ubicación reutilizando lo existente, partir en 8.2a/8.2b). Id del alta `alta-` + 20 caracteres [a-z0-9] (decisión de Claude, ver Code Map); corregir AD-11 en la arquitectura.

## Review Triage Log

| # | Hallazgo (capas) | Veredicto | Ruta | Evidencia |
|---|---|---|---|---|
| 1 | Tope burlable: dos `alta-*` en un lote con un solo `altas` 0→1 (EC, claim) | high | patch | `firestore.rules` `allow create` de lugares solo mira `altas` antes/después, no cuál lugar; dos lugares lo cumplen a la vez. Arreglo: campo `altaId` junto a `altas` y `getAfter(...).altaId == lugarId` |
| 2 | `email` del local en `lugares/<id>`, legible por cualquier sesión (BH, EC) | high | intent_gap | Lo pide el bloque fijo; `propiedad` también es legible con sesión, así que no hay refugio público. Decide el usuario |
| 3 | Borrar la cuenta deja `lugares/<id>` huérfano con datos del dueño; permite rehacer la cuenta y dar otra alta (BH, EC) | medium | intent_gap | El bloque fijo dice «sin editar ni borrar desde la app»; `DocumentosDe` no lo incluye. Decide el usuario |
| 4 | `enCurso` no es por usuario: tras cambiar de cuenta, la segunda recibe `TopeAlcanzado` y `Rechazada` llega a la sesión equivocada (BH, EC) | medium | patch | `ServicioAltas.cs:59,73-109`: un solo bool y no se comprueba la sesión al resolver |
| 5 | Si `Escuchar` falla o devuelve error, las altas no salen nunca y no hay reintento (EC) | medium | patch | `ServicioAltas.cs:122-130`: `catch { }` y `r.Ok` falso se ignoran; `ServicioAportesLugares` reintenta a los 10 s |
| 6 | `PantallaMapaAltas.SincronizarAltas` sin prueba (alta, baja, TalkBack, desuscripción) (VG, BH) | medium | patch | Solo se prueba `CapaMarcadores.Agregar/Quitar` directo |
| 7 | `Arranque` no comprueba que `cuentas.Altas` quede creado (VG) | medium | patch | `PruebasAlta` monta el servicio a mano |
| 8 | `reglas.test.js` ya no comprueba lectura anónima de `lugares`; faltan casos de dos lugares en un lote (BH, EC) | medium | patch | Se arregla junto al #1 |
| 9 | `Rechazada` sin suscriptor en pantalla: la alta en cola rechazada desaparece sin aviso (BH) | low | defer | Es la pantalla: 8.2b |
| 10 | Cualquier `SinPermiso` se muestra como `TopeAlcanzado` (VG, EC, implementador) | low | defer | El formulario valida antes; el texto puede confundir en casos raros. Revisar en 8.2b |
| 11 | Ficha/favoritos/vigilancia abiertos de una alta quitada; marcador no se actualiza si cambia el lugar (BH, EC) | low | defer | Caso raro (rechazo tardío o cierre de sesión con la ficha abierta) |
| 12 | Sin moderación ni comprobar el correo contra el verificado de la cuenta (BH) | low | defer | Lo fija el spec (propiedad pendiente, aprobación manual); decidir antes de publicar |
| 13 | Prueba de igualdad reglas↔`ReglaAlta` solo compara trozos, no regex de correo ni id (BH, VG) | low | defer | El emulador cubre ambos casos en `altas.test.js` |
| 14 | `Cargar()` fallido deja `Lugares` con altas y devuelve fallo; sin prueba (VG, EC) | low | reject | Caso raro y arreglo con ramas nuevas |
| 15 | `textos` no pasado a `Agregar` (VG, BH) | false | reject | Por defecto usa Localization, como el arranque |
| 16 | `Altas` expone la lista interna; hilos (BH) | false | reject | Los callbacks de Firestore van en el hilo principal de Unity |
| 17 | `Indice` no contiguo tras quitar (EC) | false | reject | `Agregar` usa `Max+1`, nunca repite |
| 18 | Contador subido sin lugar «quema» el cupo (BH) | low | reject | Solo lo provoca un cliente modificado contra su propia cuenta |
| 19 | 8 s ligado a `AporteEsperaSegundos`; `\s`/code points Unicode; docs sin actualizar (BH) | low | reject | Sin daño nombrable; la memoria y el mapa se actualizan al cerrar la historia |

Ronda 2 (03/12, tras las decisiones del usuario; filas 1–8 de la ronda 1 resueltas por el implementador, 2 y 3 como decisión del usuario):

| # | Hallazgo (capas) | Veredicto | Ruta | Evidencia |
|---|---|---|---|---|
| 20 | `Restaurar` tras fallar el borrado del lugar repone tipo y ajustes pero no `altas`/`altaId`: el contador vuelve a 0 con el local vivo (EC, implementador) | low | defer | Es el resquicio «rehacer la cuenta» ya aceptado en la 4.1; arreglarlo exige abrir la regla de crear usuario |
| 21 | Marcador de un alta no se refresca si cambian sus datos; la prueba no lo fija (VG) | low | defer | Los datos de un alta no cambian desde la app (sin editar) |
| 22 | Sincronización inicial con altas ya cargadas antes de `CrearAltas` sin prueba (VG) | low | defer | `Arranque` crea `ServicioAltas` después de la pantalla; una prueba lo cierra |
| 23 | Borrar la cuenta depende de que la escucha de `lugares` haya respondido (BH) | low | reject | Mismo diseño que favoritos y visitas (4.2b); si falla, se reintenta |
| 24 | Subcolecciones del lugar borrado (aportes, avisos), favoritos y vigilados de otros apuntan a un id que ya no existe (BH) | low | defer | Los aportes y avisos son anónimos; quedan como el resto de lugares sin ficha |
| 25 | Sin sesión no se ven las altas (EC, VG) | low | reject | Lo fija el spec (lectura con sesión) y ya consta en el informe |
| 26 | `r.Valor` null en `LugaresFirestore.Escuchar` (EC) | false | reject | Mismo patrón que los demás adaptadores: si `Ok`, hay valor |
| 27 | `dueno` (uid) público; uid ajeno en el espejo sin `email` ligado; `HashSet` de uids en curso; `IAltas.Crear` con uid doble; nombre de prueba confuso; listener sin límite (BH, EC) | low | reject | Sin daño nombrable o arreglo con complejidad nueva |
| 28 | Rechazo de un alta en cola perdido si la app se cierra (BH) | low | defer | Como 4.9b; va con el toast de la 8.2b |
| 29 | Contador quemado sin lugar; moderación; `textos` en `Agregar`; límites de zona en `altas.test.js` (BH, VG) | — | carried | Ya triados en la ronda 1 (filas 12, 15, 18) |

## Verification

**Commands:**
- Pruebas EditMode con filtro estrecho; `npm test` de reglas (PowerShell); captura de PC «Alta».
