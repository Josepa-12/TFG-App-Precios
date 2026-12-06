---
title: 'Cambio 6a: añadir un sitio que falta (lógica y reglas)'
type: 'feature'
created: '2026-12-06'
status: 'in-review'
route: 'dispatch'
baseline_commit: 'fec3ea9'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-7-2-precios-en-revision-que-se-confirman-al-llegar.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Muchos dueños no conocerán la app y no darán de alta su local. Hoy solo una cuenta de negocio puede añadir un sitio, y lo hace como dueño (8.2).

**Decisiones (usuario, 05/12/2026, sesión «Alta de negocios por usuarios»):** cualquier cuenta (cliente o negocio) añade un sitio que falta; el sitio **no tiene dueño** ni autor público (como los aportes de precio); lo ve todo el mundo desde el principio con la etiqueta «Sin confirmar»; **sustituye** al alta de la 8.2 (un solo camino; el dueño lo reclama después con la 8.1); tope **5 al día y 50 en total** por cuenta; cuentas **Fiables y Expertas** (5.4) publican ya confirmado, las **Nuevas** esperan a **dos cuentas distintas** que digan «Sí existe»; avisos de «No existe» lo ocultan; monedas y XP **solo cuando se confirma**. Código: lo escribe Codex.

**Approach:** Se reutiliza `ServicioAltas`/`LugaresFirestore`/`ReglaAlta` de la 8.2 quitándoles propiedad, dueño y correo. Se añade un voto «Sí/No existe» por cuenta y sitio, una regla pura `ReglaSitio` que da el estado (Confirmado / SinConfirmar / Oculto) y el aviso de duplicados cercanos.

## Boundaries & Constraints

**Always:**
- **Documento** `lugares/<id>` (id `alta-` + 20 [a-z0-9]): `{nombre, tipo, plantilla, lat, lon, direccion, creado, confirmado, si, no}`; **sin `dueno`, sin `email`, sin `propiedad`**. Reglas: cualquier sesión; campos exactos; `plantilla` coherente con `tipo`; coordenadas en el rectángulo de Sanlúcar; `si`/`no` a 0; `confirmado == true` solo si el creador tiene `usuarios/<uid>.aportes ≥ 5` (`getAfter`). Sin editar ni borrar desde la app.
- **Copia privada** `usuarios/<uid>/sitios/<lugarId>` creada en el mismo lote (`getAfter` cruzado, como aportes y visitas). Tope: `usuarios/<uid>.sitios` +1 hasta 50 y contador del día `usuarios/<uid>/sitiosDia/<AAAAMMDD>` (UTC, como las visitas) con `n` ≤ 5. Los contadores salen de las reglas, no de la app.
- **Voto:** `lugares/<id>/votos/<20 [a-z0-9]>` `{voto: si|no, creado}` sin autor + copia privada `usuarios/<uid>/votos/<lugarId>` (solo crear, una por cuenta y sitio) y `lugares/<id>.si`/`no` +1, todo en un lote. **No puede votar su propio sitio** (existe `usuarios/<uid>/sitios/<lugarId>`). Solo sobre ids `alta-*`.
- **Estado** (`ReglaSitio.Estado(confirmado, si, no)`, pura): `Confirmado` si `confirmado` o `si ≥ 2`; `Oculto` si `no ≥ 3` y `no > si`; si no, `SinConfirmar`. Constantes en `ParametrosNegocio`.
- **Duplicados** (`ReglaSitio.Parecidos(nombre, posicion, lugares)`): lugares a < 50 m con nombre parecido (sin acentos ni mayúsculas, contiene o a ≤ 2 letras de distancia). La pantalla pregunta «¿Es este?» antes de crear.
- **Premio:** al pasar a `Confirmado` por votos, el creador gana monedas y XP una sola vez: su app lo ve en `usuarios/<uid>/sitios/<id>` + lectura del lugar, y escribe el incremento con `recompensaColeccion: sitios` (patrón 4.11a; reglas comprueban `si ≥ 2` en el lugar). Los creados ya confirmados no dan premio. Cantidad: ver pregunta 1.
- `ServicioAltas` pasa a `ServicioSitios` (`cuentas.Sitios`: `Puede`, `RestantesHoy`, `Crear`, `Votar`, `Estado(id)`, `Rechazada`); `ServicioLugares` mezcla los sitios no ocultos y los marca `Sin confirmar`; los ocultos desaparecen del mapa y del buscador.
- Borrar la cuenta borra las copias privadas (`sitios`, `sitiosDia`, `votos`) en `DocumentosDe`; el sitio público **se queda** (no tiene autor).

**Never:** sin editar ni borrar sitios, sin fotos, sin tipos nuevos, sin autor ni contacto del creador, sin pantalla (es la 6b).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Cuenta Nueva añade | Cliente con 2 aportes | Sitio `SinConfirmar`, visible para todos |
| Cuenta Fiable añade | `aportes ≥ 5` | Sitio `Confirmado` desde el principio, sin premio |
| Dos sí | Dos cuentas distintas votan «Sí» | `Confirmado`; el creador gana el premio una vez |
| Mismo voto dos veces | Misma cuenta | Denegado por reglas |
| Voto al propio sitio | Creador | Denegado |
| Tres no | `no 3`, `si 0` | `Oculto`: sin marcador ni resultado |
| `no 3`, `si 3` | Empate | `Confirmado` (por `si ≥ 2`) |
| Tope diario | Sexto sitio del día UTC | `TopeDiario`; el 51 → `TopeTotal` |
| Fuera de zona | Madrid | `FueraDeZona` |
| Parecido a < 50 m | «Bar Pepe» a 18 m de «Bar Pepe» | `Parecidos` lo devuelve |
| Sin conexión | Alta en cola | Se ve en el mapa del creador; si se rechaza, `Rechazada` |

</frozen-after-approval>

## Open Questions

Resueltas por el usuario (06/12/2026):

1. **Premio:** lo mismo que «Pionero» (`ReglaRecompensa.DePionero`), un solo importe.
2. **Sitios de la 8.2:** nunca se creó ninguno de prueba; no hay nada que migrar ni borrar. Los lugares de los datos base (JSON) **no se tocan**; el usuario quiere quitar alguno más adelante, fuera de esta historia.

## Code Map

- Reutilizar: `Dominio/ReglaAlta`, `Aplicacion/ServicioAltas`/`IAltas`, `Adaptadores/Firebase/LugaresFirestore`, `ServicioLugares.PonerAltas`, `firebase/firestore.rules` (`lugares/<id>`, `altaId`), `firebase/pruebas/altas.test.js`.
- Modelos: `ServicioAportes`/`AportesFirestore` (lote público + copia privada, sin autor), `ServicioVisitas` (día UTC), `ReglaReputacion`, `ReglaRecompensa`, `ServicioProgreso`, `DocumentosDe` en `ServicioCuentas`.
- Nuevos: `Dominio/ReglaSitio`, `Dominio/EstadoSitio`, `Aplicacion/ServicioSitios`/`ISitios`, `Adaptadores/Firebase/SitiosFirestore`, `firebase/pruebas/sitios.test.js`, `Tests/EditMode/PruebasSitios.cs`.

## Tasks & Acceptance

**Execution:**
- [ ] `ReglaSitio` + `EstadoSitio` + constantes y pruebas -- estado y parecidos
- [ ] Reglas de `lugares`, `votos`, `sitios`, `sitiosDia` y premio, con `sitios.test.js` (añadir a `npm test`) -- sin dueño, topes, un voto
- [ ] `ServicioSitios`/`SitiosFirestore` sustituyen a `ServicioAltas`; mezcla en `ServicioLugares`; `DocumentosDe`; `Arranque` -- lote, voto, premio
- [ ] Retirar de la 8.2 lo que queda sin uso (`propiedad` de altas, `altas`/`altaId`) sin romper la 8.1 y sus pruebas

**Acceptance Criteria:**
- Dada la suite filtrada (`PruebasSitios|PruebasAlta|PruebasCuentas|PruebasArranque|PruebasNegocio`) y `npm test`, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

- 06/12/2026: resueltas las dos Open Questions. Borrador a partir de la sesión del 05/12 y su maqueta https://claude.ai/artifact/4QtTetNwKNT9YyhPapQbPk. Decisión de Claude, pendiente de visto bueno: «No existe» oculta con 3 votos y más que los «Sí» (en vez de usar los avisos de la 7.1); el sitio público se queda al borrar la cuenta.

## Review Triage Log

Revisión 06/12/2026 (8 revisores: ciega, casos límite, huecos de verificación y auditor, sobre lógica/reglas y sobre pantalla):

| # | Hallazgo | Veredicto | Ruta | Evidencia |
|---|---|---|---|---|
| 1 | Premio sin prueba con `confirmado:true` + dos «sí» ni con `si:2, no:3` | medium | patch | `sitios.test.js` con los casos (607/607 reglas) |
| 2 | `confirmado` leía `aportes` con `getAfter` | low | patch | `get(usuarios)` + prueba |
| 3 | `Reintentar`/`Cobrar` con `Task.Delay(10000)` fijo y reintentos sin fin | medium | patch | usan `esperar`; 3 intentos y para con `SinPermiso`; pruebas |
| 4 | `BorrarCuenta` con `ServicioSitios` sin prueba; lectura que falla después de leer | medium | patch | pruebas en `PruebasSitios`, `lectura` se reabre |
| 5 | `Parecidos` marcaba «Bar X» por `Contains` con nombres de 3 letras | medium | patch | < 4 letras solo igualdad; distancia solo de 5 letras |
| 6 | Votar sin sesión, toast de reserva, `AbrirAlta` con perfil abierto, cuadro del buscador (tope, al pie, ocultos), «Reclamar» sin contacto sin prueba | medium | patch | pruebas en `PruebasSitiosEnPanel` |
| 7 | Toast de espera usaba otro contador que `Crear` (`Progreso.Aportes`) | medium | patch | `ServicioSitios.EsFiable` común |
| 8 | Texto del panel «o dalo de alta» y `SitioDetalle` prometía «sin confirmar» a todos | low | patch | textos cambiados |
| 9 | Borrado de claves de texto no limitado; `ErrorKey` por defecto; `DibujarDiscontinuo` sin guarda; tope total con mensaje diario | low | patch | prefijos `alta.`/`sitio.`; `SitioError`; guarda; `TopeTotalAlcanzado` |
| 10 | Premio con cuentas desechables (dos «sí» de cuentas nuevas) | medium | defer | Mismo resquicio aceptado en 4.1; en `deferred-work` |
| 11 | Voto en cola rechazado tarde: la ficha sigue diciendo «ya votaste» | low | defer | Como los aportes (4.9); en `deferred-work` |
| 12 | Reloj del móvil desviado / alta en cola tras medianoche UTC | low | defer | `dia` lo manda el cliente |
| 13 | Migración de altas de la 8.2; borrado con la cuenta | — | reject | El usuario confirmó (06/12) que no se creó ninguna |
| 14 | `Parecidos` no se llama en `Crear` | low | reject | Lo hace la pantalla; el servicio no decide por el usuario |
| 15 | `RevisarParecidos` descarta el catálogo | false | reject | `lugaresAltas` es `ServicioLugares`, ya con el catálogo |
| 16 | Código muerto de la 8.2 (`soloNegocio` en el panel, `ReglaAlta` correo, `alta.seccion`) | low | defer | Limpieza aparte |
| 17 | `RestantesHoy` sin lectura cargada; debounce de `RevisarParecidos`; recrear la cuenta para votar de nuevo | low | defer/reject | Sin daño nombrable (recrear = resquicio 4.1) |

- 06/12/2026 (revisión): decisión de Claude, pendiente de visto bueno: **Oculto prevalece sobre Confirmado** (un sitio creado ya confirmado también se oculta con `no ≥ 3` y `no > si`; el empate no oculta). La explicación y la fila «Sí existe / No existe» van dentro del contenido que se desplaza (no fijas bajo la etiqueta): al 200 % no dejaban alto al área de precios. Sin sesión no se ven los sitios (solo se escucha con cuenta, 6a): contradice «lo ve todo el mundo», por decidir.

- 06/12/2026: **visto bueno del usuario** a las decisiones de Claude: «Oculto» prevalece sobre «Confirmado» y la explicación y los votos se desplazan con la ficha; sin sesión no se ven los sitios (decisión de Claude: se queda como está, lectura con sesión como en la 8.2; leerlos sin cuenta, en `deferred-work`).

## Verification

**Commands:**
- Pruebas EditMode con el filtro de arriba; `npm test` en `firebase/pruebas` (PowerShell); reglas sin publicar hasta que lo haga el usuario.

## Implementación 6a — 06/12/2026 (Codex)

- Añadidos `ReglaSitio`, `EstadoSitio`, parámetros, `ISitios`, `ServicioSitios` y `SitiosFirestore`. Arranque compone exclusivamente el servicio nuevo. `ServicioLugares.PonerSitios` filtra ocultos y expone `SinConfirmar(id)`; avisa también cuando solo cambia el estado. El recorrido del plan espera la lectura del servicio nuevo.
- Lotes de alta con copia privada, contador total y diario UTC; votos anónimos con espejo privado; premio Pionero exacto (25 monedas / 30 XP), marca privada de cobro y comprobación cruzada. `DocumentosDe` incorpora las tres subcolecciones privadas, después del usuario, y el servicio nuevo nunca incluye rutas públicas.
- Reglas 8.2 sustituidas; sus pruebas ahora comprueban que las escrituras antiguas se deniegan. Conservadas las reglas de reclamación 8.1. No se han publicado reglas.
- `PruebasSitios` reinicializa todos sus falsos en `[SetUp]`. Prueba de composición de Arranque actualizada.

### Verificación y límites

- 601/601 pruebas de reglas: las 15 suites de `npm test`, ejecutadas individualmente con `node --test --test-isolation=none` contra el emulador local. El comando `npm test` original falla al crear el proceso `java -version` (EPERM); Java sí funciona al lanzarlo directamente desde PowerShell. El emulador necesita `-Duser.language=en -Duser.country=US` en este entorno.
- `npm ci` falla en scripts de instalación por EPERM; `npm ci --ignore-scripts` termina (715 paquetes, sin vulnerabilidades informadas).
- Unity con el filtro solicitado no llega a compilar: falla la conexión IPC de Package Manager; el intento con `-noUpm` se bloquea por la conexión con Licensing Client. No hay resultado XML de pruebas, y no se afirma que las pruebas EditMode pasen.
- Compilación directa con Roslyn de Unity y referencias del proyecto: Dominio, Aplicación, Firebase, UI, Arranque y `PruebasSitios` compilan. Es una comprobación de compilación, no una ejecución de pruebas.
- Logs y salidas temporales: `%TEMP%/pricemap-sitios-6a`. Sin commits, push, migraciones ni cambios deliberados en meta/escenas/assets.

### Decisiones para revisión de Claude

1. `Oculto` tiene prioridad si `no >= 3 && no > si`, incluso sobre un sitio inicialmente confirmado. La redacción congelada enumera Confirmado antes de Oculto, pero dice que los avisos lo ocultan. No se ha modificado ese bloque.
2. Se añaden punteros **privados** `usuarios/<uid>.sitioId` y `sitiosDia/<día>.sitioId` para impedir crear varios sitios con un único incremento. Copia de sitio: `{creado, dia, premiado}`; copia de voto: `{votoId, voto, creado}`.
3. El premio de sitios también se permite a negocios, dado que cualquier cuenta puede crear. No incrementa `aportes`, no cambia la reputación y no altera los premios de aportes/valoraciones.
4. **Retirada 8.2 pendiente de completar:** se conserva código de compatibilidad `ServicioAltas`/`IAltas`/`LugaresFirestore`, la propiedad `cuentas.Altas` y el parámetro antiguo de `DocumentosDe`, porque los usan la pantalla, capturas y pruebas antiguas. Ya no se componen en Arranque ni sus escrituras son válidas en Firestore; la pantalla vieja queda indisponible. Retirar esa compatibilidad con la pantalla 6b, o autorizar su eliminación en esta parte. No se presenta esta tarea como completada.

### Revisión posterior: retirada de 8.2 (06/12/2026)

- El usuario ejecutó la suite filtrada: 622/623. La prueba fallida del recorrido esperaba el servicio antiguo. Ahora usa `ServicioSitios` con `SitiosSinLeer`, reinicializado en el `[SetUp]` de `PruebasCuentas`; comprueba tanto la espera como la lectura completada antes de saltar la parada huérfana.
- Resuelto el punto 4 anterior: eliminados `ServicioAltas`, `IAltas` (incluido `LugarAlta`), `LugaresFirestore`, `CapturaPruebasAlta` y el registro de esa captura. Retirados `cuentas.Altas`, la espera antigua al borrar la cuenta y el parámetro `altas` de `DocumentosDe`. Se eliminan únicamente los cuatro `.meta` asociados a los scripts retirados para no dejar assets huérfanos.
- `PruebasAlta` conserva validación y mezcla de lugares; se retiran sus pruebas del backend antiguo, sustituido por `PruebasSitios`. El montaje de las pruebas del panel de negocio usa `ServicioSitios` y lo libera en TearDown.
- `HojaAlta` se conserva intacta; `PantallaMapaAlta` se adapta al puerto y resultado nuevos, pero su entrada sigue deshabilitada hasta 6b. La clase `PruebasAltaEnPanel` queda con TODO 6b e `[Ignore("6b")]`: sus expectativas de correo, propiedad y cuenta de negocio ya no describen el producto. Las pruebas de marcadores `PruebasAltasEnPanel` siguen activas. `EntradaPerfil.soloNegocio` se mantiene porque lo usa el panel «Mi negocio».
- Decisiones revisadas y mantenidas: **Oculto prevalece** con tres negativos que superen a los positivos, para que también se pueda ocultar un sitio publicado por una cuenta fiable; en empate queda confirmado. **Punteros privados `sitioId`** necesarios para ligar cada incremento a un único sitio e impedir varias altas por un solo cupo. **Premio para negocios** porque el derecho al premio pertenece al creador de cualquier tipo de cuenta; exactos 25 monedas/30 XP, sin sumar aportes ni modificar reputación, solo al confirmar por votos y una vez.
- Verificación de esta revisión: no se abre ni ejecuta Unity, por petición del usuario. Compilan Aplicación, Firebase, UI, Arranque y el ensamblado completo EditMode usando Roslyn directamente y las referencias locales de Unity. Único aviso de compilación: `AndroidPlatformIconKind.Legacy` obsoleto en una prueba existente. Pendiente ejecución de la suite filtrada por el usuario. Sin cambios en reglas de Firestore en esta revisión; sin commits.
