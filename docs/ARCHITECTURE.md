# Architecture Notes — Poetics Factory

These notes are a verified high-level map from the repository README and active-branch changelog. They are not a substitute for inspecting current source code.

## Functional areas

- Farming orchestration: Party Duty Finder and NPC Duty Support flows, duty lifecycle, thresholds, reserve and stop/retry behavior.
- Gear planning: combat job, gear family/level/slot filters, selected gear and owned-item awareness.
- Vendor routing: built-in Poetics vendors for Ironworks, Shire, Scaevan, Cryptlurker and Credendum; vendor travel uses Lifestream and VNAV as documented in recent changelog entries.
- Exchange UI integration: native Currency Exchange / Item Exchange addon readers, live offer matching, category navigation and purchase dispatch.
- Purchase state machine: request native exchange, validate SelectYesno, dispatch registered native UI event with bounded retries, then verify inventory and currency deltas.
- External integrations: BossMod/VBM, vnavmesh, TextAdvance External Control IPC, optional NightmareXIV Stylist.

## Purchase invariants

- The live game offer is authoritative; saved gear plan is only intent.
- Match exact target Item ID and validate the selected vendor/page.
- Reject ambiguous or zero-cost offers.
- Check current Poetics, configured reserve, owned quantity and requested quantity before purchase.
- Validate the native confirmation dialog against expected item, currency and exact total.
- Bound retries and stop if transaction signals change.
- Verify both inventory increase and expected currency decrease before marking success.

## Runtime ownership

- Movement: VNAV approaches the vendor/target; BossMod must not simultaneously own movement during that phase. Inspect current code for exact ownership protocol.
- TextAdvance: external-control ownership must be temporary and always released on every exit/failure/unload path.
- Game UI: use the current native addon and registered event data; do not assume addon layouts remain stable across client updates.

## Source inspection checklist

Before changing any area, locate:
- Plugin entry point and service registration.
- Configuration model, serialization and migrations.
- Farming controller/state machine.
- Vendor profiles and travel controller.
- Live addon readers and callback/event dispatch.
- Purchase queue and inventory/currency verification.
- IPC wrappers and dependency readiness checks.
- UI windows and command handlers.
- CI build, manifest/version validation and release packaging.

Record actual source paths and key types here after verifying them in the current branch. Do not guess filenames or namespaces.
