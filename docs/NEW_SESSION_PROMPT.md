# New Session Prompt — Poetics Factory

Paste this into a new ChatGPT conversation to continue development.

---

We are continuing development of **Poetics Factory**.

Repository: https://github.com/sif941025/PoeticsFactory

Before changing anything:
1. Read `AI_CONTEXT.md`, `docs/HANDOFF.md`, `AI_LOG.md`, `docs/ARCHITECTURE.md`, `docs/DEVELOPMENT.md` and `docs/ROADMAP.md`.
2. Verify the current active source branch and HEAD. The default `main` branch is a legacy v0.0.14 embedded snapshot, not the current plugin source.
3. At the 2026-12-16 handoff, active source is `fix/vendor-navigation-and-multi-purchase-v0.0.54`, source HEAD recorded as `2775b25dd8364511c63d9e2a9e0d98b933d1231c`, PR #12 Open/Draft/not merged.
4. Verify release channels: Stable v0.0.52; Testing v0.0.54. Confirm latest Actions, release and mirror metadata rather than assuming these values remain current.
5. Summarize verified state and the next task before editing.

Preserve existing behavior. Trace callers before removing code. For purchases, retain exact item/vendor/currency/price/reserve validation, bounded confirmation retries, inventory and currency delta verification, skipped-item failure reporting and safe AutoDuty pause. CI passing is not live-client validation.

After the task, update `AI_LOG.md`, `docs/HANDOFF.md`, `docs/ROADMAP.md` and changelog as appropriate. Report branch, commit, PR, changed files, CI evidence and outstanding in-game tests.

---