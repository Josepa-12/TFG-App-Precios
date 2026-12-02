# Exportar la evaluación de PriceMap

Requiere Node.js 22 o posterior y acceso administrativo a Firestore.

## Descargar la clave

En https://console.firebase.google.com/ abre el proyecto de PriceMap. En el engranaje,
entra en **Configuración del proyecto → Cuentas de servicio → SDK de administrador de Firebase**.
Pulsa **Generar nueva clave privada**, confirma la descarga y guarda el JSON como
`firebase/exportar/clave.json`. Es una credencial privada: no la compartas ni la subas al repositorio.
El `.gitignore` excluye los JSON de esta carpeta salvo los manifiestos de npm.

## Uso

Desde `firebase/exportar`, en PowerShell:

```powershell
npm install
npm test
node exportar.js --clave ./clave.json --salida ./resultados --desde 2026-12-01 --hasta 2026-12-02
```

Para un emulador de Firestore ya iniciado:

```powershell
$env:FIRESTORE_EMULATOR_HOST = '127.0.0.1:8080'
$env:GCLOUD_PROJECT = 'demo-pricemap'
node exportar.js --salida ./resultados-emulador
Remove-Item Env:FIRESTORE_EMULATOR_HOST
Remove-Item Env:GCLOUD_PROJECT
```

Con emulador no hace falta clave y se usa `GCLOUD_PROJECT` (por defecto `demo-pricemap`).
Sin emulador ni `--clave` se termina con código 1. Los errores se escriben en la salida de error.
Las fechas son opcionales, con formato AAAA-MM-DD; ambos días se incluyen completos en UTC.
Se filtra por `creado`, la fecha del servidor. Usa una carpeta distinta para cada exportación:
los archivos del mismo nombre se reemplazan y los de ejecuciones anteriores no se eliminan.

La consulta `collectionGroup('eventos')` tiene límites de identificador de documento en el
servidor para descargar solo rutas bajo `evaluacion/`, nunca `usuarios/`. Solo se aceptan
documentos directos de `evaluacion/<GUID>/eventos/<id>` y se exportan los campos explícitos.
No se consulta ningún otro servicio. No hacen falta cambios en las reglas: Admin SDK usa IAM.

## Archivos y métricas

Cada `participante-<id8>.csv` contiene `fecha_iso;nombre;plantilla;frescura;tipoAporte;cosmeticoId`,
en orden cronológico. Los campos que no corresponden al evento quedan vacíos. Los CSV tienen
BOM UTF-8, separador `;` y escapado de comillas. Los valores conservan el esquema de Firestore:
`al_dia`, `podria_haber_cambiado`, `antiguo`, `sin_precio`; plantillas `servicio_local`,
`hosteleria`, `ocio`; tipos de aporte `confirmacion`, `distinto`, `pionero`, `tramo`.
Si dos GUID comparten los primeros ocho caracteres se aborta antes de escribir para evitar pérdidas.

`resumen.csv` y `resumen.md` incluyen totales, rango observado, eventos por tipo, métricas
globales y por participante. Un participante es una instalación anónima con al menos un evento
en el periodo; no es una cuenta ni necesariamente una persona distinta.

- **SM-2:** número de `aporte_creado` dividido por `visita_verificada`. La tasa global divide
  los totales, no promedia tasas individuales. Puede superar el 100 % si una visita produce varios aportes.
- **SM-3:** participantes con alguna `compra_tienda` dividido por participantes del periodo.
  Se muestran también las compras de cada participante; su SM-3 individual es 100 % o 0 %.
- **SM-3b:** eventos `confirmacion` con `frescura: antiguo` divididos por todos los eventos
  `confirmacion` (global y por participante). Es la segunda mitad de SM-3: el uso de las
  confirmaciones de precios antiguos. Sin confirmaciones, `n/d`.
- **SM-4:** eventos `confirmacion` y `aporte_creado` con `frescura: al_dia` divididos por
  esos eventos con frescura `al_dia`, `podria_haber_cambiado` o `antiguo`. `sin_precio` no describe
  un precio con frescura y se excluye. Una confirmación y su aporte cuentan como dos eventos,
  según la definición de la historia; no se deduplican ni se mide la proporción de lugares.

Toda división con denominador cero da `n/d`. El módulo puro devuelve proporciones numéricas;
los resúmenes presentan porcentajes con dos decimales. Sin eventos se generan ambos resúmenes,
sin CSV de participantes. Las pruebas cubren la matriz de la historia y los límites de fechas.
