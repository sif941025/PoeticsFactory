# New Session Prompt — Poetics Factory

Paste this into a new ChatGPT conversation to continue development.

---

We are continuing development of **Poetics Factory**.

Repository: https://github.com/sif941025/PoeticsFactory

Before changing anything:
1. Read `AI_CONTEXT.md`, `docs/HANDOFF.md`, `AI_LOG.md`, `docs/ARCHITECTURE.md`, `docs/DEVELOPMENT.md` and `docs/ROADMAP.md`.
2. Verify the current active source branch and HEAD. The default `main` branch is a legacy v0.0.14 embedded snapshot, not the current plugin source.
3. At the latest 2026-12-16 distribution check, mirror manifest says Stable v0.0.52 and Testing v0.0.56. Candidate source branch `feature/intelligent-leveling-duty-ilvl-controller` has project version 0.0.56, while its README/CHANGELOG still say 0.0.55. The canonical AI_LOG on main is stale at v0.0.54. Verify branch HEAD, current PR, v0.0.56 Actions run and release asset before making changes.
5. Summarize verified state and the next task before editing.

Preserve existing behavior. Trace callers before removing code. For purchases, retain exact item/vendor/currency/price/reserve validation, bounded confirmation retries, inventory and currency delta verification, skipped-item failure reporting and safe AutoDuty pause. CI passing is not live-client validation.

After the task, update `AI_LOG.md`, `docs/HANDOFF.md`, `docs/ROADMAP.md` and changelog as appropriate. Report branch, commit, PR, changed files, CI evidence and outstanding in-game tests.

---

Important: do not rely on the old v0.0.54 handoff section. The Testing manifest now points to v0.0.56; reconcile version drift before editing or publishing.