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

