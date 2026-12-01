---
name: commit-de-la-memoria
description: "Antes de quedarse sin uso, poner al día la copia de la memoria en la rama memoria-claude y hacer commit"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 1b090795-3eae-4d4e-a331-44e7b1371616
  modified: 2026-12-01T16:22:15.828Z
---

Cuando quede poco uso (o al cerrar una tanda larga de historias, ya que Claude no ve cuánto uso le queda), copiar la memoria a la rama `memoria-claude` y hacer commit.

**Cómo:** worktree temporal en el scratchpad (`git worktree add <scratch>/wt-mem memoria-claude`), copiar todos los `.md` de la carpeta de memoria a `docs/memoria-claude/`, `CLAUDE.md` de `unity` como `docs/memoria-claude/CLAUDE-copia.md`, actualizar la fecha de `LEEME.md`, commit «Memoria de Claude al día (…)» y `git worktree remove`. Push solo si el usuario lo pide.

**Why:** el 01/12/2026 el usuario pidió que, cuando quede poco para quedarse sin uso, se haga también el commit de la memoria, para no perderla.

**How to apply:** hacerlo al final de cada historia cerrada en una tanda larga y siempre que se note que la sesión puede cortarse. Relacionado: [[commit-de-seguridad]].
