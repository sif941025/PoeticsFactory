# Poetics Factory v0.0.71 Beta

Public Beta bug-fix release for Party Finder confirmation and combat movement ownership.

- Fix the Skippy safety gate: only block the Commence button when public-duty Skippy protection is required and still unverified. When protection is disabled or outside its configured scope, the auto-confirm flow proceeds normally.
- Preserve Skippy temporary disable/restore behavior whenever protection is required.
- Preserve the v0.0.70 Commence retry loop, native button event validation and queue-acceptance acknowledgement.
- Restrict VNAV to the initial approach to the first Boss in each duty. Once the approach reaches range and BossMod receives movement control, VNAV stays out of combat movement for the rest of that duty.
- Dodges, knockbacks, mechanics, Boss distance changes, target changes and later phase/cutscene gates do not trigger another VNAV path request.
- During later cutscene/phase gates, BossMod is paused for safety and then re-enabled after the normal party cutscene and Skippy checks; VNAV does not take over again.
- The one-time VNAV latch resets only when the duty/automation lifecycle resets for the next run.
- Keep the three-second party cutscene-clear grace and BossMod combat protection.

Windows .NET 10 / Dalamud API 15 build and live-client verification are required.