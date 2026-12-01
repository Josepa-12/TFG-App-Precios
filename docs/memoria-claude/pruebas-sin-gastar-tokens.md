---
name: pruebas-sin-gastar-tokens
description: "Las pruebas (Unity por lotes, capturas) no deben comerse los tokens: filtros estrechos, solo resúmenes, sin repetir"
metadata:
  node_type: memory
  type: feedback
  originSessionId: d6238dbb-9138-4f95-858f-37217decc998
  modified: 2026-11-25T16:03:09.575Z
---

El usuario no quiere que las pruebas se coman los tokens (25/11/2026, durante la 3.5b; un subagente de implementación gastaba ~530k tokens).

**Why:** cada ejecución de Unity, lectura de logs/XML y captura repetida gasta mucho contexto en los subagentes y en la sesión principal.

**How to apply:**
- Al desarrollar, solo las pruebas de lo tocado (filtro de la clase); el filtro de la épica una vez al final ([[pruebas-por-epica]]).
- Del XML/log, solo el resumen (`grep -o '<test-run[^>]*'`) y los fallos con `head`; nunca leerlos enteros.
- No repetir ejecuciones que ya pasaron; la captura de PC una vez con `-solo`, mirando 2-3 imágenes.
- Ponerlo en la Verification de cada spec y en los mensajes a los subagentes de implementación y de arreglos.
- Revisiones: el diff sin `.asset` generados de Localization si no hacen falta.
