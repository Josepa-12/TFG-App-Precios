---
title: 'Historia 8.1c: hoja de reclamar mi local'
type: 'feature'
created: '2026-12-03'
status: 'done'
baseline_commit: '7e888a2a079d106556d8ca88ffa3c80d52e8e337'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1b-servicio-de-propiedad-y-correo-verificado.md'
  - '{project-root}/docs/diseno/negocio/maqueta.html'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Con `ServicioNegocio` hecho (8.1b), el dueño no tiene dónde reclamar su local en la app (FR10, FR43, UX-DR16).

**Approach:** Maqueta aprobada, **opción A** (usuario, 03/12; `docs/diseno/negocio/maqueta.html`, https://claude.ai/artifact/3wMTKe4GP4r54wv2T2iTjt). Un enlace «¿Es tu negocio? Reclámalo» al pie de la ficha abre la hoja modal «Reclamar», que muestra el resultado de `ServicioNegocio` en los estados de la maqueta. Solo pantalla y textos: la lógica ya existe.

## Boundaries & Constraints

**Always:**
- **Enlace al pie de la ficha** (`FichaLugar`, `ficha-negocio`, zona táctil de 44 dp, borde superior): solo en fichas de lugar no público (`!Lugar.Publico`), nunca en punto libre ni calle. Se oculta si la propiedad del lugar es verificada (de cualquiera) o pendiente tuya; con pendiente tuya sale en la cabecera la pastilla «Tu solicitud está en revisión» (`ficha-negocio-estado`, como «En revisión» de la 7.2). `ServicioNegocio.De(lugarId)` se lee al abrir la ficha y al cambiar de sesión; si falla o no hay sesión, el enlace sale igual (y sin sesión pide cuenta).
- **Flujo** (parcial `PantallaMapaNegocio`, hoja `HojaReclamar`, modal como `HojaAvisar`: `hueco-negocio` junto a `hueco-avisar`, TalkBack modal con foco al título, Atrás cierra): tocar → `ExigirCuenta` → según cuenta:
  - **Cliente:** «Hace falta una cuenta de negocio» con «Cerrar sesión» (`CerrarSesion`) y «Ahora no».
  - **Negocio:** «Reclamar {nombre}» con el correo de la cuenta; «Reclamar este local» → `cuentas.Recargar` si el correo no está verificado y `Reclamar` → resultado.
- **Resultados:** `Verificada` → «¡Listo! Ya puedes gestionar {nombre}.»; `Pendiente(CorreoNoCoincide)` → «Tu correo no coincide», con el contacto enmascarado, «Usar otro correo» y «Esperar la revisión» (cierra); `Pendiente(SinContacto)` → «Solicitud enviada, revisaremos tu solicitud a mano en unos días»; `Pendiente(CorreoSinVerificar)` → «Confirma tu correo»: envía el enlace una vez al entrar (`EnviarVerificacion`), «Ya lo he verificado» (`Recargar` y `Promover`, vuelve a mostrar el resultado) y «Reenviar enlace»; `YaReclamado` → «Este local ya está reclamado»; `NoPermitido` → cierra; `Fallo(SinConexion)` → «Sin conexión» con «Reintentar»; otro `Fallo` → toast de error y la hoja se queda.
- **Usar otro correo:** campo de correo (`TecladoAndroid.PasarToques`, `ServicioCuentas.CorreoValido`) y «Enviar enlace» → `CambiarCorreo`; luego «Confirma tu correo» con ese correo. `ErroresCuenta.InicioReciente` → toast «Por seguridad, vuelve a entrar con tu cuenta y repite este paso.»; correo inválido, junto al campo.
- Textos nuevos `negocio.*` en español (asset de Localization), nada escrito a mano; `EscalaFuente`, claro/oscuro con tokens, botones de 48 dp, sin cambiar la cabecera de la ficha.
- La cuenta cambia (sesión cerrada, tipo) → la hoja se cierra y la ficha se refresca, como en `AlCambiarSesionAvisos`.

**Never:** sin gestionar precios (8.3), sin aprobación manual en la app, sin cambiar el tipo de cuenta, sin tocar reglas ni `ServicioNegocio` salvo un hueco real (decirlo en las notas).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Enlace visible | Lugar no público sin propiedad | Enlace al pie de la ficha | N/A |
| Enlace oculto | Propiedad verificada, o pendiente tuya | Sin enlace; con pendiente tuya, pastilla en revisión | N/A |
| Punto libre o calle | Ficha de punto | Sin enlace | N/A |
| Sin sesión | Toca el enlace | Pide cuenta y sigue al entrar | N/A |
| Cliente | Cuenta de cliente | Hoja «Hace falta una cuenta de negocio» | N/A |
| Coincide | Negocio verificado, contacto igual | «¡Listo!» | N/A |
| No coincide | Correo distinto | Contacto enmascarado y «Usar otro correo» | N/A |
| Sin verificar | Correo sin verificar | Enlace enviado una vez; «Ya lo he verificado» promueve | Error → toast |
| Ya reclamado | Propiedad de otro | Hoja «ya reclamado» | N/A |
| Sin conexión | `Fallo(SinConexion)` | Hoja «Sin conexión», «Reintentar» | N/A |
| Sesión cambia | Cierra sesión con la hoja abierta | La hoja se cierra | N/A |
| 200 % y TalkBack | Fuente al 200 %, TalkBack | Nada tapado, orden y foco bien | N/A |

</frozen-after-approval>

## Code Map

- Modelo: `UI/HojaAvisar.cs`, `UI/PantallaMapaAvisos.cs` (`CrearAvisos/Olvidar`, `AbrirAvisar`, `Declarar`, `Cerrar`), `UI/FichaLugar.cs` (`BotonAvisar`, `AvisosDisponibles`, `RefrescarAviso`, fila `FilaAvisame`, `EtiquetaRevision` de la 7.2), `UI/PantallaMapa.uxml/.uss` (`hueco-avisar`), `UI/Textos`/`ClavesTexto`, asset `Assets/Localizacion/Textos_es-ES.asset`.
- Servicio: `Aplicacion/ServicioNegocio.cs` (`Reclamar`, `Promover`, `De`, `Mia`), `ResultadoReclamo`, `ServicioCuentas` (`Negocio`, `ExigirCuenta`, `CerrarSesion`, `Recargar`).
- Nuevos: `UI/HojaReclamar.cs`, `UI/PantallaMapaNegocio.cs`, `CapturaPruebasNegocio.cs` (rutina `Negocio`), `PruebasNegocioEnPanel.cs`.
- Tests con huecos: `PruebasFiltro...BajoElVelo` y el orden de huecos (`hueco-preguntas` es lo último).

## Tasks & Acceptance

**Execution:**
- [ ] `FichaLugar` -- enlace al pie, pastilla en revisión, `PedirReclamar`, refresco -- entrada de la hoja
- [ ] `HojaReclamar` + `PantallaMapaNegocio` + uxml/uss + `hueco-negocio` -- hoja, estados y flujo con `ServicioNegocio`
- [ ] Textos `negocio.*` y `ClavesTexto` -- todo el texto en Localization
- [ ] TalkBack (`AccesibilidadPantalla`) -- modal, foco, orden
- [ ] `PruebasNegocioEnPanel`, rutina `Negocio` de captura -- una prueba por fila de la matriz y capturas (ficha con enlace, cada estado, ficha en revisión; claro y oscuro de reclamar y correo distinto; 200 % de correo distinto y ficha en revisión)

**Acceptance Criteria:**
- Dado el filtro `PruebasNegocio|PruebasCuentas|PruebasArranque|PruebasFicha|PruebasAvisos|PruebasFiltro|PruebasBienvenida`, cuando se ejecuta, pasan todas; la captura `-solo Negocio` no tiene solapes.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| Hallazgo | Veredicto | Ruta | Evidencia |
|---|---|---|---|
| Hoja cerrada con la reclamación en vuelo: la ficha seguía con «Reclámalo» | medium | patch | `RefrescarNegocio` antes de comprobar la hoja; prueba nueva |
| `Recargar` sin conexión daba un toast genérico | medium | patch | Ahora paso «Sin conexión» con «Reintentar»; prueba nueva |
| `NoPermitido` cerraba la hoja sin decir nada | low | patch | Toast añadido |
| Campo de correo y error se conservaban al volver | low | patch | Se vacían al entrar y el error se limpia al editar |
| `RefrescarNegocio` (async void) sin try/catch | low | patch | try/catch, fallo = null |
| Abrir otra ficha o cerrarla dejaba la hoja abierta | medium | patch | `CerrarReclamar(false)` en `AbrirFicha`/`CerrarFicha`; dos pruebas |
| Correo inventado de un negocio real en repo público | low | patch | `info@local-de-prueba.es` |
| Pruebas: resumen copiado de la 7.1, `NoPermitido_Cierra` débil, sin summaries en `FichaLugar` | low | patch | Arreglados |
| El enlace parpadea hasta que `De` responde; con fallo de `De` el dueño pendiente lo ve | low | reject | Lo fija el spec («si falla… el enlace sale igual») |
| Enlace sin respuesta con `cuentas == null` | low | reject | En producción siempre hay cuentas (solo PC sin servidor) |
| Hoja de «cliente» con `Tipo` aún null / cierre al llegar el tipo | false | reject | `ExigirCuenta` espera al tipo antes de abrir |
| Contacto enmascarado revela primera letra y dominio | low | reject | Lo fija el spec y la maqueta aprobada |
| `PasarToques(false)` o `ModalNuevo` desequilibrados | false | reject | Mismo patrón que `HojaAvisar`; `PasarToques(false)` es idempotente |
| Comprobaciones de 200 % solo en la captura, no en EditMode | low | defer | El proyecto verifica lo visual con capturas |

## Verification

**Commands:**
- Pruebas EditMode con el filtro anterior (editor cerrado, licencia activa); `PriceMap.exe -captura <carpeta> -solo Negocio` tras `CompilarPcPruebas`.
