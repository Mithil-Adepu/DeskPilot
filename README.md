# DeskPilot for Windows 11

**[Download DeskPilot 1.0.1 for Windows x64](https://github.com/Mithil-Adepu/DeskPilot/releases/download/v1.0.1/DeskPilot-1.0.1-win-x64.zip)** · [Release notes and checksum](https://github.com/Mithil-Adepu/DeskPilot/releases/tag/v1.0.1)

This is a supervised preview. Start with [Install or update](#install-or-update) and the [Windows acceptance guide](Development/1.0-ACCEPTANCE.md). Windows behavior, speed on the target laptop and live provider quality still need independent tests.

## Everyday desktop tasks

Start with **Inspect locally**. Use **Examples…** to load a task without executing it. In **Offline · local commands and forms**, try `read visible text`, `find text deadline`, `click Help`, `scroll down`, `scroll up`, `next tab` or `previous tab`. Reading uses static accessible text. Click requires one exact enabled button, link, menu item or tab on a complete view. Inspect again after changing tabs. For editable fields use one `label = value` per line.

**Auto** routes these commands and simple field mappings to the local engine. It asks before using Gemini for other desktop tasks. Choose Offline explicitly for private work. File planning has a separate AI button. **Show result** switches between the answer and the activity log. Hover over the run summary for review, edit and token counts.

## Multi-step tasks

Select Gemini, OpenAI or Auto, enable **Run a sequence of tasks**, and give one instruction and one visible completion phrase per line. For example, with two selected local documents containing distinct headings, try

```text
Switch to the project notes => Project milestones
Switch to the meeting notes => Meeting agenda
```

Use 1–12 stages. Each stage gets a fresh planner. The selected windows and turn budget carry over. Repeated background facts belong in context. A phrase already on the screen skips that stage. Choose unique phrases that appear only at the intended destination. A missing phrase stops the sequence even if a model claims success. Automatic edits are disabled. Stop at any time. With a pending cloud action, **Reinspect** discards the remaining actions and asks the planner again.

**Save unfinished stages on this PC** keeps one DPAPI-encrypted checkpoint in `%LOCALAPPDATA%\DeskPilot\workflow-v1.dat`. It contains the remaining instructions and phrases, which may themselves be sensitive. Completion removes it. **Load remaining** replaces the current task after confirmation. Check for partial changes, reapply corrections, select the windows again, inspect and run. Loading restores no approvals, screenshots, sharing choices or provider conversation. **Discard** removes the checkpoint. Use one instance. A crash can leave a stale checkpoint.

After a reviewed browser action, a detected new page in the same window may trigger a separate sharing prompt for cloud runs. Check the actual address and content, including same-title tabs, before accepting. The prompt invalidates remaining grouped actions. Unrecognized transitions, browser chrome, dialogs and popups may require manual intervention and a new selection. UI Automation cannot reliably distinguish every single-page change.

## Files and documents

Use **Files and documents** directly from the main panel. The offline tools work without a window target or API key. Select files, choose the destination, then preview. Review the operation list above the draft contents. **Apply plan** asks for final confirmation. Changes to the selection or instructions discard the preview.

- Group documents by extension into subfolders, add a filename prefix, move or copy files. Use the original folder as the destination to rename in place. Grouping and prefixing move the originals.
- Combine selected .txt and .md files in displayed order, or write a new multiline UTF-8 .txt or .md document. A completed desktop model response is available as editable draft text until another run or inspection.
- For natural language tasks choose a connected cloud provider on the main screen, then **Ask AI to plan** inside the file window. Example — “Copy these reports into year folders based on dates in their filenames. Leave unrecognized files alone.” A single request sends your file instruction, selected filenames, IDs and sizes. Only opt in to text if you intend to send the full selected plain text and Markdown contents. No folder paths, saved preferences or screenshots are added by this planner. Check for private data in names and instructions. API charges may apply.
- One batch supports up to 40 selected files, 128 MiB each, and up to 32,000 bytes of source text combined. Only supported document, image and media extensions appear in the picker. Only one optional folder level is supported. For moves use the same drive. File automation is intended for ordinary local folders under your control. Avoid synced, shared or concurrently modified folders.
- Execution checks SHA-256 digests, refuses overwrites and stops on detected conflicts. A batch can partially complete. Stop takes effect at operation checkpoints. **Undo last batch** restores moves if the original paths are available and moves unchanged new files into DeskPilot Recovery. Undo stops on changed data. Empty folders remain. Closing the file window discards its undo history. Preview and undo are not a filesystem sandbox or a backup.

## Work across apps

Open a document and a draft in separate windows. Use **Desktop tools** to start common Windows apps or open others normally. Select the first window and add the second under **Additional windows**. Choose a cloud provider and give one outcome, for example “Read the visible schedule, find the deadline and draft one sentence about it in the selected Notepad window. Leave it unsaved.” Review the destination and proposed text. A changed document may require fresh selection.

**Task memory** stores editable preferences on this PC when you save. Put keywords and one preference on each line, for example `summary meeting | Put owners and deadlines first.` Up to four matching notes are ranked by shared words in your goal. Check which notes appear before enabling **Send matches with this run**. Editing the task, changing providers or starting a run resets sharing. This feature is independent of **Include saved context**. Save includes keys and other settings. Delete a line and save to forget it locally. Clear saved data removes the current preview's entire settings file. Provider retention is separate.

For a window switch, Gemini can request up to six already observed static text excerpts. The review shows these excerpts, which stay in the active run and can be sent back to Gemini during it. OpenAI uses its own response history. Neither provider can write persistent notes. Keep private windows closed and do not save secrets in notes.

DeskPilot is a personal desktop assistant. Choose the windows it can work in, describe a task, review the proposed actions and watch the result. It can inspect desktop controls, work with browser pages and use the public [OpenAI computer tool](https://developers.openai.com/api/docs/guides/tools-computer-use/). You can also run Gemini or fill a form offline. The app uses C# and WPF. All model inference happens remotely, so you do not need a GPU, model download, server or browser extension.

[Windows checks](https://github.com/Mithil-Adepu/DeskPilot/actions/workflows/windows.yml) · [Source](https://github.com/Mithil-Adepu/DeskPilot)

**Supervised preview.** An AI can misread the screen or be misled by page content. Use a clean, low-risk window and stay at the keyboard. The app controls your actual Windows session. Desktop actions have no general sandbox or undo. Performance on an older i3 with 8 GB of RAM and real-world success rates have yet to be measured.

## Install or update

1. Download **DeskPilot-1.0.1-win-x64.zip** and the matching SHA-256 file from [GitHub Releases](https://github.com/Mithil-Adepu/DeskPilot/releases/tag/v1.0.1) under **Assets**. GitHub's separate source archives require building. The executable is unsigned.
2. In PowerShell, run `Get-FileHash .\DeskPilot-1.0.1-win-x64.zip -Algorithm SHA256` in your downloads folder. Compare the result with the published checksum.
3. Right-click the ZIP and choose **Extract All** into a new folder. Run **DeskPilot.exe** as a regular user. Keep its files together. The .NET runtime is included.
4. To update, close DeskPilot and open the executable from the new folder. This build uses the desktop preview settings for the current Windows account. Keep the previous executable for rollback. Delete the old application folder only when you no longer need it.

## Try a free task first

Open **Practice.html** from the extracted folder in a separate Chrome, Edge or Brave window. Keep it visible. This sample page has no server or submit action.

1. In DeskPilot, click **Refresh**, choose the **DeskPilot practice** window, then choose **Offline · local commands and forms**.
2. Click **Inspect locally**. Check that the observation lists editable fields named **First name** and **City**. If your browser reports different names, use those labels.
3. Paste both lines into **What should I do?** and select **Run task**.

```text
First name = Mira
City = Pune
```

4. Check the proposed values and choose **Allow all 2**. DeskPilot reads the values back after writing. Click **Preview** on the page yourself. You should see **Preview for Mira in Pune**.

Offline mode never calls a model. Text labels ignore trailing required stars. Reviewed Yes selections and exact options on empty exposed lists are experimental. Choose Show local timings for readback evidence. CheckValue means to inspect before retrying. Each label must identify one empty, writable text field. Matching ignores case. Missing, occupied or ambiguous fields need review. Save a task to reuse these values. To start again, reload the page and check that the fields are empty.

## Pick an AI provider

| Mode | How it works | Cost and setup |
| --- | --- | --- |
| **Gemini · accessibility + vision** | Reads named controls, roles and states. Can set up to eight independent fields per response. Window images are optional. | Paste a [Google AI Studio key](https://aistudio.google.com/apikey) in **Connections and context**. Default model is `gemini-3.1-flash-lite`. Check [pricing and free quotas](https://ai.google.dev/gemini-api/docs/pricing) for your account and region. |
| **OpenAI · computer tool** | Uses the Responses API with a screenshot and ordered computer actions. Returns the updated screen after a group. Can request a switch between selected windows. | Paste an [OpenAI API key](https://platform.openai.com/api-keys) with access to a computer-capable model. Default model is `gpt-5.4`. Check **Send window images** and confirm the paid run. [API billing](https://openai.com/api/pricing/) is separate from a ChatGPT subscription. |

The app connects directly to the selected provider. Each connection has a separate key and editable model name. ApplyMate invite codes do not work here. Keep keys out of task text and source files. If the provider rejects the model, use a supported model available to your account. No provider account or credit is bundled.

**For a low-cost laptop setup**, start with Gemini, leave images off and keep the request limit at five. Use the local inspector to check how much the app exposes. Enable images on a clean window if controls are missing. Use offline tasks for repeated forms with consistent labels.

### Try an AI task

Use an empty practice form, select a configured provider and enter this task.

> Enter Mira as the first name and Pune as the city. Click Preview and tell me what it says. Leave all other controls alone.

Put `Preview for Mira in Pune` in **Stop when this text appears**. Choose **Run task**. Check the target, text and pointer marker before approving each proposal. A successful check shows **Observed** in Activity. Other tasks to try include the following.

- In a document window, ask for a three-bullet summary of the visible instructions. Enable images if the application does not expose the text.
- Select a reference window and add a blank draft window under **Additional windows**. Ask DeskPilot to read a visible title, switch to the draft and type the title as one line. Leave both windows open.
- For application forms, give only the facts you intend to share. Ask for a draft using those facts and tell it to stop at review. Check every answer yourself. Workday, custom widgets, uploads and dialogs can need manual steps.

## Run controls

- **Inspect locally** shows the accessible controls or a selected-window capture without contacting a provider. It checks up to 550 nodes, displays up to 110 controls and truncates labels at 130 characters. Limited or inaccessible apps can show incomplete information.
- **Additional windows** allows up to five selected windows in total for cloud runs. Each switch requires review. Refresh and select a new target if a document change stops the run. Close unrelated tabs and watch for navigation.
- **Observation** shows the current controls or JPEG. Pointer actions display a target marker or drag path. Keep the target visible, avoid moving or resizing it during execution, and release modifier keys. The app checks window identity, focus and layout before input. It compares image regions for coordinate actions.
- **Allow once** runs the reviewed action. Independent empty fields and a Select All plus type gesture can share a review. Scroll through all proposed values before approving a group. Clicks, Enter and window switches get separate reviews.
- **Auto-fill empty fields** lets Gemini or offline mode fill detected empty, writable Edit fields with single-line text without prompting. Some sites save changes immediately. This option is unavailable for OpenAI pointer and keyboard input.
- **Correction** and **Skip and replan** discard the pending action and remaining group, send your correction on the next cloud request and keep the current session. You need a remaining request. Previously completed edits stay in place.
- **Stop when this text appears** checks the current accessible text, headings and status bars for a case-insensitive substring. This can stop a run before the first request if the text is already present. It does not read pixels or prove a server-side outcome. With a requested check, a completion claim without a match is labeled **Unverified**.
- **Pause** takes effect between operations. **Resume** continues. **Stop** or **Ctrl + Alt + F8** cancels remaining work. Use the button if the hotkey is unavailable. An in-flight request or native operation may finish first.
- **Request limit** defaults to five and goes up to 40. The default ten-minute timer includes pauses. Sequences can extend it to 30 or 60 minutes. Each cloud response can propose multiple actions. Offline mode counts local planning turns. Activity shows actions and reported tokens. Provider pricing varies and a request limit is separate from a spending limit.
- **Save task** stores the current goal under a name. Pick that name later to restore the goal. Select windows, expected text and permissions for each run. **Personal context** is shared only if you check **Include saved context**.

## Boundaries and privacy

Windows UI Automation handles editable fields and named controls. Native Windows input supports pointer moves, clicks, double-clicks, right-clicks, drags, vertical scrolling, single-line Unicode typing, navigation keys, native application Find and Select All. The available actions vary by provider. There is no command execution tool. Unsupported actions stop the run. Gemini can replan up to twice for a stale control detected before input. Repeated identical groups are stopped before a third attempt.

Handle sign-in, verification codes, CAPTCHAs, purchases, deletions and submission yourself. Do not select terminals, password managers, banking or administrative windows. The planner is instructed to stop at sensitive steps. Password detection is best effort. Clicks and keystrokes can still have external consequences. Use a separate browser profile with limited permissions for experiments.

- Both cloud modes receive the task, expected text, corrections, selected window titles and any included context. Gemini also receives control names, states and recent action summaries. Google may use free-tier inputs under its [terms](https://ai.google.dev/gemini-api/terms).
- Window images can include personal data, tabs and other visible content. Images are scaled to a maximum edge of 1120 pixels. OpenAI requires images and uses server-side response history during a run. Review [OpenAI data controls](https://developers.openai.com/api/docs/guides/your-data/) before using sensitive information.
- **Save on device**, saving a task and removing a task persist both keys, model names, personal context and tasks in `%LOCALAPPDATA%\DeskPilot\settings-desktop-preview.dat`. Windows DPAPI encrypts this file for the current user. Software running under that user can potentially decrypt it. **Clear saved data** deletes the local file. It cannot remove provider records.
- Normal runs keep screenshots and activity in memory. Windows CI renders a separate blank test window for layout checks. The test fixture does not load user settings.

## Build and verify

Use the .NET 10 SDK. From the repository root run the portable suite and build a self-contained executable.

```sh
dotnet run --project Checks
dotnet publish App/DeskPilot.csproj -c Release -r win-x64 --self-contained true -o publish
```

On an interactive Windows x64 desktop, run `./Verify-Windows.ps1` in PowerShell. Keep the mouse and keyboard free during the test. It opens isolated WPF windows and checks capture, control inspection, actual mouse clicks, keyboard input, readback, offline filling and a simulated OpenAI screenshot exchange. The portable suite also checks provider payloads, window selection, grouped approvals, corrections, cancellation, stale fields and completion checks.

[Windows CI](https://github.com/Mithil-Adepu/DeskPilot/actions/workflows/windows.yml) runs these tests on pushes to main. Provider responses in tests are simulated. Live model accuracy, latency, billing and compatibility across third-party applications require separate testing. This project uses public APIs and has no demonstrated performance parity with OpenAI's hosted agent.

The desktop interface, capture and input live in [App](App). The provider adapters, policy and run loop live in [Core](Core). The portable checks live in [Checks](Checks).
