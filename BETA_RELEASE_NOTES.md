# Poetics Factory v0.0.73 Beta

Automatic melee Limit Break support for The Porta Decumana.

- Add an independent, enabled-by-default setting for automatic melee Limit Break.
- Restrict native Limit Break use to melee DPS jobs while inside The Porta Decumana; other roles and other duties are never targeted.
- During phase one, use the highest currently available melee LB when at least one gauge bar is full.
- Detect the phase-one intermission and reserve phase-two LB use for the actual Ultima hard-enrage cast. Require the actual full party-size gauge before dispatching the matching highest melee LB (LB2 in this four-player duty).
- Resolve the Ultima cast by its English Action sheet name and low-health cast window rather than relying on an unverified hard-coded action ID.
- Throttle every action evaluation/dispatch attempt to at most once every 3 seconds.
- Track player movement on every framework update and wait for a 900 ms movement-quiet window before sending LB; never send LB while VNAV owns movement, before the BossMod combat handoff, while in a cutscene, or while the player is already casting.
- Monitor the shared party LB gauge after dispatch. Lock duplicate sends until gauge consumption is observed or an 8-second confirmation timeout expires.
- Retain v0.0.72's VNAV stop-on-combat, Skippy safety, three-second cutscene grace and Party Finder commencement protections.

## Validation notes

Windows .NET 10 / Dalamud API 15 CI build and package verification are required. Live-client testing is still required to confirm that the Ultima cast row resolves correctly in English client data, melee LB targeting works in both Duty Support and Party Finder, and no LB attempt interrupts BossMod dodge movement. BossMod does not expose a public dodge-state flag through the IPC used by this plugin, so the movement-stability guard is a conservative safeguard rather than perfect dodge detection.
