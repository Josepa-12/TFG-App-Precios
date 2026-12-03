---
title: 'Historia 8.2b: pantalla de dar de alta un local nuevo'
type: 'feature'
created: '2026-12-03'
status: 'done'
route: 'dispatch'
baseline_commit: '9818e285e4b9957f38ff7dfb5e5c64f7b7049029'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1c-hoja-de-reclamar-mi-local.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La lógica del alta (8.2a: `ServicioAltas`, `ReglaAlta`, reglas) existe pero nadie puede usarla: falta la pantalla (FR44).

**Decisiones (usuario, 03/12/2026, maqueta https://claude.ai/artifact/THTP6uk7XBqC4qPQompv2Z):** formulario **A** (una hoja con desplazamiento y todos los campos); al terminar, **A** (se cierra la hoja, el mapa va al local y abre su ficha con la etiqueta).

**Approach:** Hoja de alta para cuentas de negocio, abierta desde una fila «Dar de alta mi local» del perfil. Pide nombre, tipo, ubicación, dirección y correo, valida con `ReglaAlta.Validar` y llama a `ServicioAltas.Crear`. Al acabar, el mapa muestra el local y su ficha lleva la etiqueta de pendiente.

## Boundaries & Constraints

**Always:**
- Maqueta aprobada antes de implementar (Artifact). Textos `alta.*` en `ClavesTexto`/`PrepararInterfaz`. TalkBack, Atrás de Android, teclado (`TecladoAndroid.PasarToques`) y 200 % de fuente como `HojaReclamar`.
- **Entrada:** fila en el perfil con `EntradaPerfil(soloNegocio: true)` (parámetro nuevo; hoy solo existe `soloCliente`). Solo si `ServicioAltas.Puede`; con `YaDioDeAlta` la fila no sale o dice «Tu local: <nombre>».
- **Campos:** nombre (contador 60), tipo (29, agrupados Servicio local / Hostelería / Ocio), ubicación, dirección (≤ 200), correo del local (≤ 120). Error junto a cada campo con `ErrorAlta`, a la vez; nada se borra al fallar.
- **Ubicación:** tres vías: «Usar mi posición» (`ServicioUbicacion.Posicion`; sin permiso, la explicación existente), buscar dirección (`BuscadorDirecciones`, lista propia en el formulario) y «Elegir en el mapa» (modo `EligiendoLocal` como `EligiendoRuta`: la hoja se oculta sin destruirse, un toque en el mapa pone la chincheta `ChinchetaPunto`, botón «Confirmar ubicación» y «Cancelar»). Al fijar un punto, la dirección se rellena con la búsqueda inversa y se puede editar.
- **Fuera de zona:** `ErrorAlta.FueraDeZona` → «La ubicación tiene que estar en Sanlúcar».
- **Resultados de `Crear`:** `Creada`/`EnCola` → cierra la hoja, el mapa se mueve al local y abre su ficha; `TopeAlcanzado` → «Ya diste de alta un local»; `Fallo`/`NoPermitido` → mensaje junto al botón con «Reintentar». `ServicioAltas.Rechazada` → toast «No se pudo dar de alta el local».
- **Ficha:** al abrir un alta, `RefrescarNegocio()`. El dueño ve la etiqueta de 8.1c; el resto, «Pendiente de verificar» (propiedad pendiente de ese lugar, lectura de `propiedad/<id>` con sesión).

**Never:** sin editar ni borrar el local, sin fotos, sin tipos nuevos, sin tocar reglas ni `ServicioAltas`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Alta con posición | Negocio, «Bar Pepe», Bar, «Usar mi posición», correo | Se cierra la hoja, el mapa va al local y abre su ficha con etiqueta |
| Nombre corto / correo mal | «Ba» / «pepe@» | Errores junto a cada campo, todos a la vez |
| Fuera de zona | Punto en Madrid | «La ubicación tiene que estar en Sanlúcar» |
| Sin ubicación | Falta elegir punto | Error junto a la ubicación |
| Elegir en el mapa | Toque en el mapa | Chincheta, dirección inversa rellena, vuelve a la hoja con valores intactos |
| Tope | `YaDioDeAlta` | Sin fila en el perfil (o «Tu local») |
| Cliente | Cuenta cliente | Sin fila |
| Sin conexión | Alta en cola | Ficha ya visible; si luego se rechaza, toast |
| Ficha de alta ajena | Lugar con propiedad pendiente | «Pendiente de verificar» |
| Atrás | Hoja abierta | Cierra la hoja; en «Elegir en el mapa», vuelve a la hoja |

</frozen-after-approval>

## Code Map

- Modelo de la hoja: `UI/HojaReclamar.cs` (velo, `ScrollView`, `TextField` con error, `TecladoAndroid.PasarToques`, `PonerOcupada`) y `UI/PantallaMapaNegocio.cs` (`hueco-negocio`, `Exclusivo`, `ModalNuevo`, `DeclararNegocio`, `Atras` en `PantallaMapa.cs` ~3574). Error con contador: `FormularioCuenta`, `DialogoNombre`.
- Perfil: `PantallaPerfil.cs` `EntradaPerfil` (añadir `soloNegocio`, filtrado ~248), `PantallaMapaTienda.CrearTienda` como ejemplo; hace falta glifo en `GlifoBienvenida`.
- Ubicación: `BuscadorDirecciones`, `IGeocodificador.Inverso`, `ServicioUbicacion.Posicion`, `ChinchetaPunto` (`PantallaMapa.cs` ~329), `EligiendoRuta`/`CerrarComoLlegar` (~2407) como modelo del modo `EligiendoLocal`; la hoja debe conservar sus valores mientras está oculta.
- Altas: `ServicioAltas.Crear(nombre, tipo, posicion, direccion, correo)` → `ResultadoAlta`, `Puede`, `YaDioDeAlta`, `Rechazada`; `ReglaAlta.Validar/Tipos(plantilla)/EnZona`.
- Ficha: `FichaLugar.EstadoNegocio/RefrescarNegocio`, `PantallaMapaNegocio.RefrescarNegocio`; `Propiedad`, `ServicioNegocio.De(id)`.
- Nuevos: `UI/HojaAlta.cs`, `UI/PantallaMapaAlta.cs`, textos `alta.*` (`ClavesTexto.Todas`, `PrepararInterfaz.TextosEs`), hueco `hueco-alta` en `PantallaMapa.uxml` (contarlo en `PruebasFiltro` l. 341), rutina de captura `AltaLocal` en `CapturaPruebasAlta.cs` y entrada en `grupos` de `CapturaPruebas.cs`.
- Pruebas: `PruebasAltaEnPanel.cs` (patrón `PruebasNegocioEnPanel`).

## Tasks & Acceptance

**Execution:**
- [x] Maqueta aprobada (`docs/diseno/alta/maqueta.html` + Artifact): formulario A, final A
- [x] `EntradaPerfil.soloNegocio`, fila «Dar de alta mi local» y glifo
- [x] `HojaAlta` + `PantallaMapaAlta` (formulario, errores, `Crear`, resultados, toast `Rechazada`)
- [x] Modo `EligiendoLocal`, buscador y «Usar mi posición» dentro de la hoja
- [x] Ficha: `RefrescarNegocio` tras el alta y «Pendiente de verificar» para no dueños
- [x] Textos, hueco, captura `AltaLocal` (claro, oscuro, 200 %) y pruebas

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa.
- Dada la captura de PC, cuando se revisa en claro, oscuro y 200 % a 360 dp, entonces no hay solapes y los botones miden al menos 47,5 px.

## Spec Change Log

## Review Triage Log

| # | Hallazgo (capas) | Veredicto | Ruta | Evidencia |
|---|---|---|---|---|
| 1 | Atrás de Android y el velo cierran la hoja mientras `Ocupada`; el alta se crea sin ficha ni aviso y el resultado se descarta (BH, EC) | medium | patch | `PantallaMapa.Atras` (~3579) llama a `CerrarAlta` sin mirar `Ocupada`; `EnviarAlta` sale si `AltaVista != v` |
| 2 | Tras un fallo, «Reintentar» y el mensaje de envío siguen visibles al corregir y reintentar (EC) | low | patch | `EnviarAlta` no limpia `ErrorEnvio` ni el texto del botón al empezar; arreglo de una línea |
| 3 | Si la dirección inversa falla, la dirección del punto anterior viaja con el nuevo; y la dirección que ya trae el resultado de la búsqueda se pisa con la inversa (BH, EC) | medium | patch | `FijarPuntoAlta` solo reemplaza si la inversa responde; la búsqueda pasa solo `resultado.Posicion` |
| 4 | Sin pruebas: toque en el mapa eligiendo punto, GPS que llega después, `RestaurarModalAlta` en aceptar/aviso, efectos de `RechazoAlta` en la ficha (VG) | medium | patch | Las pruebas existentes dan el mismo resultado con o sin el comportamiento |
| 5 | `.ficha__negocio` pasa de `--color-primary` a `--color-accent` sin motivo anotado (BH, VG) | low | patch | Cambio visual fuera del alcance; Codex debe explicarlo o revertirlo si no lo exige una prueba de contraste |
| 6 | Pulsación larga con «Elegir en el mapa» abre una ficha de punto libre (EC) | false | reject | `PulsarLargoMapa` sale con `ModalUbicacionAbierta`, que incluye `AltaAbierta` |
| 7 | `esperandoPosicionAlta` queda activo si se rechaza el permiso (EC) | low | defer | Solo fija un punto que el usuario habría pedido antes |
| 8 | Etiquetas de TalkBack repetidas (campo y botón «Buscar»), campos de dirección y búsqueda sin pista (BH) | low | defer | Accesibilidad menor; revisar en TalkBack real |
| 9 | Pruebas de fallo y vacío de la búsqueda de direcciones; prueba con espera real de 1 s; rutina de captura que deja un alta creada (BH, VG) | low | defer | Sin daño demostrado |
| 10 | «¿Es tu negocio?» sigue visible en un alta ajena pendiente; abrir el alta con una ruta activa; `centrarAlAbrir`/buscador al volver de elegir; `TipoAlta` mantenido a mano frente a `ReglaAlta.Tipos` (BH, EC) | low | defer | Casos raros o ya tratados por reglas |
| 11 | `NombreLargo`/`DireccionLarga` inalcanzables; coordenadas con coma; `CancellationTokenSource` sin liberar; fila del perfil con `Altas` nulo; cierre sin confirmación; recálculo de `EscalaFuente` (BH, EC) | low | reject | Defensivo, patrón ya usado en `HojaReclamar` o sin daño nombrable |
| 12 | CLAUDE.md y `docs/memoria-tfg.md` sin actualizar (BH) | false | reject | Se actualizan al cerrar la historia |

## Verification

**Commands:**
- Unity EditMode con `-testFilter "PruebasAltaEnPanel|PruebasAlta|PruebasNegocioEnPanel|PruebasPerfil|PruebasFiltro|PruebasTextos|PruebasArranque"`; captura de PC `-solo AltaLocal`.


## Implementation Notes

- 03/12/2026: implementados formulario único, entrada solo para negocio disponible, 29 tipos agrupados, tres vías de ubicación, validación simultánea, envío y reintento, cierre por sesión y Atrás, recorrido modal de TalkBack y etiquetas de la ficha. Lógica de altas y reglas sin cambios.
- Si el resultado llega antes de la lectura de propiedad, la ficha conserva provisionalmente la etiqueta pendiente del alta recién enviada por esa sesión; se descarta al cambiar de sesión o recibir rechazo.
- Textos `alta.*` incluidos en `Todas` y `PrepararInterfaz.TextosEs`; assets regenerados con `PriceMap.EditorTools.PrepararInterfaz.Asegurar`.
- Verificación final: **152/152 EditMode** con el filtro exacto de Verification, incluidas 17 pruebas de `PruebasAltaEnPanel`. Editor cerrado; resultados y registros en `.scratch/alta82b/r-final.xml` y `t-final.log`. No se ejecutaron suite completa, APK ni pruebas de reglas.
- Build PC correcta y captura `-solo AltaLocal` ejecutada: claro, oscuro y 200 % a 360 dp, contacto desplazado, selector de mapa y ficha final. Comprobaciones automáticas: cero fallos, botones ≥47,5 dp. Galería revisada en `docs/diseno/alta/capturas.html`; registros en `.scratch/alta82b/pc.log` y `captura.log`.
- Pendiente de comprobación en dispositivo: teclado Android, permisos y TalkBack real; servidor Firebase real y rechazo sin conexión. No se publicaron reglas ni se hicieron commit o push.
