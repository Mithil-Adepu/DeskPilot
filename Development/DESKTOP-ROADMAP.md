# General Windows agent
Target outcome on an 8 GB i3 laptop is a single instruction that can gather evidence in selected apps, plan, carry facts between windows, act, verify and explain incomplete work. Job applications are one scenario among many.

## Local 0.10.0-dev.1
User-authored task notes in DPAPI settings, local keyword selection, per-run excerpt recall for Gemini, Windows app shortcuts, more Gemini gestures, metadata batching, fewer fixed waits and final expected-text reinspection. The preview has separate settings. No silent access to additional apps.

## Remaining work
- Distinguish selected apps from changed documents and temporary dialogs. Restore interrupted work only after checking fresh state.
- Support longer document authoring and file organization with explicit scopes, conflict detection and reversible operations.
- Improve planning for multi-app research, comparison, drafting, calculator work and troubleshooting. Keep source facts separate from model deductions and display evidence for completion.
- Evaluate retrieval precision before adding heavier local models. Keep screen capture transient and keep remembered items inspectable and removable.
- Reserve full Windows user acceptance for the integrated version. Measure cold and warm p50 and p95, task completion, incorrect actions, false completions, interventions and cost per verified task. Test documents, browsing, utilities, files and forms separately. Record unsafe actions separately from ordinary errors. No provider parity or performance claims without comparable trials.

## Local 0.11.0-dev.1
Added selected-file planning with offline templates, one-request Gemini or OpenAI proposals, editable desktop results, conflict checks, verification and session undo. File plans never launch programs or follow paths supplied by a provider. Tests use temporary local files and mock network handlers. Real Windows activation, file dialogs, locked files, reparse points and UI timing remain on the integrated acceptance checklist. Next focus is controlled browser navigation across documents and temporary dialogs.

## Integrated local builds through 1.0

| Build | Implemented | Windows acceptance needed |
|---|---|---|
| 0.12 | Reviewed browser tab changes and renewed page scope | Same-title pages, redirects, overlays |
| 0.13 | Shared turn budget and visible stage checks | Multi-app sequences with distinctive text |
| 0.14 | User-directed inspection and bounded pre-input replanning | Resizing, replacement and pause |
| 0.15 | Deterministic local commands with consent for Gemini fallback | Routing, privacy and provider costs |
| 0.16 | Encrypted remaining stages, fresh authorization and longer timers | Restart and partially executed stages |
| 0.17 | Examples, usage summary and result viewer | Small screens and scaling |
| 0.18 | Batched UIA metadata, fewer image copies and content-based loop detection | Latency and memory on the i3 |
| 0.19 | Browser focus containment, disabled-window stop and integrated failure tests | Native input, dialog handling and tab isolation |
| 1.0 | Combined validation package and acceptance instructions | See [acceptance guide](1.0-ACCEPTANCE.md) |

History above records earlier plans. Open research includes planning quality, persistent memory beyond keyword notes, difficult nested dialogs and reliable browser identity. No physical release sign-off yet.
