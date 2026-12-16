# Development Workflow — Poetics Factory

## Before editing

- [ ] Confirm active branch and HEAD SHA; do not silently switch to `main`.
- [ ] Read `AI_CONTEXT.md` and `docs/HANDOFF.md`.
- [ ] Read relevant source, configuration/migration code and tests.
- [ ] Inspect recent commits, open PRs and latest Actions run.
- [ ] Identify a reproducible failure or precise acceptance criteria.

## Change policy

- Keep changes narrowly scoped.
- Preserve existing behavior unless the task explicitly requests a behavior change.
- Avoid broad refactors during bug fixes.
- Do not remove diagnostics until the root cause is understood and regression coverage exists.
- Preserve user configuration and migration compatibility.
- Never add test-only purchase paths that diverge from production behavior unless explicitly required and clearly isolated.

## Validation

Run the project's actual restore/build commands on Windows with the supported SDK. Also:
- Run all relevant automated tests.
- Inspect compiler warnings/errors and GitHub Actions logs.
- Verify project, assembly, plugin manifest and release versions agree.
- Review the diff for accidental file deletion, unrelated formatting churn and API changes.
- Mark game-client tests as NOT RUN until actually performed by a human in FFXIV.

## Purchase-specific test checklist

- Correct vendor and territory.
- Correct shop route/category/subcategory.
- Exact target item visible in live offers.
- Correct localized name, item ID and currency.
- Non-zero exact unit and total cost.
- Reserve threshold and available balance respected.
- Existing inventory quantity and requested quantity correct.
- Confirmation dialog matches the expected transaction.
- No duplicate confirmation after transaction signals change.
- Inventory increase and expected currency decrease both verified.
- Stop/logout/unload during transaction leaves no stuck controller or external control.

## Release checklist

- [ ] CI build and tests pass.
- [ ] Package contents and manifest are valid.
- [ ] Version numbers match across project, assembly and manifest.
- [ ] Changelog updated.
- [ ] Release channel and tag verified.
- [ ] GitHub release/assets checked.
- [ ] Live-client test status clearly stated.
- [ ] Handoff and roadmap updated.
