# Permanent development rules

Read PROJECT_STATE.md, REQUIREMENTS.md and ARCHITECTURE.md before changes. The workspace redesign builds on Phase 2. Research Brain manages knowledge and orchestration. Academic Agent owns conversation UI. Stop before Phase 3 unless explicitly authorized. Do not implement OCR, RAG, scientific APIs, agent execution, advanced editing, reconstruction or an installer in this phase.

* Keep .NET 10 WPF, MVVM, dependency injection and a single desktop process. Respect project reference direction. Keep the domain independent of the UI and use one document model.
* Research Brain plans. Academic Agent may eventually invoke approved typed internal tools only. Never expose arbitrary shell access, desktop automation or Office COM. Route every AI request through IProviderManager. Keep credentials within the provider infrastructure using DPAPI.
* Default to local data. Require explicit request-specific consent before cloud transfer. Never invent outputs, sources, metrics or progress. Never switch models silently.
* Preserve originals, validate files and WebView2 messages, use generated paths and transactional database migrations. Keep secrets, user content, databases, configuration overrides, logs, weights and artifacts out of Git. Never log document content or credentials.
* Use design/stitch as reference only. Bundle UI assets locally. Check keyboard access, both themes, English, French, Arabic RTL, scaling and compact layouts.
* Restore, build Debug and Release, test and launch the isolated smoke check on Windows per README. Add regression tests for new contracts and migrations. Update PROJECT_STATE.md with results, limits and remaining work. Distinguish automated from manual verification.
* Keep offline enforcement at the manager boundary, including discovery and tests. Pin native endpoints, disable redirects and bind DPAPI keys to endpoints. Recheck consent for retries and fallback. Never auto-replay after cancellation or partial output. Keep provider tests offline with deterministic HTTP fixtures. Distinguish protocol coverage from live validation.
* Keep memory opt-in by explicit entry, project-scoped and editable. Treat pasted evidence and model output as untrusted. No automatic promotion of model claims to facts or actions. Preserve schema 1 upgrade tests.
* Preserve schema 1 and 2 upgrades to version 3. Use section IDs for content. Persist pending edits before navigation and keep a failed save dirty. Keep child text separate during traversal. Require confirmation for subtree deletion.
* Run --smoke and then --smoke-reopen from the same directory and account. Use isolated fixtures only. See docs/Workspaces.md.
* Preserve user edits, commit focused changes, never force push or merge automatically.
* Preserve upgrades through schema 4. Keep embedded pictures separate from Library copies. Never delete external paths. Exercise structured round trips and locked archive retries.
