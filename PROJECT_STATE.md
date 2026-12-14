# Phase 3 · 15 December 2026

Branch feature/phase3-document-intelligence starts at Phase 2.1 commit 53ffa94. Baseline verification found 94 passing tests. Schema 5 preserves existing records and adds transactional extraction caching. Native PDF, hybrid routing, DOCX and optional CPU OCR share a review flow in Library, Thesis Builder, Reformatting and Academic Agent. Research Brain shows linked source status and results. See [setup, backend choices, limits and measurements](docs/PaddleOCR.md).

Local verification used Windows 11 Pro x64, .NET SDK 10.0.401 and synthetic fixtures. Restore, Debug and Release builds and all 118 tests passed. Both Debug and published Windows Release passed --smoke and --smoke-reopen in sequence. The WPF checks saved a corrected table and embedded picture, removed the source, reopened the thesis and checked provenance. The separate opt-in Debug run verified real worker cancellation and recovery, two Arabic lines from scanned page 4, a nine-cell table and an equation. The model environment is staged for qualification and excluded from the shipped app. Ordinary CI uses no model or external inference. WPF captures 01–14 show the native workflow. Captures 15–19 require real inference. Artifacts remain local.

The Windows PDF renderer caused a Radeon driver fault during the hybrid smoke check. Switching to CPU Skia resolved the repro. The first layout parser needed quadrilateral and overlap handling. Worker cancellation exposed a disposed timer and was retested after correction. This is limited CPU qualification. Manual UI and installation walkthroughs, broad document accuracy, physical DPI and long-job reliability remain open. Keep Phase 4 gated on explicit authorization.

# Phase 2.1 · 14 December 2026

Branch fix/phase2-1-workspace-refinement builds on 0e0c9c1. Previously most Insert commands were disabled and the surface captured paragraphs and runs. The shared WPF editor now persists structured objects and lists. Thesis rows use fixed action columns. Library removal checks dependencies and queues failed cleanup. Schema 4 preserves existing sections. See [commands and limits](docs/Workspaces.md).

Local Windows restore, Debug and Release builds (zero warnings or errors), publish and all 94 tests passed. Coverage includes a populated schema 3 upgrade, table undo and redo, picture isolation and locked files. Debug and published Release both passed --smoke followed by --smoke-reopen. The WPF harness checked cell text, captions, resized picture, equation, symbol, link, footnote, breaks and header across section changes and process restart. Library cancellation and deletion preserved the external fixture. Fifteen phase21 captures cover commands, menus, structure, dialogs, Arabic RTL with a French document and both themes.

Automated UI checks used isolated data and supplied the picture path directly. Manual input, physical scaling, live services and large documents remain unqualified. No Phase 3 work started.

# Academic workspace redesign · 14 December 2026

Branch feature/academic-workspace-redesign extends Phase 2 commit dde6b75. The starting Windows build and 69 tests passed. Research Brain now manages projects, subjects, sources and knowledge. Academic Agent provides the conversation UI. Both reuse the same planning, memory and provider services. Thesis Builder and Reformatting share a section-aware WPF ribbon editor. See [operations and limits](docs/Workspaces.md).

Local validation on Windows passed NuGet restore, Debug and Release builds with zero warnings and errors, all 81 tests, Debug WPF launch, published Release executable launch and a second published process reopening the isolated database. The smoke harness exercised the thesis form, attachment and draft controls, formatted chapter text, child isolation, autosave, navigation, appearance settings and preview. It captured 16 WPF views using temporary fixtures. Logical sizes included 683 × 384 through 1920 × 1080. CI runs the test suite and published WPF checks. Consult GitHub Actions for the current push outcome.

Physical display scaling, live microphone accuracy, provider inference, long-document load and manual end-to-end interaction remain unqualified. Local Windows desktop recognizers were registered for English and French. Arabic recognition was unavailable on this host. Some technical labels remain English. No OCR, indexing, autonomous execution, advanced export or Phase 3 work was initiated.

## Historical validation

# Phase 2 status · 14 December 2026

Branch phase2/ai-research-brain-core starts at verified Phase 1 commit 309529c. Phase 1 built with zero warnings or errors and passed its original 14 tests before edits. The prior GitHub run was successful. Windows hardware matches the baseline below.

## Implemented and validated

* Central provider configuration and DPAPI key lifecycle, three streaming protocols for nine profile types, explicit discovery and inference checks, local-only enforcement, per-attempt remote consent and sequential routing.
* Research Brain chat and studio actions, bounded academic prompts, deterministic intent, planning and validation, project memory, safe Markdown subset, schema-checked flashcards and isolated read-only registry. SQLite schema 2 upgrades version 1 in a transaction.
* Restore, Debug and Release builds passed locally with zero warnings or errors. All 69 tests passed under the Windows user account, including the original 14. Provider tests use deterministic HTTP fixtures. Cancellation between buffered SSE events was fixed and covered.
* Debug WPF and published Release executable both exited 0 in isolated smoke mode. Exercised temporary profile creation and removal, thesis creation and opening, seven views in three languages and two themes, image import, Library search and preview. Inspected actual Research Brain and AI Providers window captures. No manual interactive walkthrough or physical multi-DPI validation.
* Windows workflow publishes the framework-dependent executable and test results. See GitHub Actions for the latest push result.

## Open verification and limits

No real API key was used and no live inference was performed. No running Ollama or LM Studio process was detected. Verify live accounts and server-specific capabilities with the [manual guide](docs/ResearchBrain.md). Model support, first-page discovery, local server forwarding, text-only rendering, approximate context budgeting and citation heuristics remain limitations. Chat data is local plaintext. Keep secrets out of prompts. No scientific verification, OCR, RAG, model downloads, production agent execution or advanced editor. Phase 3 requires explicit authorization.

---

## Historical Phase 1 status · 14 December 2026

Branch phase1/application-foundation builds on GitHub main 9f0eb2d. The local folder initially had no project repository. The matching remote provided README and a ZIP identical to the downloaded export. Seven HTML views and the design guide were extracted to design/stitch. No reference screenshots or component sheets were included.

## Verified locally

* Windows 11 Pro x64 build 22621, Ryzen 5 5600U (12 logical processors), 15.3 GiB visible memory, integrated AMD Radeon (512 MiB reported adapter memory). Git 2.55.0, SDKs 8.0.424 and 10.0.401, Windows Desktop Runtime 10.0.12, WebView2 158.0.4370.61.
* NuGet restore, Debug and Release solution builds and framework-dependent publish succeeded. Both builds had zero warnings and errors.
* All 14 xUnit cases passed as the Windows user, including DPAPI, migrations, persistence, hash deduplication, cancellation, integrity, DOCX text preview, settings, navigation, editor validation, provider denial and document round trips. The restricted sandbox could not run DPAPI successfully.
* Actual WPF --smoke launch exited 0. Tested seven views in three languages and two themes, including 900×500 and 1300×720 window sizes. Exercised language and theme pickers, thesis save/open commands, PNG import, Library search and image preview. Inspected full-window English dark Research Brain and Arabic light Library captures. No interactive mouse walkthrough or physical multi-DPI testing.
* Windows CI configured for restore, build, tests, Release and downloadable publish. Check GitHub Actions for the result of each push.

## Remaining limits

Research uses thesis projects and metadata categories/specializations for context. Global search targets Library metadata. One category and collection per record. Settings and saved records persist. Drafts and selection are session-only. Logo and template are path references. Copies opened externally remain under copies. Signature checks do not certify file safety. Only open trusted files.

PDF previews cover up to six pages. DOCX preview shows bounded text without formatting. Image previews depend on installed codecs. PDF rendering, file dialogs, external viewers and deletion confirmation need interactive checks. The outline and A4 surface are previews. No editor runtime, pagination, DOCX export, OCR, indexing, AI execution, Python worker or installer. No native Windows Radeon OCR runtime verified. See docs/PaddleOCR.md.

Phase 2 was subsequently authorized. See the current status above.
