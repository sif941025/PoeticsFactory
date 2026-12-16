# Architecture Notes — Poetics Factory

This is a verified functional map; inspect actual source paths and types on the active branch before editing.

## Main subsystems

- Duty automation: Party Duty Finder and NPC Duty Support registration, commence, completion and re-queue.
- Automatic Leveling: level milestone monitoring (50/60/70/80/90), per-job gear-plan readiness and exchange orchestration.
- Gear planner: job, gear family, level, slot, selected item and target quantity management; owned-item protection.
- Vendor routing: built-in Ironworks, Shire, Scaevan, Cryptlurker and Credendum vendors.
- Navigation: Lifestream travel and VNAV player-side approach to the live NPC; explicit hand-off to BossMod.
- Exchange reader: native Currency Exchange / Item Exchange addon parsing, live item matching and category navigation.
- Purchase engine: validated request, native confirmation dispatch, bounded retry, inventory/currency delta verification and queue progression.
- AutoDuty bridge: pause before exchange, remain paused after failure/partial result, resume only on validated completion or explicit action.
- TextAdvance: temporary External Control IPC.
- Optional Stylist: gearset refresh/hand-off after purchases.

## Purchase invariants

- Live shop data is authoritative, not saved plan data.
- Exact target Item ID and vendor route must match.
- Reject zero-cost, ambiguous, stale or unreadable offers.
- Check current balance, reserve, requested quantity and owned quantity.
- Validate confirmation dialog item, currency and exact total.
- Bound native event retries and stop retries as soon as transaction signals change.
- Verify both inventory increase and exact currency decrease.
- Skipped selected items make the overall workflow Failed.

## Runtime ownership

- VNAV owns movement during vendor approach; BossMod must not compete and receives control only at the intended hand-off.
- TextAdvance external-control ownership is temporary and must be released on all termination paths.
- Native addon layouts and event registrations can change with game patches; inspect current addon readiness and registered events.
- AutoDuty must not resume after incomplete or failed exchange.

## Source mapping checklist

Before code changes, map actual current source paths for controller/state machine, vendor opener, live addon readers, purchase queue, IPC wrappers, configuration migrations, UI and CI workflows. Update this document with verified paths only; never invent type or file names.


## Latest version note — 2026-12-16
The mirror manifest currently lists Stable v0.0.52 and Testing v0.0.56. The versioned candidate branch is `feature/intelligent-leveling-duty-ilvl-controller`; verify its HEAD and current source before changing architecture or build assumptions. The v0.0.56 UI refresh is described in the mirror manifest; live game validation remains outstanding.
