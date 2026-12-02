---
title: 'Historia 6.1: ver mi actividad'
type: 'feature'
created: '2026-11-18'
status: 'done'
baseline_commit: '8e9f772dee08dee1e613ae09da72bc37054c8d17'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 6'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El cliente no ve lo que tiene pendiente ni lo que ha aportado (FR57).

**Approach:** Sección "Tu actividad" del perfil con tres bloques: visitas pendientes, mis aportes (copia privada) y favoritos. Solo lectura de servicios existentes; la UI no ve Firestore (AD-15). Los avisos activos (7.3) se añaden luego como quinto bloque.

## Boundaries & Constraints

**Always:**
- **Pendientes:** lugar, fecha ("hoy 17:30", "ayer") y botón "Responder" que abre su pregunta (4.3).
- **Mis aportes:** lugar, concepto, valor formateado ("40 €", "10–20 € por persona"), fecha y tipo (confirmación, otro precio, pionero). Más recientes primero; páginas de 20.
- **Favoritos:** los de la 3.6; tocar abre la ficha.
- **Vacío** (UX-DR16, UX-DR20): sin aportes, "Aún no has aportado precios. Navega a un sitio con la app y te preguntaremos al llegar." Cada bloque vacío con su texto corto.
- **Sin conexión:** lo que tenga la caché de Firestore.
- TalkBack: cada bloque con encabezado; cada fila con su texto completo.
- Negocio: no ve esta sección (ve su panel, 8.5).
- **Decidido (02/12):** el tipo del aporte se **guarda desde ahora** en la copia privada (campo `tipo`: confirmación, otro precio, pionero; cambia `AportesFirestore` y las reglas, que hay que publicar); los aportes antiguos sin `tipo` se ven sin etiqueta de tipo.
- **Decidido (02/12):** maqueta **opción B** (`docs/diseno/actividad/maqueta.html`, https://claude.ai/artifact/XVJsuPRXJZdn72ef3A4Ldt): tres pestañas «Pendientes» (con contador), «Aportes» y «Favoritos»; se abre en «Aportes»; el vacío de cada pestaña con su texto corto; TalkBack: pestañas con rol de pestaña y estado seleccionado.
- **Decidido (02/12):** «Ver más» pagina en el móvil: la escucha trae todos los aportes y se enseñan 20 y otros 20 por pulsación.

**Never:** sin borrar aportes (AD-4), sin estadísticas comparadas con otros.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Con datos | 1 pendiente, 3 aportes, 2 favoritos | Tres bloques con su contenido |
| Vacío | Cuenta nueva | Texto de "Aún no has aportado precios…" |
| Responder | Toque en pendiente | Abre su pregunta |
| Paginación | 45 aportes | 20 y "Ver más" |
| Sin conexión | Modo avión | Datos de caché |
| Tramo | Aporte [1000, 2000] | "10–20 € por persona" |

</frozen-after-approval>

## Code Map

Investigado el 02/12/2026 (el código ya no es el de la spec del 18/11):
- **Mis aportes:** `IAportes.EscucharPendientes(uid, …)` → `CopiaAporte` (`Id`, `Aporte`, `PorEnviar`) ya escucha toda `usuarios/<uid>/aportes` (`AportesFirestore.Copia`, líneas 52–84). **No lee `creado`** (la copia lo guarda como `Timestamp`/`DateTime`, ver `AportesPublicosAlmacen.cs:54`) → añadir `Creado` a `CopiaAporte`. `ServicioAportes.Cola/Vigilar` ya la usa para los aportes en cola; reutilizar la escucha (o una segunda) sin duplicar avisos.
- **Valor:** `Aporte` (Dominio) tiene `LugarId`, `ConceptoId`, `ImporteCent`, `MinCent/MaxCent`, `EsTramo`, `Tipo`. Formato: `FormatoPrecio` (UI); tramo «10–20 € por persona» ya existe en la ficha (4.10b).
- **Pendientes:** `ServicioVisitas.Pendientes` (`Visita`) + `PendientesCambiadas`; `AbrirPregunta(visitaId)` (4.3a); `ListaPendientes`/`PantallaMapaPreguntas.AbrirPendientes` (4.3b) ya muestran lugar y fecha: reutilizar sus textos.
- **Favoritos:** `ServicioFavoritos` + `ReglaFavoritos`/`ElementoFavorito`; `PantallaMapa.AbrirFavorito(ElementoFavorito)` abre la ficha; `SeccionFavoritos` (buscador).
- **Entrada:** `PantallaPerfil` → `EntradaPerfil(claveSeccion, orden, icono, claveTexto, accion, soloCliente: true)` registrada con `RegistrarEntradaPerfil` (patrón de `PantallaMapaTienda.cs:30`: parcial `PantallaMapaActividad.cs`, hueco encima del perfil como la tienda).
- **Nuevos:** `UI/PantallaActividad.cs` (+ uxml/uss y `PantallaMapaActividad.cs`), textos `actividad.*` en `Textos_es-ES.asset`; `ServicioActividad` (Aplicación) que junta las tres fuentes y pagina.
- Pruebas: `PruebasActividad.cs` (+ `PruebasActividadEnPanel`); filtro: `PruebasActividad|PruebasCuentas|PruebasAportes|PruebasArranque|PruebasPreguntasEnPanel`.

## Tasks & Acceptance

**Execution:**
- [x] Guardar `tipo` en la copia privada (`AportesFirestore.Crear`, `Copia` lo lee con `Creado`), reglas de `usuarios/<uid>/aportes` (`tipo` permitido, enumerado) + `firebase/pruebas`; `ServicioActividad` (junta pendientes, aportes y favoritos; páginas de 20).
- [x] Pantalla con bloques, vacíos y paginación.
- [x] Maqueta B aprobada; entrada «Tu actividad» en el perfil (solo cliente).
- [x] TalkBack; capturas "actividad" y "actividad-vacia".

**Acceptance Criteria:**
- Dada la suite EditMode, cuando se ejecuta, entonces cada fila de la matriz pasa.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Ruta / evidencia |
|---|----------|-----------|------------------|
| 1 | Orden «en cola primero» sin prueba real (la prueba pone fecha) | medium | patch: prueba con copia sin `creado` |
| 2 | Arranque crea `ServicioActividad` sin prueba | medium | patch: `Assert.IsNotNull(cuentas.Actividad)` |
| 3 | `ConceptoId` nulo en `Hacer` | low | patch: `?? ""` |
| 4 | Roles TalkBack sin prueba | low | patch: prueba de roles |
| 5 | Fallo de lectura se ve como «sin aportes» | low | defer: la caché responde sin conexión; fallo real raro |
| 6 | Foco de TalkBack tras cerrar la pregunta con la actividad abierta | low | defer |
| 7 | Reglas: sin pruebas de `tipo` null, ni de copias antiguas al actualizar | low | defer |
| 8 | Pruebas con «Hoy» y `UtcNow`, frágiles tras medianoche | low | defer |
| 9 | Pantalla de actividad huérfana al cerrar el perfil | false | `CerrarPerfil` llama a `CerrarActividad(enfocar:false)` (PantallaMapaPerfil.cs:180) |
| 10 | Fecha desplazada si `Kind` Unspecified | false | `ValoresFirestore` devuelve `Timestamp.ToDateTime()` en UTC |
| 11 | Lee toda la colección, sin límite | false | decidido por el usuario (paginar en el móvil) |
| 12 | Aportes sin acción al tocar; texto del vacío; fechas sin localizar; variante en el nombre; favorito sin nombre; fecha futura; USS foco; constantes de `tipo` | low | rechazado: fuera de la intención o arreglo mayor que el daño |
| 13 | Reglas sin publicar rechazan todo aporte con `tipo` | n/a | no es un fallo del código: el usuario debe publicar `firebase/firestore.rules` antes de usar la build |

## Verification

**Commands:**
- Pruebas EditMode por lotes; capturas de PC.
