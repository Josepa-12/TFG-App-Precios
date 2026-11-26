# Epic 4 Context: Aportar el precio al llegar

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El cliente que navega con la app hasta un lugar con precios recibe, una hora después, la pregunta de llegada; confirma o aporta el precio (regla de 1 €, tramos de hostelería, primer precio de pionero, variantes, valoración opcional), puede dejarlo pendiente y retomarlo con el botón €, y gana monedas, XP y nivel. Es el núcleo colaborativo del TFG: los aportes son anónimos, solo los puede hacer quien llegó de verdad (visita verificada), los protegen las reglas de Firestore y, en cuanto hay 3 recientes, el precio mostrado pasa a ser el que pagan los clientes.

## Stories

- Story 4.1: Reglas que protegen los aportes y el anonimato
- Story 4.2: La visita queda verificada al acercarme
- Story 4.3: La pregunta llega una hora después, o la retomo con el botón €
- Story 4.4: Confirmar lo que pagué
- Story 4.5: Decir otro precio con la regla
- Story 4.6: Tramos de gasto en hostelería
- Story 4.7: Ser el primero en dar un precio
- Story 4.8: Valorar si quiero
- Story 4.9: Mi aporte llega aunque no tenga conexión, y lo ven todos
- Story 4.10: Mandan los clientes
- Story 4.11: Ganar monedas, XP y subir de nivel

## Requirements & Constraints

- **Visita verificada:** se crea cuando una ruta iniciada con la app hacia un lugar con precios llega a ≤ 5 min restantes, aunque luego se termine antes o se cierre la app; con más de 5 min no hay visita; como mucho una por ruta. Nunca para puntos libres, direcciones o lugares sin plantilla de precio.
- **Pregunta:** notificación local +1 h que abre la pregunta aunque la app esté cerrada. Con ruta en curso, otra pregunta abierta o notificaciones denegadas, la visita va a pendientes. Botón € con punto rojo si hay pendientes; con una abre su pregunta, con varias deja elegir; sin pendientes, desactivado (no se aporta sin visita).
- **Flujo:** «¿Has ido?» → «¿Qué usaste?» (solo con varios conceptos; incluye variantes) → «¿Te costó X €?» → valoración opcional → recompensa. «Atrás» y «Más tarde» en cada paso; botón atrás de Android y TalkBack en todos.
- **Importes:** céntimos, sin tope, nunca 0 ni negativos. Hostelería: tramos por persona (< 10, 10-20, 20-30, 30-50, > 50 €) sin proponer número. Pionero: concepto sugerido por tipo o escrito con su unidad.
- **Valoración:** hostelería (calidad, servicio, ambiente) y ocio (instalaciones, atención, calidad-precio), 1-5 estrellas, siempre opcional; en servicios locales no se pide.
- **Anonimato:** ningún aporte público lleva uid ni dato del autor, en ninguna categoría (más estricto que el requisito, que solo lo exige en clínicas, fisioterapia, psicología y dentistas). El aporte solo cuenta para las recompensas y reputación de su autor mediante la copia privada.
- **Sin conexión:** el aporte se encola en Firestore, la recompensa se muestra al momento y se confirma al sincronizar con un aviso breve. Otros usuarios lo ven en < 1 min.
- **Precio mostrado:** mediana (fijo), percentiles 25-75 (rango), percentil bajo 10-20 («desde»), por concepto y variante. Con ≥ 3 aportes en los últimos 6 meses sustituye a la web o al declarado y el origen dice «según N clientes». Pruebas EditMode de cada regla.
- **Recompensas:** confirmar +10 monedas/+15 XP; precio distinto +15/+20; pionero +25/+30; valorar +5/+10; +5 o +10 monedas extra por confirmar un precio «podría haber cambiado» o «antiguo». Nivel cada 150 XP; anillo de XP en el avatar.
- **Negocio:** una cuenta de negocio no crea visitas ni aportes, no recibe preguntas ni gana monedas.
- **RGPD:** el usuario puede borrar su cuenta y sus datos personales (ya hecho en la épica 3 con `ServicioCuentas.BorrarCuenta`/`DocumentosDe`).

## Technical Decisions

- **Inmutables:** aportes, avisos y visitas solo se crean; nunca se modifican ni se borran desde la app, **salvo el borrado de cuenta**. Una corrección es un documento nuevo. Excepción necesaria del propio diseño: la visita cambia `aporteHecho` de `false` a `true` en el lote del aporte (la regla debe permitir solo ese cambio).
- **Dónde vive cada cosa (un único escritor):** visita en `usuarios/<uid>/visitas/<lugarId>_<AAAAMMDD>` (una por lugar y día, del propio cliente); aporte público sin autor en `lugares/<id>/aportes` (el cliente, solo crear); copia privada en `usuarios/<uid>/aportes`; progreso en `usuarios/<uid>`.
- **Reglas = frontera de seguridad** (`firebase/firestore.rules`, con prueba de emulador para cada caso): crear un aporte público exige que exista la visita propia del mismo lugar, de menos de 24 h y con `aporteHecho == false`; en el mismo lote se marca `aporteHecho = true` y se escribe la copia privada, comprobado con `getAfter`. Ojo: el aporte no lleva id de visita (forma fija), así que la regla tiene que deducir la visita desde `lugarId` y la fecha.
- **Forma fija del aporte público:** exactamente `lugarId`, `conceptoId` (variante tras `@`), `forma` (`fijo` | `tramo`), `importeCent` si fijo o `minCent` + `maxCent` si tramo (`maxCent` nulo en «Más de 50 €»), `creado`. Cualquier otro campo se rechaza.
- **Estado real de las reglas (épica 3):** `usuarios/{uid}` con `tipo` inmutable `cliente`/`negocio`, `monedas`/`xp` bloqueados al actualizar (la apertura del incremento queda para más adelante; la 4.11 la necesita) y borrado permitido al dueño; funciones `esDueno`, `esCliente()`, `esNegocio()`; `favoritos` con validación propia; y una **regla comodín** `usuarios/{uid}/{coleccion}/{resto=**}` que abre todo al dueño. Como los `allow` se suman, la 4.1 debe **sustituir** el comodín por subcolecciones con nombre (`favoritos`, `visitas`, `aportes`), no añadir reglas al lado. `lugares` aún no está abierto.
- **Borrar la cuenta frente a inmutables:** hoy `DocumentosDe` solo borra `usuarios/<uid>` y sus favoritos; hay que añadir visitas y copias privadas de aportes, y las reglas deben dejar al dueño borrarlas (AD-4 lo permite solo para el borrado de cuenta). Los aportes públicos no tienen autor, así que no se pueden ligar al usuario ni borrar por él: se quedan como dato anónimo. Resquicio ya aceptado: borrar el documento y recrearlo con otro tipo.
- **`ServicioVisitas`** es el único que crea visitas, programa la notificación +1 h con el id de la visita, la pasa a pendiente y la cierra; la navegación solo envía eventos (`RutaIniciada`, `TiempoRestanteCambiado`, `NotificacionAbierta`). Cerrar la app (`PantallaMapa.OnDestroy` con `MotivoFinRuta.Manual`) no debe contar como terminar la ruta. Aportes en `ServicioAportes`; monedas, XP y nivel en `ServicioProgreso`.
- **Otros:** importes en céntimos `int`; `creado = ServerTimestamp` y el Dominio recibe «ahora» (hora del servidor estimada); precio mostrado calculado al leer, nunca guardado; todos los umbrales (3 aportes, 6 meses, 24 h, recompensas, 150 XP) solo en `ParametrosNegocio`; `usuarios/<uid>` solo por campo con incrementos atómicos de monedas/XP; caché de Firestore como único almacén sin conexión; Firebase plan Spark, sin Cloud Functions (todo cálculo en el cliente); Mobile Notifications 2.3.2 para la notificación local.

## UX & Interaction Patterns

- Maqueta de referencia: `mockups/key-pregunta-llegada.html` (ChemaBarber, regla de primer precio, Atrás / Más tarde, recompensa «¡Pionero!»).
- Regla de precio: deslizar de 1 € en 1 €, tocar el número abre teclado numérico con decimales, elegir un precio ya aportado; con TalkBack, control ajustable ±1 €.
- Recompensa: moneda «+N», barra de XP, «Volver al mapa» / «Ir a la tienda»; con «reducir animaciones», moneda y anillo sin animar.
- Botón € anunciado con su número de pendientes; único contador rojo permitido en la app.
- Aporte sin conexión: toast de 3 s, nunca única vía para información imprescindible. Notificaciones denegadas: la visita va a pendientes y Ajustes explica cómo activarlas.

## Cross-Story Dependencies

- 4.1 (reglas) va primero: todo lo que escribe visitas o aportes depende de ella. 4.2 → 4.3 → 4.4; 4.5-4.8 amplían el paso del precio y la valoración de 4.4; 4.9 usa el lote de 4.4; 4.11 sustituye el agradecimiento de 4.4 por la pantalla de recompensa y necesita abrir en las reglas el incremento de monedas/XP.
- Con la épica 2: eventos de `ServicioNavegacion` (`RutaIniciada`, `TiempoRestanteCambiado`, `RutaTerminada`) y botones redondos del mapa.
- Con la épica 3: tipo de cuenta (`esCliente`), `ExigirCuenta`, `AlmacenFirestore`/`AlmacenEnMemoria`, borrado de cuenta (`DocumentosDe`), consentimiento de notificaciones (3.1).
- Hacia la épica 7: los avisos y el estado «en revisión» reutilizan la pregunta de llegada; hacia la 5: reputación e insignias leen la copia privada de los aportes.
