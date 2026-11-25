---
title: 'Historia 3.5, parte 2: ajustes de la app'
type: 'feature'
created: '2026-11-25'
status: 'done'
baseline_commit: '96767c88831b00c83cd1e8a40cab1e6b76a74852'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-3-5-perfil-y-ajustes.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No hay ajustes (FR58, UX-DR19): el tema no puede volver a seguir al sistema, no se elige el modo de viaje ni la voz fuera de una ruta, los permisos rechazados no se explican después y no hay «Reducir animaciones» propio.

**Approach:** Fila «Ajustes de la app» en el perfil (con y sin cuenta) que abre la pantalla Ajustes con siete secciones en el orden de FR58, guardadas en `IPreferencias` (a la nube en la 3.6). **Decidido (usuario, 25/11/2026):** spec entero, sin partir; maqueta A aprobada (https://claude.ai/artifact/JiruhBHqGDehcDJ6KVg7Ub): una sola pantalla «‹ Ajustes» con todo a la vista, una tarjeta por sección y sus opciones en segmentados de dos o tres; el aviso de privacidad es la única subpantalla.

## Boundaries & Constraints

**Always:**
- **Apariencia:** tema Sistema/Claro/Oscuro; Sistema sigue al móvil también al volver a la app. El botón sol/luna fuerza el contrario del actual (y Ajustes lo refleja).
- **Navegación y voz:** modo por defecto Coche/A pie (lo usan la ficha y «Cómo llegar» al abrirse) e indicaciones por voz Todo/Lo importante/Nada (`ServicioVoz.Elegir`).
- **Notificaciones** y **Privacidad y ubicación:** estado del permiso en palabras; sin permiso, botón que pregunta si Android aún puede y si no abre los ajustes del móvil. Privacidad: «Aviso de privacidad» abre el aviso completo de la 3.1 (mismos textos) sin pasar por la bienvenida; hueco reservado (sin dibujar) para la evaluación (6.2).
- **Accesibilidad:** «Reducir animaciones» Sistema/Sí/No; con Sí (o Sistema y el móvil sin animaciones) se quita todo lo que hoy quita el ajuste del sistema: transición del buscador, acercamiento al abrir y suavizado de la cámara. Cambia al momento.
- **Idioma:** «Español» (único) y «Más idiomas próximamente», sin control. **Ayuda:** versión de la app y correo de contacto del aviso, seleccionable.
- Secciones registrables (como `EntradaPerfil`) para que otras épicas añadan la suya. Atrás: de Ajustes al perfil y del aviso a Ajustes.
- TalkBack: cada opción con nombre, rol y estado («Oscuro, seleccionado»); modal exclusiva, foco al título. 48 dp, 200 % sin cortes, claro y oscuro, textos `es-ES`.

**Never:** cerrar sesión o borrar cuenta dentro de Ajustes (ya están en el perfil); ajustes en la nube (3.6); ajustes de épicas futuras.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Abrir | «Ajustes de la app» en el perfil, con o sin cuenta | Las siete secciones en orden |
| Tema oscuro | Oscuro | Mapa e interfaz oscuros; se recuerda al reabrir |
| Tema sistema | Sistema; el móvil cambia a oscuro y se vuelve a la app | Oscuro |
| Botón sol/luna | Con Sistema | Fuerza el contrario; Ajustes marca Claro u Oscuro |
| Modo por defecto | A pie | La ficha y «Cómo llegar» se abren en A pie |
| Voz | Nada | Igual que la fila de voz al navegar |
| Permiso denegado sin poder preguntar | «Activar» | Abre los ajustes del móvil; al volver, el estado al día |
| Reducir animaciones | Sí, con el sistema animado | Buscador sin transición, cámara sin suavizado |
| Aviso | «Aviso de privacidad» | El aviso completo; atrás vuelve a Ajustes |

</frozen-after-approval>

## Code Map

- `Scripts/Dominio/Tema.cs`, `ReglaTema.cs`, `Aplicacion/ServicioTema.cs` (`ClavePreferencia "tema"`, `Iniciar`, `Alternar`) -- añadir la preferencia «sistema» y releer `ITemaSistema.EsOscuro` al volver a la app (como `Arranque` hace con la accesibilidad, l. ~174). Valores guardados «claro»/«oscuro» siguen valiendo.
- `Aplicacion/ServicioVoz.cs` (clave `"voz"`, `Elegir`, `ModoCambiado`) -- reutilizar tal cual.
- `UI/FilaAcciones.cs:25,63` (`Elegido = Coche`), `UI/PantallaMapa.cs:~2135` (`modoOpciones`), `UI/HojaComoLlegar.cs` -- modo inicial desde una preferencia nueva (p. ej. `viaje.modo`).
- `Aplicacion/INotificaciones.cs` (`Estado`, `PuedePedir`, `PedirPermiso`, `Cambiado`) -- añadir abrir los ajustes de la app (`APPLICATION_DETAILS_SETTINGS`, como `UbicacionGps.AbrirAjustes`); `ServicioUbicacion` (`Estado`, `PuedePedirPermiso`, `AbrirAjustes`), `PreguntaPermiso`.
- `UI/PantallaBienvenida.cs:147-156,247` (`PaginaAviso`, `Apartado`), `ClavesTexto.Aviso*` -- sacar el aviso a una vista reutilizable sin depender de `ServicioBienvenida`.
- `UI/PantallaMapa.cs` (`animacionesQuitadas` l. ~102/181/1673-1679/732/2397/2870) -- combinar con la preferencia nueva en un único sitio; nada más cambia de comportamiento.
- `UI/PantallaPerfil.cs` (`EntradaPerfil`, `VistaPerfil`, `Controles()`, `PonerZonaSegura`), `UI/PantallaMapaPerfil.cs` (`RegistrarEntradaPerfil`, registro TalkBack l. ~72-83) -- molde de pantalla completa y fila nueva con `sinCuenta: true`.
- Versión: `Application.version` (`bundleVersion 1.0`). Contacto: clave `aviso.correo`.
- `Arranque/CapturaPruebas.cs` -- grupo nuevo `Ajustes` tras `Perfil` (l. ~326-334), guardando y devolviendo las preferencias que toque.

## Tasks & Acceptance

**Execution:**
- [x] Dominio/Aplicación: tema con Sistema y relectura; preferencias de modo de viaje y reducir animaciones; abrir ajustes desde `INotificaciones` (Android y falsos).
- [x] UI: `PantallaAjustes` con secciones registrables, aviso reutilizable, fila en el perfil, efectos en la ficha, «Cómo llegar» y animaciones.
- [x] Textos `es-ES`, TalkBack, pruebas (matriz con falsos y panel del móvil) y capturas `ajustes(-oscuro)`, `ajustes-aviso`, `ajustes-200`.

**Acceptance Criteria:**
- Dado un ajuste cambiado, cuando se cierra y se vuelve a abrir la app, entonces sigue igual.
- Dadas las pruebas de la épica 3, cuando se ejecutan, entonces pasan todas.

## Verification

**Commands:**
- Solo las pruebas de la épica 3 (CLAUDE.md): `-testFilter "PruebasCuentas|PruebasTipoCuenta|PruebasBienvenida|PruebasFirebase|PruebasArranque|PruebasPerfil|PruebasAjustes|PruebasTema"`; nada de suite entera ni APK.
- `CompilarPcPruebas` y captura `-solo Ajustes,Perfil`; sin errores ni cortes.

## Review Triage Log

Revisión del 26/11/2026 (Blind Hunter, Edge Case Hunter, Verification Gap) sobre el diff desde `96767c8`. Pruebas de la épica 3 antes de la revisión: 459/459.

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | `ReleerSistema` corre en `Inicializar` (vía `CrearBuscador` → `LeerAccesibilidadSistema`, `PantallaMapa.cs:1689`) antes de `tema.Iniciar()` | medium | `Preferencia` aún vale Sistema por defecto; con el móvil oscuro y «claro» guardado, el mapa se pinta oscuro y luego claro al arrancar (`ServicioTema.cs:60-64`, `Arranque.cs:279-288`) | patch |
| 2 | La captura `Ajustes` devuelve el tema con `tema.Elegir(Claro)` y luego solo reescribe la clave (`CapturaPruebas.cs:3111-3113`) | low | En memoria queda Claro aunque lo guardado fuera «oscuro» o «sistema»; corrección directa | patch |
| 3 | «Versión » sin número si `version` es null | false | `PantallaMapaAjustes.cs:67` siempre pasa `Application.version` (1.0) | rechazado |
| 4 | `Inicializar` dos veces duplica la fila de Ajustes | false | Nada llama dos veces a `Inicializar`; no se ha mostrado un camino | rechazado |
| 5 | `PruebasAjustesEnPanel` no llama a `Olvidar` en el TearDown | low | Las suscripciones quedan vivas entre pruebas; una línea | patch |
| 6 | Ninguna prueba abre la pantalla con «pie»/«si» ya guardados (`PantallaMapaAjustes.cs:45`, `PantallaMapa.cs:191`) | medium | Verification Gap: buscadas `ClaveModoViaje`, `ClaveReducirAnimaciones`, `ModoInicial` en Tests sin resultado; quitar esas líneas no rompe nada; es el criterio «al reabrir sigue igual» | patch |
| 7 | Ninguna prueba comprueba que `Componer` pasa `ajustes` y `notificaciones` (`Arranque.cs:287`) | medium | Verification Gap: solo pruebas de texto; ningún `Componer(` de las pruebas pasa `ajustes:` | patch |
| 8 | TalkBack no se rehace cuando «Activar» aparece o desaparece (`PantallaAjustes.cs:323-328`) | medium | El refresco cambia `display` pero solo avisa `EtiquetaCambiada`, y `RefrescarEtiqueta` (`AccesibilidadPantalla.cs:338`) no mira la visibilidad; el botón oculto sigue en el recorrido | patch |
| 9 | `NotificacionesAndroid.Concedido` ignora las notificaciones apagadas en el sistema | medium | Lógica de la 3.1, anterior a esta historia; Ajustes ahora la enseña | defer |
| 10 | `AbrirAjustes` abre la página general de la app, no la de notificaciones | low | El Code Map del spec pide `APPLICATION_DETAILS_SETTINGS`; funciona | rechazado |
| 11 | Las opciones se leen sin el nombre del ajuste («Sistema, seleccionado» en Tema y en Animaciones) | low | El recorrido lee antes el título de la tarjeta; es el formato pedido en el spec («Oscuro, seleccionado») | rechazado |
| 12 | «Reducir animaciones» no llega a la pantalla de inicio nativa | low | El spec limita el alcance a buscador, acercamiento al abrir y suavizado de cámara | rechazado |
| 13 | El estado con «Activar» no sale en captura ni se mide a 48 dp/200 % | low | Arreglo con más montaje (falsos sin permiso en la captura); poco probable que se rompa | rechazado |
| 14 | Filas de la matriz sin prueba: «Cómo llegar» en A pie, «Activar» de ubicación apagada/bloqueada (abre ajustes) y de notificaciones con `PuedePedir` | medium | Buscadas en `PruebasAjustes.cs`: solo la ficha y no los caminos de «Activar» | patch |
| 15 | Índice de opción ligado al orden del enum (`(PreferenciaTema)i`, `(ModoVoz)i`…) | low | Hoy coinciden; solo se rompería al reordenar un enum | rechazado |
| 16 | `AlCambiarAjustes` llama a todo `LeerAccesibilidadSistema` (bienvenida, tema, ajustes) | low | Efectos idempotentes; sin daño visto | rechazado |
| 17 | CLAUDE.md, memoria del TFG y `sprint-status` sin actualizar | low | Se hace al cerrar la historia (paso 5), no en el código | rechazado (se hace al cerrar) |
| 18 | Fila del perfil con el icono de información en vez de engranaje | low | Cosmético; maqueta A aprobada | rechazado |

**Parches para Codex aplicados** (1, 2, 5, 6, 7, 8, 14). Pruebas de la ?pica 3: **467/467 pasadas**, 0 fallidas y 0 omitidas (26/11/2026; solo el filtro indicado en Verification).
