# Windows validation pending
This machine runs Linux and cannot operate the physical laptop. No current build results for Brave, Chrome, Edge, WPF, focus, DPAPI, hotkeys, live providers or resource usage. No GitHub workflow was triggered.

Keep the installed baseline. Extract the candidate into a separate directory. In PowerShell run Get-FileHash on the ZIP with -Algorithm SHA256 and compare to the supplied checksum. Open DeskPilot.exe as a regular user. Do not run the baseline and candidate simultaneously for the hotkey comparison.

Interactive fixture commands from the extracted folder, with keyboard and mouse idle

```powershell
(Start-Process .\DeskPilot.exe -ArgumentList '--smoke-test' -Wait -PassThru).ExitCode
(Start-Process .\DeskPilot.exe -ArgumentList '--practice-test' -Wait -PassThru).ExitCode
```

Smoke uses disposable WPF controls including three reviewed and three automatic pairs. The practice runner opens installed Chrome, Brave and Edge from standard paths with temporary user data directories and a unique local page per trial. It simulates review approvals only in its isolated fixture, checks both accessible values and clicks Preview. It writes numeric timings and outcomes to %LOCALAPPDATA%\DeskPilot\Trials\<run>\results.jsonl. Allow disk space for profiles and several minutes for startup prompts or timeouts. Close the test controller to cancel. Review the JSON after testing. Do not share browser profiles. A missing browser or startup failure is incomplete. Exit zero requires 18 successful trials. Confirm actual approval UX and single mutation counts independently.
