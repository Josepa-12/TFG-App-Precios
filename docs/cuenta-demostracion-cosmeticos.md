# Cosméticos para la demostración

Operación manual del administrador en la consola de Firebase. No requiere scripts,
credenciales en el repositorio ni cambios en la app. No anotar datos personales aquí.

1. Identificar la cuenta de demostración en Authentication y copiar su UID.
2. Abrir Firestore → `usuarios` → documento con ese UID. Comprobar que es la cuenta
   correcta y que `tipo` es `cliente`. La tienda no está disponible para negocios.
3. En el mapa `compras` existente (crearlo si falta), añadir los siguientes campos
   con tipo **timestamp** y una fecha/hora válida. Son nombres literales de campos
   dentro del mapa, no rutas de documentos:

   | Campo | Tipo |
   |---|---|
   | `posicion/dorada` | timestamp |
   | `posicion/neon` | timestamp |
   | `posicion/coche` | timestamp |
   | `ruta/discontinua` | timestamp |
   | `ruta/dorada` | timestamp |

4. Conservar todas las compras previas y los demás campos del documento, incluidos
   monedas, XP y equipados. Las dos opciones clásicas son gratis y no se añaden.
5. Guardar y abrir la tienda con esa cuenta: los cinco cosméticos deben aparecer
   como propios y permitir «Equipar», sin descontar monedas. Para ver el coche,
   equiparlo e iniciar una ruta en coche; a pie se mantiene el punto clásico.

La concesión se hace con permisos administrativos en la consola. No debilitar las
reglas para permitirla desde un cliente. Las reglas locales nuevas deben publicarse
por separado por el responsable antes de comprar o equipar el coche en producción.
Esta tarea no ha modificado ninguna cuenta ni ha publicado reglas.
