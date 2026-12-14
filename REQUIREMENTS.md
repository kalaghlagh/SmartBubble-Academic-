# Phase 1 foundation requirements

Target .NET 10 WPF with Windows API contract 10.0.19041.0. Development requires Git and the .NET 10 SDK. Framework-dependent builds need .NET 10 Windows Desktop Runtime. Reserve WebView2 Evergreen for the future editor. No Python, paid service, model download or Office dependency is required to launch.

| Area | Acceptance |
|---|---|
| Shell | Six destinations plus thesis workspace, keyboard access, project selection, Library search, task and connectivity status, resizable and collapsible panes. |
| Research and Agent | Source selection, subject and project context, drafts and disabled AI actions, plans, approvals, history and artifacts. |
| Thesis | Create, list, search, rename, open and confirm deletion. Persist all 13 metadata fields. Provide an outline, A4 preview and future editing controls. |
| Library | Import PDF, DOCX and common images, deduplicate by SHA-256, edit metadata, group, filter, search and open independent copies. |
| Reformatting | Select or import documents, show preview alongside an editing host. Keep validation and extraction inactive. |
| Settings | Persist English, French, Arabic RTL, theme, academic preferences, import folder, privacy and device/provider preferences. |
| Reliability | Parameterized SQLite, schema migrations, cancellation, DPAPI, message validation, round trips and Windows CI with downloadable artifacts. |

See PROJECT_STATE.md for actual coverage and limitations. README includes future scope.

## Phase 2 requirements

Preserve the foundation and migrate existing databases transactionally. All AI calls require a centrally configured provider, endpoint validation and offline policy. Require consent per remote attempt. Never persist plaintext keys. Provide cancellable streaming, bounded retries and ordered opt-in fallback without partial replay. Scope history and confirmed memory by project. Include only selected metadata and pasted evidence in bounded academic context. Keep planning and output checks deterministic when possible. Provide inert rendering, failure recovery and explicit unsupported states. Automated provider tests must run without live services or keys. See [provider and research guide](docs/ResearchBrain.md).

## Academic workspace acceptance

Keep Research Brain focused on research projects, subjects, selected sources, notes, confirmed memory and academic preferences. Academic Agent presents conversation history, reviewed drafts, removable context, attachments and optional installed Windows dictation. Route all generation through the shared request pipeline. Preserve local-only policy and approval for cloud requests.

Keep stable thesis section identifiers, independent bodies, explicit progress and deterministic assembly. Save before navigation, retain failed edits for retry and confirm destructive actions. Preserve schema 2 data and existing originals. Exercise isolated restart in Windows CI without external models. See [workspace guide](docs/Workspaces.md) for supported commands and deferred features.

Round-trip structured sections, captions and pictures across navigation and restart. Keep document direction independent of UI language. Confirm Library deletion against current associations, preserve originals and recover from locked managed copies.

## Phase 3

Read selected pages on demand. Preserve the original, logical direction, source identity and structure. Return partial or unavailable states for missing pages. Allow review before copying, inserting or using excerpts. Keep native PDF and DOCX available offline without Python. Use only a verified optional local CPU module for scans. No cloud OCR, silent transmission, indexing, autonomous corrections or fixed-page export. See [qualification and limitations](docs/PaddleOCR.md).
