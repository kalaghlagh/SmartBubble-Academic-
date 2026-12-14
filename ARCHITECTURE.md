# Architecture

SmartBubble.Desktop is the sole executable. App composes services with dependency injection. Shell owns WPF layout, templates and dialogs. StudioViewModel owns navigation, commands, drafts, selections and preferences. Views rebuild when navigation or preferences change. Save metadata before leaving a form.

Desktop references Application, Infrastructure, Documents, AI and IPC. Infrastructure and AI implement Application ports. Application, Documents and IPC depend on Domain. Domain uses only the base class library.

## Engine boundaries

| Engine | Responsibility |
|---|---|
| Research Brain | Classify intent, build context, plan, invoke the provider manager and validate outputs. |
| Academic Agent | Present conversations and contextual requests. Typed task dispatch remains future work. |
| Academic Engine | Learning, writing, analysis, research and citation logic. |
| Knowledge Engine | Index, retrieve and ground responses in source material. |
| Document Intelligence | Parse, normalize and extract into Domain.Document through a cancellable Python contract. |
| Document Workspace | Share geometry, direction, provenance, validation and editing contracts between thesis and reformatting. |

Documents.Intelligence verifies the source hash, validates selection and routes individual pages. PdfPig reads native content and its Skia renderer rasterizes previews and OCR inputs on CPU. Open XML reads bounded DOCX packages. PageWorker serializes optional OCR requests over private redirected pipes. Its Python process reuses the layout session and launches a fixed offline recognition executable per crop. Idle release is 60 seconds. See [runtime details](docs/PaddleOCR.md).

Schema 5 adds an extraction table keyed by Library hash and job digest. The digest covers extension, ordered pages, processing options, reader version, document schema and OCR revision. Six latest jobs per source are retained. Only complete matches are reused. On reopening, unfinished processing is reported as interrupted. Removing the source deletes its jobs in the same transaction. Pictures remain independently addressable to preserve saved edits.

Each PageResult holds a Domain.Document. Origin adds page-local reading order, bounds with units, method, version, revision and source element identity. Insertion creates fresh editor IDs. Agent evidence includes source hash prefix and page, follows normal provider consent and remains untrusted.

## Storage and trust

%LOCALAPPDATA%/SmartBubbleAcademic holds studio.db, .source archives and copies. SQLite version 2 preserves version 1 typed records and adds indexed chats and turns. Transactions protect migrations and mutations. Imports stage files, check signatures, hash and promote before inserting metadata. A crash can leave an unreferenced archive that a repeated import can reuse. Duplicates retain existing metadata. Open copy invokes the Windows handler on a verified copy with a permitted extension. Edits never change the archive.

DPAPI uses CurrentUser with per-provider entropy. ProviderManager verifies per-attempt consent, expiry, destination, request identity and payload hash. Keys are DPAPI-protected separately and bound to the saved base URL. Preferences alone cannot authorize transmission. Diagnostics record exception types, codes and stack traces.

## Academic workspace redesign

Shell hosts six destinations plus the focused editor. Agent owns input and history. ResearchViewModel binds the workspace and selected hashes, merges profile overrides and routes through the same academic and provider services as selection assistance. WindowsVoice opens the local Windows recognizer on demand. It only edits draft text.

IAcademicStore extends the capabilities of the existing SQLite Store. Schema 3 adds sections, links and knowledge in one upgrade transaction. Typed records hold Workspace, AcademicProfile, Outline and the active thesis identifier. SectionSession controls the dirty flag and commits a captured document and outline atomically. DocumentSurface translates supported WPF blocks and runs to the shared domain document. Compare drafts use an independent book derived from the source hash. See [workspace details](docs/Workspaces.md).

## Phase 2 request lifecycle

ResearchViewModel orchestrates a turn through IRequestBuilder, IProviderManager and IResponseProcessor. Academic owns deterministic planning, versioned prompts and local validation. Router orders profiles. Protocol serializes the three wire formats and parses bounded SSE streams. ProviderManager owns offline enforcement, consent, credentials, deadlines, normalization, cancellation and sequential fallback. A singleton HTTP client pools connections and a semaphore serializes requests. ToolRegistry is isolated from model execution. The WPF renderer never executes web content.

Schema 2 adds indexed project and subject scopes, stable turn sequence and cascading deletion. Each turn pairs a question, pasted text, intent, state, timestamps, response, usage and warnings. Project memory, profiles and routing use typed records. Research output is checkpointed on a worker thread. A recovered streaming row is shown as interrupted. See [request and trust details](docs/ResearchBrain.md).

Schema 4 adds pictures and cleanup in the migration transaction. Section JSON includes optional width, caption, resource identifiers and page settings. WPF maps tables, lists and tagged inline objects to the shared document model. Normalized PNG bytes live in SQLite under a SHA-256 key. Library deletion compares confirmed associations to current records in a transaction, removes links and queues the managed hash. Cleanup rechecks ownership under a writer lock. Reimport cancels stale cleanup.
