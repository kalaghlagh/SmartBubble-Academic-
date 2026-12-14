# Permanent development rules

Read PROJECT_STATE.md, REQUIREMENTS.md and ARCHITECTURE.md before changes. Stop at Phase 1 unless explicitly authorized. Do not implement production AI, OCR, RAG, scientific APIs, agent execution, advanced editing, reconstruction or an installer in this phase.

* Keep .NET 10 WPF, MVVM, dependency injection and a single desktop process. Respect project reference direction. Keep the domain independent of the UI and use one document model.
* Research Brain plans. Academic Agent may eventually invoke approved typed internal tools only. Never expose arbitrary shell access, desktop automation or Office COM. Route every AI request through IProviderManager. Keep credentials within the provider infrastructure using DPAPI.
* Default to local data. Require explicit request-specific consent before cloud transfer. Never invent outputs, sources, metrics or progress. Never switch models silently.
* Preserve originals, validate files and WebView2 messages, use generated paths and transactional database migrations. Keep secrets, user content, databases, configuration overrides, logs, weights and artifacts out of Git. Never log document content or credentials.
* Use design/stitch as reference only. Bundle UI assets locally. Check keyboard access, both themes, English, French, Arabic RTL, scaling and compact layouts.
* Restore, build Debug and Release, test and launch the isolated smoke check on Windows per README. Add regression tests for new contracts and migrations. Update PROJECT_STATE.md with results, limits and remaining work. Distinguish automated from manual verification.
* Preserve user edits, commit focused changes, never force push or merge automatically.
