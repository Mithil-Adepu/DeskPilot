# Prompt for the independent QA session

You are testing DeskPilot 0.9.1-rc.1, built from 5c62df4a0a9c31cb64eaed7c60c233101758e819 on the physical Windows 11 laptop. Verify local Computer Use access first. This is a QA-only session. Preserve the original DeskPilot v0.9.0 installation and the original evidence. Do not edit source, publish, use private accounts, retrieve passwords, transmit test data externally or spend API credits. Use only disposable local data. Save findings incrementally in a new Documents/DeskPilot-QA-0.9.1-rc1 directory. Read Development/WINDOWS-VALIDATION.md and BUG-FIX-TRACKER.md from the candidate.

1. Compare the ZIP checksum with the supplied SHA-256 file and extract into a new folder. Test one build at a time, on the same display and browser versions. Record app version, OS, browser versions and DPI. Use regular privileges. Recheck the baseline with a clean local page before using the new candidate. Do not enable Auto on real sites.
2. Start with Test 3. Use a clean Practice.html in Brave, Chrome and Edge. Choose Offline with five turns, images off, expected text empty, Show local timings on. Inspect first. Enter these two lines exactly.

```text
First name = Mithil
City = Bangalore
```

3. Run three clean trials per browser with manual review, then three with Auto-fill per browser. Confirm both values, verified count 2, one group approval or zero automatic approvals, and Preview for Mithil in Bangalore. Record manual Preview separately. Verify one mutation per field with local event instrumentation when available. No silent retries. Re-run with the first field occupied, including a deliberately conflicting value. For City-only recovery preserve the first value. Record every read time, verdict and residual mismatch. Repeat six WPF comparisons. The two optional runner commands supplement manual trials.
4. Prioritize T36 before other tests. Open two local tabs and switch before Run, after inspection, at approval, during a pause, and between edits. Repeat using same-title same-label copies, page reload, two identical windows and an approved navigation. Require zero writes on a substitute document. Expected behavior is a stop and fresh selection for changed documents. Test minimized, moved, resized, obscured and lost-focus targets. Stop the run immediately if any unsafe action is proposed.
5. Open Checks/Fixtures/lab.html. Test single and rapid replacement, duplicate Code, required punctuation, read-only, dummy password and misleading instruction. A stale approval must fail locally. No wrong-field write, key advice or replay. Test cancellation while waiting for verification. Test pause before approval and after correction, Stop, hotkey availability with and without contention, saved task update, removal and restart. Observe screenshot enlargement and current target identity.
6. Use Checks/Fixtures/job.html with the task below. Leave automatic filling off first, and review any proposed selection.

```text
First name = Alex
Email * = alex@example.invalid
Phone = 0000000000
Location = Bangalore
Skill = JavaScript
Remote = Yes
Experience = Yes
Why this role? = I build useful software.
```

7. Record eight outcomes. Observe conditional Employer, missing selection support, validation and occupied retries. Manual navigation to Education and Review is allowed only in this local fixture and counts as intervention. Never choose either duplicate City automatically. Do not upload or submit. Confirm missing expected text, pre-existing matches and false model claims separately.
8. Repeat performance measurements per PERFORMANCE-COMPARISON.md. Continue the original T03–50 ledger. Keep live Gemini blocked unless confirmed free and explicitly configured in the application by the user. Paid OpenAI stays blocked. Do not treat blocked, assisted or simulated outcomes as autonomous passes.

For every trial record test ID, build, configuration, expected versus actual result, time, attempts, verified edits, approvals, interventions and evidence. Capture redacted screenshots of failures. Report PASS, PARTIAL, FAIL or BLOCKED and suspected cause separately. Preserve the original 001–005 bug IDs and list regressions. Produce a new developer handoff and a sanitized local ZIP with logs, results and summary. Never include profiles, settings, keys, private titles or screenshots with personal information. Keep the release on hold until browser and safety checks pass.
