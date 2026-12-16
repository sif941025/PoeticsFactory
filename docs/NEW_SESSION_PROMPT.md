# New Chat Session Prompt — Poetics Factory

Paste this into a new ChatGPT conversation when continuing development:

---
We are continuing development of **Poetics Factory**.

Repository: https://github.com/sif941025/PoeticsFactory  
Active development branch (verify before use): `test/v0.0.21-vnav-vendor-approach`

Before proposing or editing anything:
1. Read `AI_CONTEXT.md`.
2. Read `docs/HANDOFF.md`, `docs/ARCHITECTURE.md`, `docs/DEVELOPMENT.md` and `docs/ROADMAP.md`.
3. Verify current branch HEAD, project/manifest version, recent commits, open PRs and latest GitHub Actions run. The handoff can be stale.
4. Inspect the actual current source for the task. Do not rely on old chat history or assume README/main represents the active branch.
5. Summarize verified current state and identify the single next task before changing code.

Preserve all existing functionality. Do not remove or broadly refactor code without tracing dependencies and explaining the impact. For purchase logic, preserve strict item/vendor/currency/price/reserve checks, bounded confirmation retries, and inventory + currency delta verification. CI passing is not live in-game validation.

After the task, update `docs/HANDOFF.md`, `docs/ROADMAP.md` and changelog as appropriate. Report exact branch, commit/PR, changed files, build/test evidence and remaining in-game tests.
---