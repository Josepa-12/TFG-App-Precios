---
title: 'Historia 8.5: mi panel de negocio'
type: 'feature'
created: '2026-12-03'
status: 'done'
baseline_commit: '3b95747aadd3c8973a6b6b869f5658cc08ca2bee'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El dueño no ve el estado de sus precios ni lo que dicen los clientes (FR47, UX-DR16).

**Approach:** "Mi negocio" en el perfil de cuenta de negocio (entrada reservada en la 3.5) abre el panel: local, precios con su estado, avisos recibidos y ofertas, con accesos al editor (8.3) y a publicar ofertas (8.4). Sin verificar, explica qué falta y no deja editar.

## Boundaries & Constraints

**Always:**
- **Cabecera:** nombre, tipo y dirección del local; estado de la propiedad ("Verificado" / "Pendiente de verificar").
- **Precios:** por concepto, el precio mostrado (calculado por el Dominio como en la ficha) y su estado: "Declarado por ti", "Según 4 clientes", "Publicado en su web", "En revisión" (con el número de puntos) o "Sin precio". Frescura con su punto.
- **Avisos recibidos:** agrupados por concepto con tipo y fecha ("El precio ha cambiado · hace 2 días"), sin datos de quién avisó. Últimos 6 meses.
- **Ofertas:** vigentes y caducadas, con "Borrar".
- **Acciones:** "Editar precios" (8.3) y "Publicar oferta" (8.4).
- **Sin verificar** (UX-DR16): "Para gestionar tu local, confirma el enlace que enviamos a tu correo o espera la revisión manual." con "Reenviar enlace" (8.1). Sin acciones de edición.
- **Sin local:** "Aún no tienes un local. Reclama el tuyo desde su ficha o dalo de alta." con "Dar de alta" (8.2).
- Solo lectura de servicios (AD-15); la UI no ve Firestore.
- TalkBack: secciones con encabezado; cada precio leído completo.

- **Varios locales (decidido 03/12):** un local a la vez con selector de chips arriba; el último abierto por defecto; cada chip marca su estado. El panel de un local pendiente solo muestra cabecera, explicación y «Reenviar enlace».

**Never:** sin estadísticas de visitas (privadas de los clientes), sin responder a avisos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Verificado | Local con 3 conceptos | Lista con estados y acciones |
| Mandan clientes | Concepto con 4 aportes | "Según 4 clientes" |
| En revisión | 3 puntos de avisos | "En revisión (3 puntos)" |
| Avisos | 2 avisos | Lista sin autor |
| Pendiente | Propiedad pendiente | Explicación y "Reenviar enlace"; sin editar |
| Sin local | Negocio sin propiedad | Explicación y "Dar de alta" |
| Cliente | Cuenta de cliente | No ve "Mi negocio" |

</frozen-after-approval>

## Code Map

- `UI/PantallaMapaPerfil.cs:13,34`, `UI/PantallaPerfil.cs:30,623` -- `EntradaPerfil` con `soloNegocio: true`; fila «Mi negocio» (no existe aún), orden entre Actividad/Alta 400 y Ajustes 900.
- `UI/PantallaMapaTienda.cs` (+ `PantallaMapaActividad.cs:55`) -- patrón a copiar: `CrearX/OlvidarX`, `AbrirX/CerrarX(enfocar)`, accesibilidad modal, `Exclusivo`, foco a la fila del perfil.
- `UI/PantallaMapa.cs:3576-3599` (`Atras`) y `PantallaMapaPerfil.cs:179` (`CerrarPerfil`) -- añadir el panel antes de `PerfilAbierto` y cerrarlo con el perfil.
- `Aplicacion/ServicioNegocio.cs` -- `Locales`, `De(id)` → `Propiedad.Estado` (Pendiente/Verificada), `Cambiado`; `ServicioCuentas.EnviarVerificacion/Recargar`, `Usuario.CorreoVerificado`.
- `PantallaMapaNegocio.cs` -- el reenvío hoy está atado a `HojaReclamar`: extraer una llamada común a `cuentas.EnviarVerificacion()` + toast `NegocioEnviada`. `PantallaMapaAlta.AbrirAlta()` (público; `AltaDisponible`) para «Dar de alta».
- `PantallaMapaPrecios.AbrirEditorPrecios(lugarId)` (:83, ya prevista para el panel), `PantallaMapaOfertas` (`PintarOfertasEditor`, `NuevaOfertaEditor`) -- accesos y borrado de ofertas.
- `Aplicacion/ServicioOfertas.cs` -- `Publicadas/Vigentes/Caducadas/Borrar`, `Retener(lugarId)` (solo hay datos de lugares retenidos).
- `Aplicacion/ServicioRevision.cs` (`AvisosDe`, `Actualizar(ficha, pregunta, t)`) -- solo escucha ficha/pregunta abiertas: el panel debe pedirle su lugar (como `LugarPreguntaAportes`); `Dominio/ReglaRevision.Calcular` (:20) no devuelve puntos → función pura nueva `Puntos(concepto)` en Dominio sin tocar la actual.
- `Aplicacion/ServicioAportesLugares.ConAportes` + `ServicioLugares.BuscarConAportes` + `Dominio/CalculadoraPrecio.Calcular` + `Origen`/`TipoOrigen`; `PantallaMapaPrecios.cs:~117` ya deriva Declarado/Web/Sin precio; `FilaConcepto.TextoOrigen` -- precio y estado como en la ficha.
- Nuevos: `Dominio/EstadoPanelPrecio` (o similar, puro), `Aplicacion/ServicioPanelNegocio` (estado del panel), `UI/PantallaPanelNegocio.cs` + `PantallaMapaPanelNegocio.cs` + USS; textos `panel.*` en `ClavesTexto` (const, `Todas`) y `PrepararInterfaz.TextosEs` + regenerar asset.
- Pruebas: `PruebasPanelNegocio`, `PruebasPanelNegocioEnPanel` (imitar `PruebasTiendaEnPanel`); captura `CapturaPruebasPanelNegocio.cs` registrada en `CapturaPruebas.cs:~340`.

## Tasks & Acceptance

**Execution:**
- [x] Maqueta (página Artifact, claro/oscuro) del panel verificado, pendiente y sin local -- regla del proyecto antes de cambios visuales.
- [x] `Dominio` + `Aplicacion/ServicioPanelNegocio` -- estado por concepto, puntos de revisión, avisos 6 meses agrupados por concepto sin autor, ofertas vigentes/caducadas; pruebas con la matriz.
- [x] `UI/PantallaPanelNegocio` + parcial + fila «Mi negocio» (`soloNegocio`) + Atrás/cierre con el perfil + reenvío común + accesos a editor, oferta y alta -- sin acciones de edición si no está verificado.
- [x] TalkBack: encabezados por sección, cada precio leído completo.
- [x] Capturas `panel`, `panel-pendiente` (y `-oscuro`, `-200`).

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa.
- Dada una cuenta de cliente, cuando abre el perfil, entonces no ve «Mi negocio».
- Dado un local verificado, cuando el dueño toca «Editar precios» o «Publicar oferta», entonces se abre el editor de la 8.3/8.4 y al volver el panel se refresca.

## Implementation Notes

- Maqueta elegida (03/12): **opción B, tres pestañas** (Precios · Avisos N · Ofertas N) bajo la cabecera y los chips de local. Maqueta: https://claude.ai/artifact/TaLGKQYPwJiwymKy1qr5nB (`docs/diseno/panel/maqueta.html`). «Editar precios» abajo en la pestaña Precios; «Publicar oferta» en la pestaña Ofertas; el número de cada pestaña es el recuento. El local pendiente y el vacío, como en la maqueta (sin pestañas ni edición).

## Spec Change Log

## Review Triage Log

Ronda 1 (03/12). BH = Blind Hunter, EC = Edge Case Hunter, VG = Verification Gap.

| # | Hallazgo | Veredicto | Evidencia / ruta |
|---|----------|-----------|------------------|
| 1 | EC/BH: sin usar `LecturaPrecios/LecturaOfertas`: «Aún no hay precios» o «sin ofertas» mientras carga o falla | medium | `grep` en UI: nadie las lee; el editor de la 8.4 sí enseña estado y «Reintentar» (`PantallaMapaOfertas.cs:83`). patch |
| 2 | EC: `ServicioPanelNegocio.Ofertas` marca «Retirada por avisos» las vigentes si la lectura no está `Cargada` | medium | `Vigentes` vacío fuera de `Cargada`. patch |
| 3 | BH/EC: cada `Cambiado` repinta todo y se pierde el desplazamiento | medium | `Pintar` solo conserva el scroll al cambiar de local. patch |
| 4 | EC: `Leer` con `EsperarLectura` que lanza deja `Leyendo` en true | medium | sin `try` en `await primera`. patch |
| 5 | EC: un local que falla al releer conserva su estado viejo y no sale «Reintentar» | medium | `fallidos.Add` sin quitar `estados`. patch |
| 6 | VG: sin prueba de fallo/espera de `Leer` ni de «Reintentar» | medium | solo `IsFalse(FalloLocales)`. patch |
| 7 | VG: sin prueba de oferta retirada por avisos ni del título de su grupo de avisos | medium | patch |
| 8 | VG/otros: «Borrar» sale sin `puedeEscribir()`; `altaDisponible`/`puedeEscribir` nunca a false en pruebas | low | patch (código + una prueba) |
| 9 | VG: `Puntos_CoincideConCalcular` solo con un caso | low | patch (ampliar con aportes y cierre) |
| 10 | EC: `CrearPanelNegocio` sale si `cuentas.Negocio == null` al crear la pantalla | maybe-false | hay que ver si `Arranque` crea `ServicioNegocio` antes que `PantallaMapa`; patch si puede llegar tarde |
| 11 | EC: tras reenviar el enlace y verificar, el panel sigue «Pendiente» hasta reabrirlo | low | se arregla al reabrir; defer |
| 12 | EC: `Elegido` null con retención anterior en `RetenerLocalPanel` | low | patch menor (quitar retención si no hay local) |
| 13 | EC: `ConceptoId` null en `Avisos` → NRE | low | `Aviso` lo recibe siempre del servidor; defensa barata. patch |
| 14 | EC: TalkBack «Borrar» usa `servicio.Elegido` en vez del local de la fila | low | patch (capturar el id) |
| 15 | EC/BH: avisos de variante y «(0 puntos)» | false | `EnRevision(c.Id)` solo es verdadero por el concepto o por cierre (≥3 puntos); igual que la ficha |
| 16 | EC: estado de propiedad distinto de Verificada/Pendiente | false | el enum solo tiene esos dos |
| 17 | EC: sin frescura en «En revisión» | false | lleva su punto de revisión; el resto, su frescura (`PantallaPanelNegocio.cs:369-377`) |
| 18 | BH: «Borrar» sin confirmación | false | igual que el editor de la 8.4 (`BorrarOfertaEditor`) |
| 19 | BH: `Puntos` duplica `Calcular`; magic strings; `Preferencias` público; plurales; temporizadores | low | diseño aceptado (el spec pedía no tocar `Calcular`); sin cambio |
| 20 | EC: bucle `Leer`↔`Cambiado`; `Todas` vacío sin `Retener` | false | `Leer` no dispara `Negocio.Cambiado`; el panel retiene su local al abrir |

## Verification

**Commands:**
- Unity EditMode con `-testFilter "PruebasPanelNegocio|PruebasNegocio|PruebasOfertas|PruebasDeclaraciones|PruebasRevision|PruebasPerfil|PruebasTextos|PruebasArranque"` (editor cerrado) -- expected: todo en verde.
- `PriceMap.exe -captura <carpeta> -solo PanelNegocio` -- expected: capturas sin solapes.
