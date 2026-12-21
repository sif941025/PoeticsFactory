# Poetics Factory v0.0.89 Beta

## Separate live farming state from the previous exchange result

- The Gear tab now has a dedicated **Current farming status** section showing whether automation is active, the actual active farming mode, and the current controller status.
- For Party Duty Finder, a queued state is explicitly labelled **Queued — waiting for a match**. The UI explains that the queue request has been sent and that a Commence prompt is only expected after Duty Finder finds a party.
- The Gear tab now shows **Last gear exchange result** as historical information, independently from the current farming state. An insufficient-Poetics result is clearly marked as the previous exchange attempt and, when automation is active, the UI confirms that control has returned to farming.
- The effective next exchange threshold and the missing-selected-gear state are also displayed directly in the Gear tab.
- This is a UI/status clarification only. It does not change Duty Finder queue submission, Commence confirmation, or the existing farming / exchange handoff logic.

## Preserved behavior

- v0.0.88 10 Hz state-machine scheduling, bounded cross-plugin IPC and managed-exception safe-stop recovery.
- v0.0.87 exact NPC item-level Weapons dialogue routing and strict live Item ID validation.
- v0.0.86 repeatable Poetics threshold cycle.
- v0.0.85 persistent native Party Finder Commence prompt handling.
- v0.0.84 recovery after a partial exchange runs short of spendable Poetics.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game UI validation: after a partial purchase stops for insufficient Poetics and Party Finder farming resumes, the Gear tab must show automation active / queued waiting for a match, while the previous exchange shortfall remains displayed separately as historical status.
