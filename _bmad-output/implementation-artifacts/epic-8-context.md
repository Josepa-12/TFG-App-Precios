# Epic 8 Context: La cuenta de negocio

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El dueño de un negocio reclama y verifica su local (por correo o con aprobación manual), da de alta uno nuevo si no aparece en el mapa, declara precios y variantes, publica ofertas visibles en la ficha y en el marcador, y consulta un panel con el estado de sus precios y los avisos de los clientes. Así los clientes ven precios "declarados por el negocio" hasta que haya aportes suficientes.

## Stories

- Story 8.1: Reclamar y verificar mi local
- Story 8.2: Dar de alta un local nuevo
- Story 8.3: Declarar mis precios y variantes
- Story 8.4: Publicar ofertas
- Story 8.5: Mi panel de negocio

## Requirements & Constraints

- Reclamar un local: desde la ficha con cuenta de negocio, o con "¿Es tu negocio?" desde otra cuenta. Verificado si el correo verificado de la cuenta coincide con el correo público del lugar; si no coincide o no hay correo público, queda pendiente de aprobación manual del administrador (consola de Firebase). Se puede reenviar el enlace, cambiar el correo y pedir otro si caduca.
- Alta de local nuevo: nombre, tipo (agrupado por plantilla), ubicación (dirección o posición actual) y correo del local; aparece en el mapa con el logo de su tipo y queda pendiente de verificación como al reclamar.
- Declaraciones: conceptos, precios y variantes (horario, día, tipo de cliente). Se muestran como "declarado por el negocio" hasta que haya 3 aportes de clientes en 6 meses. Precio menor o igual a 0: se rechaza junto al campo sin borrar lo demás.
- Ofertas: texto, precio opcional (nunca negativo) y fecha de fin; aparecen en la ficha y el marcador lleva una etiqueta "%" mínima. Dejan de mostrarse al llegar la fecha de fin o con 3 avisos de tipo `oferta_caducada`.
- Panel (perfil de la cuenta de negocio): su local, cada precio con su estado (declarado o confirmado por N clientes), avisos recibidos y precios en revisión. Sin verificar: explica que hay que confirmar el enlace o esperar la aprobación manual, y no permite editar.
- Una cuenta de negocio no crea visitas, aportes ni avisos.

## Technical Decisions

- Capa Aplicación: `ServicioNegocio` sobre puertos; adaptador Firebase. Solo Firebase Auth (Google y correo) y Firestore; todo cálculo en el cliente.
- Datos: `lugares/<id>/propiedad` (solicitud del negocio; la regla la marca verificada), `lugares/<id>/declaraciones` y `lugares/<id>/ofertas` (solo el dueño verificado), `lugares/alta-<20 [a-z0-9]>` para altas, `contactosLugares/<id>` de solo lectura para la app, sembrado por el administrador con `firebase/sembrar/`.
- Un negocio escribe declaraciones y ofertas solo si `propiedad.verificado == true` y es el dueño; `verificado` lo pone la regla solo si el correo verificado coincide con `contactosLugares/<id>.email`; en otro caso, solo el administrador.
- El precio mostrado, origen, frescura y "en revisión" se calculan en el Dominio al leer; ningún documento guarda un precio calculado.
- Parámetros de negocio (3 aportes, 6 meses, 3 avisos) solo en `ParametrosNegocio`. La UI se suscribe a estado y eventos de los servicios y no lee Firestore.
- Dinero en céntimos.

## UX & Interaction Patterns

- Estados de verificación claros (pendiente, enlace caducado, reenviar enlace) según el diseño UX-DR16; etiqueta "%" mínima en la esquina del marcador para ofertas.

## Cross-Story Dependencies

- 8.1 es la base de 8.2 (el alta queda pendiente igual), 8.3 y 8.4 (exigen propiedad verificada) y 8.5 (panel).
- 8.3 usa el cálculo de precio existente (declaración frente a aportes de clientes, épica 4) y 8.4 el aviso `oferta_caducada` y el marcador de la épica 7 y el mapa.
- 8.5 reúne avisos y precios en revisión de la épica 7.
