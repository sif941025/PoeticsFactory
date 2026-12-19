# Poetics Factory v0.0.75 Beta

## Party Finder opening barrier safety

- In multiplayer Party Finder, non-tank characters remain stationary at duty entry instead of allowing BossMod/VBM to select and attack the Boss immediately.
- Temporarily pause BossMod global AI and deactivate the separate VBM AI preset, including its independent AutoTarget module. Boss target locking and VNAV approach remain blocked during this wait.
- Arm tank tracking only after the party tank enters combat or the Boss targets the tank. This engagement signal is used as confirmation that the opening barrier has cleared; the tank position baseline is captured only after this signal.
- Wait for the tank to advance from the post-barrier baseline before resuming global AI and restoring VBM AI. The existing VNAV movement/action gate and party cutscene/Skippy protections remain in force until their normal handoff.
- If the party tank object is unavailable, keep waiting; do not use a timeout fallback that could cause an early approach.
- Tank-role players keep the existing behavior. NPC Duty Support is not changed.

## Detection note

The plugin does not directly inspect the blue barrier's visual object. As in Guildhest Looper v1.2.24, it infers that the barrier has cleared from the party tank entering combat or the Boss targeting that tank. It then records a clean tank-position baseline and waits for actual tank movement.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification are required. Live-client testing should confirm that non-tanks remain stationary before the tank engages, no Boss target or attack is acquired during the wait, tank movement releases the gate, and existing cutscene/VNAV handoff still behaves correctly. Confirm tank jobs and NPC Duty Support are unchanged.
