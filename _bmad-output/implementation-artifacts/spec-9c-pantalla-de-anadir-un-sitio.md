---
title: 'Cambio 6b: pantalla de añadir un sitio que falta'
type: 'feature'
created: '2026-12-06'
status: 'in-review'
route: 'dispatch'
baseline_commit: 'fec3ea9'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-9b-anadir-un-sitio-que-falta.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-2b-pantalla-de-alta-de-un-local.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-7-2-precios-en-revision-que-se-confirman-al-llegar.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La lógica de «añadir un sitio» (6a) no tiene pantalla, y la pantalla de alta de la 8.2b solo la ve un negocio y habla de «mi local».

**Decisiones (usuario, 05/12/2026; maqueta https://claude.ai/artifact/4QtTetNwKNT9YyhPapQbPk, tres pantallas en claro y oscuro):** cuadro «Añadir un sitio» en el buscador sin resultados; pulsación larga en el mapa ofrece «Añadir un sitio aquí»; formulario con aviso de duplicado «¿Es este?», nota «El sitio no será tuyo» y el límite del día; ficha «Sin confirmar» con «Sí existe / No existe» y el enlace «¿Es tu negocio? Reclámalo»; marcador con borde discontinuo. **Usuario (06/12): la etiqueta «Sin confirmar» lleva la forma de las demás etiquetas**: la de la app es `EtiquetaRevision` (chip de icono + texto, zona táctil de 44 dp, explicación al tocarla).

**Approach:** `HojaAlta`/`PantallaMapaAlta` se convierten en «Añadir un sitio» para cualquier cuenta con sesión (sin correo, sin entrada `soloNegocio`). La ficha muestra el estado con la `EtiquetaRevision` ya existente en `ficha__cierre` (`EstadoNegocio`), más una fila de voto.

## Boundaries & Constraints

**Always:**
- Textos `sitio.*` en `ClavesTexto`/`PrepararInterfaz`; colores solo con tokens de `Tokens.uss` (`--color-aviso*` para sin confirmar). TalkBack, Atrás, teclado (`TecladoAndroid.PasarToques`) y 200 % de fuente como `HojaAlta`.
- **Etiqueta:** `EtiquetaRevision` con el icono de aviso (`IconoAviso`), texto «Sin confirmar», colores `--color-aviso*`, igual que «En revisión» y «Pendiente de verificar»; al tocarla, explicación («Aún no lo han confirmado otras personas…»). Confirmado: sin etiqueta. Se retira «Pendiente de verificar» de las altas (ya no hay propiedad pendiente).
- **Votos:** fila bajo la etiqueta con dos botones de la forma de `BotonModo`/`OpcionPrecios` («Sí existe» / «No existe»); exige sesión (`ExigirCuenta`); tras votar se sustituye por «Gracias, ya votaste» (sin deshacer); el creador no ve la fila («Lo añadiste tú»). Toast de rechazo.
- **Entradas:** (1) cuadro en el buscador sin resultados (y con resultados al pie, como «Ir a este punto»); (2) `IMapa.PulsacionLarga` ofrece «Añadir un sitio aquí» con ese punto (como el punto libre 2.5); (3) fila «Añadir un sitio» en el perfil para todos (sustituye a «Dar de alta mi local»). Con tope, el cuadro dice «Hoy ya añadiste 5 sitios».
- **Formulario:** nombre (3–60, contador), tipo (los 29 agrupados), ubicación (tres vías de la 8.2b), dirección (≤ 200). Al fijar el punto, `ReglaSitio.Parecidos` muestra «¿Es este? · a 18 m» con «Ver ficha» y «No, es otro»; sin duplicados, nota «El sitio no será tuyo. Si eres el dueño podrás reclamarlo» y «Hoy puedes añadir N sitios más».
- **Resultado de `Crear`:** `Creada`/`EnCola` → cierra la hoja, el mapa va al sitio y abre su ficha; cuenta Nueva → toast «Queda sin confirmar hasta que dos personas lo confirmen»; Fiable/Experta → «Sitio añadido». `TopeDiario`/`TopeTotal`/`FueraDeZona`/`Fallo` con mensaje propio y «Reintentar». `Rechazada` → toast.
- **Marcador:** borde discontinuo y un punto ámbar mientras `SinConfirmar` (`MarcadorLugar`); sin precio; los ocultos no salen en el mapa, el buscador ni los favoritos.
- **Reclamar:** el enlace «¿Es tu negocio?» sigue; en un sitio sin contacto sembrado lleva al paso `SinContacto` de la 8.1c.

**Never:** sin editar ni borrar el sitio, sin fotos, sin mostrar quién lo añadió, sin tocar reglas ni `ServicioSitios`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Buscar sin resultados | «zzz» | Cuadro «¿No encuentras el sitio? Añadir un sitio» |
| Pulsación larga | Punto del mapa | Opción «Añadir un sitio aquí» con ese punto |
| Duplicado | Punto a 18 m de «Bar Pepe» | «¿Es este?»; «Ver ficha» abre la existente; «No, es otro» deja seguir |
| Cuenta Nueva crea | Nombre y tipo válidos | Ficha con la etiqueta «Sin confirmar» y toast de espera |
| Cuenta Fiable crea | `aportes ≥ 5` | Ficha sin etiqueta |
| Ficha ajena sin confirmar | Otra cuenta | Etiqueta + «Sí existe / No existe» |
| Tocar la etiqueta | Cualquiera | Explicación breve, como «En revisión» |
| Votar | Pulsa «Sí existe» | «Gracias, ya votaste»; el estado se actualiza solo |
| Ficha propia | Creador | Etiqueta, sin botones de voto |
| Sin sesión | Votar o crear | Hoja de cuenta (`ExigirCuenta`) y vuelve |
| Tope | Sexto del día | «Hoy ya añadiste 5 sitios» |
| Fuente 200 % | Escala grande | Chip y fila de voto se parten sin solapar |

</frozen-after-approval>

## Code Map

- Modelo: `UI/HojaAlta.cs`+`PantallaMapaAlta.cs` (formulario, `EligiendoLocal`, `ChinchetaPunto`), `UI/EtiquetaRevision.cs` (+ `IconoAviso`), `FichaLugar.EstadoNegocio/RefrescarNegocio/RevisionDe/Explicacion`, `PantallaMapaNegocio`, `PantallaMapaAportes`, `FilaPerfil/EntradaPerfil` (quitar `soloNegocio` de la fila), buscador (`SeccionFavoritos` como modelo de sección), `MarcadorLugar.CambiarResumen`, `Textos`/`ClavesTexto`.
- Mockup: https://claude.ai/artifact/4QtTetNwKNT9YyhPapQbPk (adaptar su «Sin confirmar» a la `EtiquetaRevision`).
- Tests: `PruebasAltaEnPanel` → `PruebasSitiosEnPanel`; captura de PC, rutina `Sitios` en `CapturaPruebasSitios.cs` (claro, oscuro y 200 %).

## Tasks & Acceptance

**Execution:**
- [ ] Hoja «Añadir un sitio» (para cualquier cuenta) y entradas: buscador, pulsación larga, perfil
- [ ] Aviso de duplicados «¿Es este?» y límite del día en el formulario
- [ ] Ficha: `EtiquetaRevision` «Sin confirmar» con explicación, fila «Sí / No existe», marcador discontinuo
- [ ] Textos `sitio.*`, TalkBack, 200 %, pruebas y captura

**Acceptance Criteria:**
- Dada la suite filtrada (`PruebasSitiosEnPanel|PruebasAltaEnPanel|PruebasNegocioEnPanel|PruebasFicha|PruebasMarcadores|PruebasBuscador|PruebasArranque|PruebasFiltro`) y la captura `-solo Sitios`, cuando se ejecutan, entonces cada fila de la matriz pasa y la etiqueta es un `EtiquetaRevision`.

## Spec Change Log

- 06/12/2026: borrador. La etiqueta de la maqueta (rectángulo ámbar propio) se sustituye por la `EtiquetaRevision` de la app, por petición del usuario.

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
- Pruebas EditMode con el filtro de arriba; captura de PC `-solo Sitios`; maqueta al cerrar con las capturas reales.
