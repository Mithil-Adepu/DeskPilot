# DeskPilot

A native Windows 11 x64 desktop assistant for a personal laptop. WPF draws the interface, Windows UI Automation reads controls and Gemini proposes one action at a time. No local model or discrete GPU is required. Memory use on an 8 GB i3 laptop has not yet been measured.

**Early preview.** Cross-compiled for Windows from Linux. Portable tests use fake windows and a simulated Gemini response. Native input, accessibility and live planning still need validation on Windows. Keep a backup of important work.

## First run

1. Extract the entire Windows release ZIP into a folder you control. Run DeskPilot.exe as a normal user. The build is unsigned. Check its SHA-256 checksum before running. The GitHub source ZIP requires building first.
2. Open the bundled Practice.html in Chrome or Brave. Keep it visible beside DeskPilot. Click **Refresh** and select the practice window.
3. Choose **Inspect locally** to check the first 30 accessible controls. This operation works without a key. If the fields are missing, enable accessibility support in that application or try another app.
4. Under **Gemini and personal context**, enter your own [Google AI Studio key](https://aistudio.google.com/apikey). This app talks directly to Google. An ApplyMate invite cannot be used here. Start with a free-tier project without billing. Check the current [model pricing](https://ai.google.dev/gemini-api/docs/pricing) and [data policy](https://ai.google.dev/gemini-api/terms). **Save on device** is optional.
5. Keep automatic edits and images off for the first test. Set the budget to 5 and try this goal.

> Enter Mira as the first name and Pune as the city. Click Preview. Tell me what the preview says.

6. Select **Run task**. Check each proposed action before clicking **Allow once**. The expected result is “Preview for Mira in Pune”. Use **Stop** or **Ctrl + Alt + F8** to cancel remaining work. If registration of that shortcut fails, use the button. Cancellation cannot undo an action already dispatched.

## Controls and costs

- Choose up to four additional open windows. Each switch requires approval. New windows and dialogs may require stopping and refreshing. A selected browser window can change tabs and pages. Keep unrelated tabs closed.
- Each step makes one Gemini request, including waits and completion checks. The default cap is five. Maximum 40 per run with a ten-minute cancellation timer. A slow accessibility provider can delay cancellation. Two repeated identical actions cause a pause before a third attempt.
- The planner can set supported Edit values, click controls, scroll, press a small set of navigation keys, switch targets or ask for help. It has no shell command tool. Clicking or pressing Enter may have immediate external consequences. Approve only intended actions. The model can misread an interface or follow malicious page text despite instructions.
- Optional automatic filling applies only to single-line text in detected empty, writable Edit fields. Websites may save changes immediately. Text editors without a Windows ValuePattern may require manual typing.
- Vision mode sends a JPEG of the target window each step. A red marker shows proposed coordinate clicks. Images that change before execution cause a stop. Animated or GPU-rendered windows may capture poorly. If a window loses focus, is covered or is minimized, move it into view and retry.
- Save frequently used goals by typing a name beside **Save task**. Saved tasks and settings share one encrypted file. Saving or removing a task also saves the current key, model and context. Use **Include my saved context** to send personal preferences for a run. Click **Clear saved data** to delete local settings.

## Privacy

Gemini receives the goal, approved window titles, current control names and roles, empty/editable flags, and up to six recent action summaries. Optional context and images may contain sensitive data. Password detection is best effort and only covers the inspected portion of the accessibility tree. Avoid private, credential, financial and administrative windows. The model is instructed to leave authentication, submission, purchases and destructive actions to you. This is not an isolation boundary.

Settings are encrypted using Windows DPAPI for the current user at `%LOCALAPPDATA%\DeskPilot\settings.dat`. Other processes running as that user may be able to decrypt them. No screenshots or activity logs are intentionally saved by DeskPilot. The repository contains no user profile or provider credentials.

## Build and verify

Install the .NET 10 SDK. From the repository root run the following commands.

```sh
dotnet run --project Checks
dotnet publish App/DeskPilot.csproj -c Release -r win-x64 --self-contained true -o publish
```

The Windows executable and runtime are in publish. Keep all files together. The portable checks exercise the action policy, switching, cancellation, request budgets, repeated-action handling and HTTP serialization. The practice fixture is for manual Windows testing.

- [Core](Core) contains the planner, action policy and window routing.
- [App](App) contains Windows input, accessibility, screen capture, settings and controls.
- [Checks](Checks) contains the portable tests.
