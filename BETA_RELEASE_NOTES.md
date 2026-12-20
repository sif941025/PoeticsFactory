# Poetics Factory v0.0.84 Beta

## Resume farming when a partial gear exchange runs out of Poetics

- If the threshold-triggered gear exchange successfully buys some selected gear but then stops because the next item costs more Poetics than the remaining spendable balance, the previous farming mode now resumes automatically.
- The plugin refreshes the live Poetics balance and calculates a safe retry threshold from the configured purchase threshold and the exact remaining currency shortfall (including the configured reserve).
- Farming resumes in the same mode that was active before the exchange: NPC Duty Support or Party Duty Finder. Once the retry threshold is reached, the plugin stops queueing, returns to the vendor workflow and continues purchasing the remaining checked gear.
- When the reserve or current balance would otherwise cause an immediate retry loop, the higher retry threshold prevents repeated vendor trips without earning more currency.
- If the required retry balance exceeds the 2,000 Poetics cap, or the balance cannot be read safely, farming remains paused with an explicit diagnostic rather than looping.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game test: begin with enough Poetics to purchase some selected pieces but not the final piece; confirm the plugin returns to the original farming mode, queues the next duty, reaches the retry threshold, then reopens the vendor and continues the remaining exchange.
