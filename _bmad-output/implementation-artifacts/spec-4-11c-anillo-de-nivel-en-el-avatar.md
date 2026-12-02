---
title: 'Historia 4.11, parte 3: anillo de nivel en el avatar'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: 'd57e4158e7b775616329777415f6a9c597c12cf5'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El nivel y la XP (4.11a) solo se ven un momento en la pantalla de recompensa (4.11b); el avatar no los muestra (FR49, UX-DR12).

**Approach:** El avatar de la cápsula del buscador y el del perfil llevan un anillo con el progreso de XP del nivel (`Nivel.Progreso / Total`) y una insignia con el número de nivel; se repintan con `ServicioProgreso.Cambiado`. Solo para clientes con sesión.

## Boundaries & Constraints

**Decisiones (02/12, usuario):** 1) la 4.11 se parte en lógica (4.11a), pantalla de recompensa (4.11b) y anillo (esta); 2) maqueta https://claude.ai/artifact/LGiw5rzFTRE5UNUGcrUHqL, **opción A**: el anillo rodea la foto o la inicial (que se encogen un poco dentro del mismo tamaño) y el número de nivel va en una insignia redonda `accent` con borde `surface`, abajo a la derecha (18 dp en la cápsula, 24 dp en el perfil), en cápsula y perfil.

**Always:**
- Anillo de color `accent` sobre pista `border`, empieza arriba y gira en sentido horario; dibujado con Painter2D (patrón `MarcadorPosicion`/`EstrellaValoracion`, colores de estilos resueltos), en claro y oscuro.
- El avatar sigue midiendo lo mismo (cápsula 40 dp, zona táctil 48 dp; perfil 64 dp): el anillo va dentro de ese tamaño.
- Sin sesión, sin tipo o con cuenta de negocio: avatar como hoy, sin anillo ni nivel.
- Al ganar XP con el anillo a la vista, avanza en 0,6 s; si sube de nivel, se llena, cambia el número y vuelve a empezar desde 0. Con «reducir animaciones», salta al valor final.
- Perfil: bajo el nombre, la línea «Nivel {N} · {progreso}/150 XP».
- TalkBack: el avatar de la cápsula añade «nivel {N}» a lo que dice hoy; la cabecera del perfil añade «Nivel {N}, {progreso} de 150 puntos de experiencia».
- Textos nuevos en `Textos_es-ES.asset` + `Textos Shared Data.asset` + `ClavesTexto` + `PrepararInterfaz.TextosEs`; letra al 200 % sin solapes.

**Never:** fiabilidad, insignias de logros ni tienda (épica 5); tocar `ServicioProgreso`, `Nivel` ni reglas; cambiar el tamaño del avatar o de la cápsula.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Cliente | XP 93 | Nivel 1, anillo al 62 % | N/A |
| Nivel alto | XP 543 | Nivel 4, anillo al 62 % | N/A |
| Gana XP | 93 → 108 | Anillo avanza a 72 % en 0,6 s | N/A |
| Sube de nivel | 140 → 155 | Llena, «2», empieza de 0 a 3 % | N/A |
| Reducir animaciones | 93 → 108 | Salta a 72 % sin animar | N/A |
| Sin sesión / negocio | — | Avatar de hoy, sin anillo | N/A |
| Perfil | XP 543 | Anillo + «Nivel 4 · 93/150 XP» | N/A |
| TalkBack | XP 543 | Cápsula «…, nivel 4»; perfil «Nivel 4, 93 de 150 puntos de experiencia» | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/UI/HojaBuscador.cs` l.225-245 (`Avatar`, `Inicial`, `FotoAvatar`, `ZonaAvatar`), `PonerSesion` l.676, `PonerFoto` l.684, `PintarAvatar` l.693-705 (`buscador__avatar--sesion`). Añadir el anillo y la insignia aquí (la insignia sobresale del círculo: que no la recorte la cápsula ni la zona táctil), con un método `PonerNivel(Nivel?, bool sinAnimar)`.
- `Scripts/UI/PantallaPerfil.cs` l.189-191 (`Avatar`, `Inicial`, `FotoAvatar`), `Actualizar()` l.445-471, `TextoCabecera` l.521 (TalkBack). Añadir anillo y la línea de nivel.
- Nuevo `Scripts/UI/AnilloNivel.cs` (VisualElement con `generateVisualContent`; ángulos en grados con -90 arriba, como `MarcadorPosicion.cs:190-204`; colores por `CustomStyleProperty` como `SombraSuave.cs:24-49`; animación con `schedule.Execute(...).Every(16)` como `PantallaRecompensa`).
- `Scripts/UI/PantallaMapa.cs` l.465-480 (suscripciones de `SesionCambiada`/`TipoCambiado`), `AlCambiarSesion` l.580-588, TalkBack del avatar l.477 (`ClavesTexto.CuentaAvatar`, valor `Usuario.Identidad`). Suscribir `cuentas.Progreso.Cambiado` (lo crea `Arranque`; puede ser nulo en pruebas) y pasar `AnimacionesQuitadas`.
- `Scripts/UI/PantallaMapaPerfil.cs` `CrearPerfil` l.39 / `OlvidarPerfil` l.48: misma suscripción para el perfil.
- Dominio: `Nivel.De(xp)` (`Numero`, `Progreso`, `Total`); `ServicioProgreso` (`Xp`, `Nivel`, `Cambiado`); `ServicioCuentas.EsCliente`.
- Estilos: `UI/PantallaMapa.uss` l.1230-1272 (cápsula, `--avatar` 40), l.3300 (perfil, `overflow: hidden`: el anillo no debe quedar recortado), `Estilos/Tokens.uss` l.201-203, 248.
- Capturas `CapturaPruebas.cs`: `Cuenta()` l.2581 (`cuenta-sesion*`) y `Perfil()` l.2912 (`perfil*`): poner XP en la cuenta de captura (p. ej. 543) y añadir `avatar-nivel(-oscuro, -200)`.
- Pruebas: nuevas en `PruebasAnilloNivel.cs` (anillo puro y en panel); revisar `PruebasBuscador.cs:447`, `PruebasCuentas.cs:274, 726-887` (etiqueta del avatar), `PruebasPerfil.cs:107, 142, 1110` (avatar 64, zonas 48).

## Tasks & Acceptance

**Execution:**
- [x] `AnilloNivel` + estilos claro/oscuro.
- [x] Cápsula (`HojaBuscador`) y perfil (`PantallaPerfil`) con anillo, número y línea de nivel; `PantallaMapa`/`PantallaMapaPerfil` suscritos al progreso.
- [x] TalkBack de cápsula y perfil; textos nuevos.
- [x] Pruebas `PruebasAnilloNivel` (una por fila de la matriz) y ajustar las existentes del avatar.
- [x] Capturas `Cuenta` y `Perfil` con nivel.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y nada del buscador, cuentas ni perfil se rompe.
- Dada la captura `-solo Cuenta,Perfil`, cuando se revisa, entonces el anillo se ve bien en claro, oscuro y 200 %, sin recortes ni solapes.

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | La animación vuelve a empezar si llega el mismo destino a mitad (blind, edge) | medium | `Poner` con `objetivo == hasta > actual` reinicia `inicio`; `Cambiado` salta también con cambios de monedas o ajustes | patch |
| 2 | `SeguirProgresoAvatar` dos veces por cada `TipoCambiado` (blind) | low | Suscrito directo y también llamado desde el manejador de sesión; quitar la suscripción sobrante | patch |
| 3 | La captura comprueba el nivel con `Progreso != null` en vez de `NivelCuenta` (blind, edge) | low | Negocio o sin tipo darían un error falso; corrección directa | patch |
| 4 | El valor de TalkBack del avatar no se lee del nodo en ninguna prueba (verification) | medium | Las pruebas llaman a `ValorAvatar()`; quitar `RefrescarEtiqueta` no rompe nada | patch |
| 5 | El perfil abierto no se prueba al ganar XP (verification) | medium | Borrar el bloque `vistaPerfil` de `PintarNivelAvatar` no rompe nada | patch |
| 6 | «Reducir animaciones» no se prueba desde la pantalla (verification, blind) | medium | Forzar `sinAnimar = false` no rompe nada | patch |
| 7 | Las pruebas de la insignia al 200 % no miran el tamaño de letra (verification) | medium | Alto fijo por USS y anclada a la derecha; quitar `ClaseFija` no rompe nada | patch |
| 8 | Sin prueba del caso «sin tipo» (blind) | low | El `TestCase` solo tiene «negocio»; añadir el caso | patch |
| 9 | Comentarios desfasados (`HuecoProgreso`, `{0}` de `NivelAvatar`) (blind) | low | Corrección directa | patch |
| 10 | Cambio directo entre dos cuentas anima el anillo (blind, edge) | maybe-false | `ServicioProgreso` pone 0 al cambiar de sesión y eso hace saltar; habría que probar un cambio sin pasar por 0 | rechazado (solo low) |
| 11 | La primera ganancia desde 0 XP no se anima (blind) | low | Pasa una sola vez por cliente; arreglarlo pide una marca nueva de «cargado» | rechazado |
| 12 | Insignia de nivel 100+ se ensancha (blind, edge) | low | «10» cabe en 18 dp; nivel 100 = 15.000 XP | rechazado |
| 13 | Espera de 3,3 s de la captura frágil (blind) | low | Solo la captura de PC | rechazado |
| 14 | Huecos menores en las pruebas de panel (anillo del perfil, pista, escala) (blind) | low | Cubiertos por la captura `-solo Cuenta,Perfil` | rechazado |
| 15 | `PantallaBienvenida.Ver` usado desde el perfil (blind) | low | Ayudante común ya usado en otras pantallas; sin daño | rechazado |
| 16 | Contraste del borde de la insignia sobre cristal (blind) | low | Borde decorativo; el número va sobre `accent` con `accent-ink` | rechazado |
| 17 | `.meta` sin añadir (blind) | false | Se añaden en el commit | rechazado |
| 18 | CLAUDE.md, memoria y sprint sin actualizar (blind) | low | Al cerrar la historia | defer (cierre) |
| 19 | Arreglo de la captura (tema de la pasada anterior) dentro del diff (blind) | low | Necesario para que `cuenta-sesion-oscuro` salga oscura | rechazado |
| 20 | Pérdida de precisión con XP enorme en float (edge) | false | float es exacto hasta 16 millones | rechazado |
| 21 | `Progreso` sustituido sin aviso (edge) | false | `Arranque` lo crea una vez y la sesión llama a `SeguirProgresoAvatar` | rechazado |
| 22 | La animación corre con la cápsula oculta (edge) | low | Al volver se ve el valor final | rechazado |

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasAnilloNivel|PruebasBuscador|PruebasCuentas|PruebasPerfil|PruebasTipoCuenta|PruebasArranque"` -- expected: todo en verde.
- Build de PC y `PriceMap.exe -captura <carpeta> -solo Cuenta,Perfil` -- expected: capturas correctas.
