# Poetics Factory v0.0.76 Beta

## Resume the current multiplayer duty after reconnect

- Fix the in-duty startup guard that previously rejected every multiplayer duty, including the supported four-player The Porta Decumana Party Finder run.
- Poetics Factory can now attach to the current The Porta Decumana duty when the selected mode is Party Duty Finder and the human party size is 0–4 (the party roster may still be rebuilding immediately after reconnect). Other duty IDs/territories remain blocked.
- Attaching marks the current duty as already in progress. The plugin will not submit a new Duty Finder registration, duplicate the party entry greeting, or start a Stylist gearset refresh from inside the duty.
- On attach, re-arm BossMod movement/action suppression and the existing party cutscene gate. Non-tanks also enter the v0.0.75 opening barrier/tank-departure wait; the plugin will not acquire the Boss target or start VNAV before the tank gate is satisfied.
- NPC Duty Support mode remains limited to the existing solo continuation path. A multiplayer group must select Party Duty Finder to attach.
- The existing solo The Porta Decumana continuation behavior is preserved.

## Safety boundaries

- Only The Porta Decumana (ContentFinderCondition row 830 or TerritoryType 348) can be attached from inside a duty.
- Party Finder attach is restricted to a light-party-sized group (no more than four human party members). An unavailable party roster does not cause an early approach; the tank and cutscene gates remain fail-closed.
- Attaching never starts a new queue while the current duty is active.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification are required. Live testing should cover a plugin reload/reconnect while inside a Party Finder Porta Decumana duty, then verify that /pf and Start selected mode reattach successfully, no new queue is created, and the opening tank/cutscene safety gates still hold.
