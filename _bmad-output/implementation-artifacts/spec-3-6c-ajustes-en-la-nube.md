---
title: 'Historia 3.6, parte 3: ajustes en la nube'
type: 'feature'
created: '2026-11-26'
status: 'done'
route: 'dispatch'
baseline_commit: 'df6e73818fd580124eb0098fe66c659ae0263b16'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Los ajustes (3.5b) solo viven en el móvil: al entrar con la misma cuenta en otro móvil hay que volver a elegirlos (FR17, «progreso en la nube»).

**Approach:** Con sesión, cada ajuste se guarda también en el campo `ajustes` de `usuarios/<uid>` (por clave, con merge) y se sigue escuchando: al entrar en un móvil, y cuando cambian desde otro, la nube manda y se aplican al momento. **Decidido (usuario, 26/11/2026):** viajan los cuatro ajustes (también «reducir animaciones»); spec entero (~1.750 tokens), sin partir. Si la cuenta no tiene `ajustes` (o le falta alguna clave) cuando el servidor confirma el tipo, se suben las que tenga el móvil. Al cerrar sesión, el móvil se queda con los ajustes que tenía.

## Boundaries & Constraints

**Always:**
- Mapa `ajustes` con claves fijas: `tema` (`sistema`/`claro`/`oscuro`), `voz` (`todo`/`importante`/`nada`), `viajeModo` (`coche`/`pie`), `animacionesReducir` (`sistema`/`si`/`no`). Se escribe solo la clave que cambia (`{ajustes: {tema: 'oscuro'}}`), nunca el mapa entero ni otros campos.
- Solo se escribe cuando el servidor confirma que el documento tiene tipo (después de `Elegir` o de leerlo): antes, la creación sin tipo la rechazan las reglas.
- Lo que llega de la nube se aplica a `ServicioTema`, `ServicioVoz` y `ServicioAjustes` y se guarda en el móvil, **sin volver a subirlo**; una clave ausente o con valor desconocido no cambia nada.
- Sin conexión: el cambio se ve al momento y se sube después (caché de Firestore).
- Sin sesión: todo como hoy (solo en el móvil).
- **Reglas:** en `usuarios/{uid}` (crear y actualizar), si hay `ajustes`: es un mapa, `keys().hasOnly([...las cuatro])` y cada valor de su lista. Pruebas en el emulador.
- Borrar la cuenta ya borra el documento (y con él los ajustes); si el borrado falla y se restaura el tipo, se vuelven a subir los ajustes del móvil.

**Never:** sincronizar el filtro de precios, la bienvenida, `cuenta.ofrecida` ni el idioma; hora de cambio por ajuste o resolución de conflictos más allá de «la nube manda»; cambios visuales en Ajustes.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Cambiar con sesión | Tema → Oscuro en Ajustes | Escribe `{ajustes: {tema: 'oscuro'}}`; nada más cambia en el documento | Fallo de escritura: el cambio local se queda |
| Otro móvil | Entra la misma cuenta con `ajustes.voz = 'nada'` y el móvil en «todo» | Voz «nada» al momento y guardada en el móvil; no se escribe nada | — |
| Cambio desde otro móvil | Llega `ajustes.viajeModo = 'pie'` con la app abierta | Ficha y «Cómo llegar» pasan a A pie | — |
| Valor raro | `ajustes.tema = 'rosa'` o clave desconocida | Se ignora | — |
| Antes del tipo | Cuenta nueva aún eligiendo tipo, cambia el tema | Solo en el móvil; se sube al tener tipo (la nube está vacía) | — |
| Regla | `ajustes` con clave extra, valor fuera de lista o no mapa | Denegado (emulador) | — |

</frozen-after-approval>

## Code Map

- `Aplicacion/ServicioCuentas.cs` -- `SeguirTipo` (L376-393) escucha `usuarios/<uid>`; `AlLeerUsuario` (L395-428) recibe el documento entero pero sale en L407 si ya hay tipo: los `ajustes` hay que leerlos antes de ese `return`. `Elegir` (L118-126), `CerrarSesion` (L466), `Restaurar` (L572-576, solo reescribe el tipo). Exponer el mapa `ajustes` y un evento (o escuchar aparte en el servicio nuevo); no mezclar la lógica de ajustes en `ServicioCuentas`.
- Nuevo `Aplicacion/ServicioAjustesNube.cs` -- une cuentas + almacén con los tres servicios: sube al cambiar (eventos `ServicioTema.PreferenciaCambiada`, `ServicioVoz.ModoCambiado`, `ServicioAjustes.Cambiado`) y aplica lo que llega; bandera para no volver a subir lo aplicado.
- `Aplicacion/ServicioTema.cs` (`ClavePreferencia "tema"` L12, `Elegir` L53), `Aplicacion/ServicioVoz.cs` (`"voz"` L15, `Elegir` L60), `Aplicacion/ServicioAjustes.cs` (`"viaje.modo"` L16, `"animaciones.reducir"` L17, `ElegirModoViaje` L39, `ElegirReducir` L47): hoy solo leen al crearse; si hace falta, un `Aplicar(valor)` que cambie y guarde en el móvil igual que `Elegir`. Valores en `Dominio/ReglaTema.cs` (L6-8, `AClave` L31) y `Dominio/ReglaVoz.cs` (L133-138).
- `IAlmacen.Escribir` ya junta mapas anidados (`AlmacenEnMemoria.Juntar` L131, Firestore `MergeAll`): `{ajustes: {tema: x}}` no pisa las otras claves.
- `Arranque/Arranque.cs` -- tema L47, ajustes L64, cuentas L68, voz L96, `Componer` L97: crear `ServicioAjustesNube` después de los cuatro.
- `firebase/firestore.rules` L30-46 (`creacionValida`, create/update de `usuarios/{uid}`) y `firebase/pruebas/reglas.test.js` (sección L81-185). Ojo: `SUBCOLECCIONES` (L22) usa «ajustes» como nombre de subcolección de prueba; no tiene que ver.
- Pruebas: `PruebasCuentasTipo.cs` (`partial class PruebasCuentas`: `ConAlmacen` L86, `AlmacenGuion` L23-80 con `Avisar(delMovil, campos)`), `PruebasAjustes.cs` (clase propia, `Preferencias` L34, `Abrir` L157). Las pruebas nuevas van en `PruebasCuentas` (parcial, archivo `PruebasAjustesNube.cs`).

## Tasks & Acceptance

**Execution:**
- [x] `ServicioAjustesNube` + lectura de `ajustes` en `ServicioCuentas` + `Aplicar` en tema/voz/ajustes -- subir, aplicar, no rebotar.
- [x] `Arranque` -- componerlo.
- [x] Reglas y pruebas del emulador -- forma de `ajustes`.
- [x] `PruebasAjustesNube.cs` -- matriz con `AlmacenEnMemoria`/`AlmacenGuion` y `CuentasFalsas`, y una prueba de panel: entrar con `ajustes.tema = 'oscuro'` pone el mapa en oscuro.

**Acceptance Criteria:**
- Dado un móvil con la cuenta y el tema Oscuro guardado en la nube, cuando se entra en otro móvil, entonces la app pasa a oscuro sin tocar nada.
- Dadas las pruebas de la épica 3 y las reglas, cuando se ejecutan, entonces pasan todas.

## Implementation Notes

- `ServicioAjustesNube` escucha `usuarios/<uid>` por su cuenta (no toca `AlLeerUsuario`), solo con sesión y `Tipo` sabido. Sin `Aplicar` nuevo: aplica con los `Elegir` de siempre bajo una bandera `aplicando` que corta la subida (solo si el valor cambia).
- Rellenar claves que faltan: solo con una lectura del servidor (`DelMovil` falso) de un documento con tipo válido; la copia del móvil se aplica pero no rellena.
- `ServicioCuentas.AjustesDelMovil` (interno, lo pone el servicio nuevo) y `ConAjustesNube`: `Restaurar` incluye el mapa `ajustes` (las reglas lo dejan al crear).
- Se compone en `Arranque.Componer` tras `tema.Iniciar()`, si hay almacén y `ServicioAjustes`.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Subir lo que falta se repite sin fin si el servidor rechaza la escritura | medium | `AlLeer` sube en cada foto del servidor; con `MetadataChanges.Include`, un rechazo devuelve una foto sin las claves y se vuelve a escribir | patch |
| 2 | Una clave rara ya guardada bloquea toda escritura de `ajustes` (las reglas miran el mapa entero) | low | Solo editando a mano; el bucle lo corta el 1 | rechazado |
| 3 | Cambio hecho mientras se borra la cuenta se pierde si el borrado falla sin `Restaurar` | low | Hace falta cambiar un ajuste durante el borrado | rechazado |
| 4 | Tipo de la copia del móvil con el documento ya borrado en el servidor | low | La escritura la rechazan las reglas y solo queda en el registro | rechazado |
| 5 | Tras un error de la escucha, `Siguiendo` sigue true con la escucha muerta | low | Solo con errores de permisos; vuelve al cambiar de sesión | rechazado |
| 6 | Segundo `ServicioAjustesNube` sobre las mismas cuentas duplica subidas | low | `Arranque` lo evita; el constructor no; una línea | patch |
| 7 | `Componer` otra vez con servicios nuevos | false | `Componer` se llama una vez; `ConAjustesNube` lo evita | rechazado |
| 8 | Sin conexión las tareas quedan pendientes sin registro | low | Es lo esperado con la cola de Firestore | rechazado |
| 9 | Dos escuchas del mismo documento por sesión | false | El spec permite escuchar aparte; no hay daño | rechazado |
| 10 | Valores raros en la nube no se reparan | false | El spec dice que se ignoran | rechazado |
| 11 | Listas de valores repetidas en varios sitios | low | Mantenimiento; sin daño concreto | rechazado |
| 12 | `Nube_SinTipoEnElServidor_NoSubeNada` no prueba un documento sin tipo | gap | Solo llega al caso de documento inexistente | patch |
| 13 | Reglas sin prueba de crear como cliente con `ajustes` (lo que hace `Restaurar`) ni de otro usuario escribiendo `ajustes` | gap | La única prueba de crear con ajustes es de negocio | patch |
| 14 | Guardas sin prueba (borrando, error de lectura, otra sesión en el aviso) | low | Ramas de defensa | rechazado |
| 15 | Al entrar, la nube pisa lo cambiado sin sesión | false | Decidido: «la nube manda» | rechazado |
| 16 | El aviso de privacidad dice que los ajustes solo están en el móvil y que la cuenta solo guarda correo, nombre y foto | medium | Desde la 3.6 favoritos y ajustes van a la cuenta (`docs/diseno/bienvenida/textos.md` L32) | patch |
| 17 | Docs y mapa del proyecto sin actualizar | false | Se hace al cerrar | rechazado |
| 18 | `Componer` sin probar que pasa `voz` | gap | Un argumento; la voz está probada en el servicio | defer |

## Verification

**Commands:**
- Solo épica 3: `-testFilter "PruebasCuentas|PruebasTipoCuenta|PruebasBienvenida|PruebasFirebase|PruebasArranque|PruebasPerfil|PruebasAjustes|PruebasTema|PruebasVoz"` (las de favoritos y ajustes en la nube son parcial de `PruebasCuentas`); nada de suite entera ni APK.
- `cd firebase/pruebas && npm ci && npm test` (en PowerShell; puerto 8080 libre).
- `CompilarPcPruebas` (`-buildTarget Win64`) y captura `-solo Ajustes`; sin errores.
