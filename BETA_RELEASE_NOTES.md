# Poetics Factory v0.0.70 Beta

Public Beta bug-fix release focused on Duty Finder Party Finder auto-confirmation. The Skippy integration from v0.0.69 is retained unchanged.

- Keep Skippy temporary disable/restore behavior and the party cutscene/BossMod safety gates.
- Retry the native Duty Finder Commence click every 500 ms for up to five seconds while the ready prompt remains open.
- Re-fetch the live ContentsFinderConfirm addon and button on each attempt; wait for the button to become enabled.
- Validate the button's owning addon event, pass initialized AtkEventData, and preserve the registered AtkEvent payload.
- Do not treat a dispatched click as a successful acceptance. Wait for the Duty Finder queue to report Accepted or for an actual area/duty transition.
- After the bounded retry window, leave the prompt for manual confirmation and report a clear diagnostic instead of silently stalling.

Windows .NET 10 / Dalamud API 15 build and live-client verification are required. Skippy behavior is intentionally not changed in this release.