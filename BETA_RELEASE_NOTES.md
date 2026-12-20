# Poetics Factory v0.0.85 Beta

## Make Party Finder Commence confirmation more resilient

- Start the Duty Finder retry timer only after a native Commence click was successfully dispatched. Addon loading, a disabled button, Skippy preparation or an unavailable native button event no longer consumes the confirmation retry window.
- Extend the fast retry phase to 15 seconds and 30 successful native click dispatches.
- When the fast retry phase is exhausted, continue attempting confirmation once per second while the live Commence prompt remains available. The plugin no longer gives up automatic confirmation after five seconds while the prompt is still open.
- Detect a visible native `ContentsFinderConfirm` prompt directly as an additional trigger, even when the Duty Finder queue-state flags have not yet synchronized. The visible addon is still validated for readiness and button interactivity before dispatch.
- Keep checking Duty Finder queue state and the actual duty area transition as the only success signals; dispatching a click is not treated as acceptance.
- Rate-limit repeated warnings when the native Commence ButtonClick event is missing or ambiguous, so logs remain useful during retries.

## Preserved behavior

- v0.0.84 partial-exchange Poetics shortfall recovery.
- v0.0.83 missing-item-aware NPC routing and VNAV-assisted vendor reopening.
- Existing Skippy public-duty safety gate and BossMod movement safeguards.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game test: allow a Party Finder Commence prompt to appear, verify that automatic confirmation continues until queue state becomes Accepted or duty entry begins, and verify that click dispatch alone is never reported as acceptance.
