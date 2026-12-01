---
name: codex-implementa
description: "Claude orquesta (BMAD: planificar y revisar) y Codex escribe todo el código de la app"
metadata:
  node_type: memory
  type: feedback
  originSessionId: bca72ad2-9073-4830-8b30-16f6457f3a99
  modified: 2026-11-26T17:24:37.995Z
---

Reparto de roles pedido el 26/11/2026: Claude es el ORQUESTADOR. Planifica con las skills de BMAD (analyst, PM, architect, scrum master) y revisa. **No escribe ni edita código de la aplicación.** Para implementar, se le pasa a Codex la historia completa (criterios de aceptación, archivos afectados, decisiones de arquitectura) y se le pide que ejecute las pruebas. Al terminar Codex: revisar `git diff`, ejecutar las pruebas y, si algo falla, devolverle el error (codex-reply). La historia solo se marca hecha con pruebas en verde y revisión correcta.

**Why:** el usuario quiere separar planificación/revisión (Claude) de implementación (Codex).

**How to apply:** en `bmad-build`, el paso de implementar va a Codex, no a subagentes de Claude ni a Edit/Write sobre código. Specs, sprint-status, memoria del TFG y docs sí los edita Claude. Ojo: `codex mcp-server` se quitó en codex-cli 0.154; el usuario eligió (26/11) fijar el MCP en `.mcp.json` a `npx.cmd -y @openai/codex@0.153.4 mcp-server` (el Codex global, 0.172, no se toca), con el modelo `gpt-5.6-luna` (`-c model="gpt-5.6-luna"`) y, desde el 27/11 por ahorro de tokens, razonamiento bajo (`-c model_reasoning_effort="low"`); el usuario confirmó el 26/11 que ya funciona en esta sesión. Si el MCP no está cargado en la sesión, hay que reiniciar Claude Code. En Windows, `sandbox: workspace-write` arranca en solo lectura y Codex no puede escribir: lanzarlo con `sandbox: danger-full-access`, `approval-policy: never` y `cwd` en el repositorio (y decirle en el prompt que no haga commit ni toque nada fuera). Los arreglos de revisión van con `codex-reply` en el mismo hilo. Codex deja registros y capturas en `Logs/` de la raíz (ignorado por git). Relacionado: [[ritmo-implementacion-seguida]], [[bmad-sin-saltar-pasos]].
 Decirle también que no publique nada (el 27/11 intentó desplegar las reglas de Firebase).
