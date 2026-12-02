# Epic 6 Context: Tu actividad y la evaluación del TFG

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El cliente consulta en un solo sitio todo lo que tiene pendiente y lo que ha aportado, y, solo si da su consentimiento, la app registra de forma anónima los eventos de uso que necesitan las pruebas con usuarios del TFG. El autor puede exportar esos eventos por participante y calcular las métricas de la memoria (tasa de aporte, uso de la tienda, frescura de los precios).

## Stories

- Story 6.1: Ver mi actividad
- Story 6.2: Registro anónimo para la evaluación
- Story 6.3: Exportar los datos de la evaluación

## Requirements & Constraints

- La sección «Tu actividad» del perfil lista visitas pendientes, aportes (desde la copia privada del usuario) y favoritos. Sin aportes, muestra el texto vacío: «Aún no has aportado precios. Navega a un sitio con la app y te preguntaremos al llegar.»
- El registro de evaluación solo se activa con consentimiento explícito (pantalla de consentimientos de la bienvenida y ajuste de Privacidad). Sin consentimiento, no se registra nada.
- Los eventos no llevan uid ni ubicación exacta; solo un identificador anónimo por instalación.
- Todos los participantes usan la gamificación (no hay grupo de control); los datos salen de este registro más un cuestionario final.
- Métricas que debe poder calcular el resumen exportado: SM-2 (≥ 50 % de visitas verificadas acaban en aporte o confirmación), SM-3 (uso real de la tienda y de confirmaciones de precios antiguos), SM-4 (≥ 70 % de precios «al día»). Contrapesos: no premiar el número bruto de aportes ni el tiempo en la app.

## Technical Decisions

- Todo evento pasa por el puerto `IRegistroEventos` (Aplicación), con adaptador en `Adaptadores.Firebase`.
- Nombres de evento en `snake_case`, lista cerrada: `visita_verificada`, `pregunta_respondida`, `pregunta_aplazada`, `aporte_creado`, `confirmacion`, `compra_tienda`.
- Destino: `evaluacion/<idAnonimo>/eventos`; el dispositivo solo puede crear. Las reglas de Firestore prohíben leer y modificar desde la app (pruebas con emulador en `firebase/pruebas`; las reglas nuevas hay que publicarlas en la consola).
- Exportación: script de administrador en `firebase/` que genera un CSV por participante anónimo (eventos y fechas) y un resumen con SM-2, SM-3 y SM-4.
- Convenciones del proyecto: Dominio sin dependencias, textos en localización, pruebas EditMode.

## UX & Interaction Patterns

- «Tu actividad» es una sección del perfil existente; el estado vacío usa el texto indicado arriba.
- El consentimiento se ofrece en la pantalla de consentimientos y se puede cambiar en Ajustes > Privacidad.

## Cross-Story Dependencies

- 6.1 reutiliza visitas pendientes (4.2/4.3), copias privadas de aportes (4.4) y favoritos (3.6); la sección admite más adelante los avisos activos de la historia 7.3.
- 6.2 engancha los eventos a visitas, preguntas, aportes, confirmaciones y compras ya existentes (épicas 4 y 5), y al consentimiento de 3.1/3.5.
- 6.3 depende de los datos que escribe 6.2.
