# Architecture

SmartBubble.Desktop is the sole executable. App composes services with dependency injection. Shell owns WPF layout, templates and dialogs. StudioViewModel owns navigation, commands, drafts, selections and preferences. Views rebuild when navigation or preferences change. Save metadata before leaving a form.

Desktop references Application, Infrastructure, Documents, AI and IPC. Infrastructure and AI implement Application ports. Application, Documents and IPC depend on Domain. Domain uses only the base class library.

## Engine boundaries

| Engine | Responsibility |
|---|---|
| Research Brain | Understand intent, maintain context and plan research. |
| Academic Agent | Validate approvals and dispatch controlled academic tasks. |
| Academic Engine | Learning, writing, analysis, research and citation logic. |
| Knowledge Engine | Index, retrieve and ground responses in source material. |
| Document Intelligence | Parse, normalize and extract into Domain.Document through a cancellable Python contract. |
| Document Workspace | Share geometry, direction, provenance, validation and editing contracts between thesis and reformatting. |

The engines and editor directories reserve future locations. No Python process starts. IPC detects local OS, CPU and memory and reserves model lifecycle operations. See [OCR compatibility](docs/PaddleOCR.md). Domain.Document is versioned JSON. Elements retain GUIDs, page references and confidence. The inactive WebView2 adapter permits only a ready message from a reserved local origin. Open XML interoperability remains future work.

## Storage and trust

%LOCALAPPDATA%/SmartBubbleAcademic holds studio.db, .source archives and copies. SQLite version 1 stores typed JSON by kind and key. Transactions protect migrations and mutations. Imports stage files, check signatures, hash and promote before inserting metadata. A crash can leave an unreferenced archive that a repeated import can reuse. Duplicates retain existing metadata. Open copy invokes the Windows handler on a verified copy with a permitted extension. Edits never change the archive.

DPAPI uses CurrentUser with per-provider entropy. ProviderManager rejects all requests. Future cloud routing must verify consent, expiry, destination, request identity and payload. Preferences alone cannot authorize transmission. Diagnostics record exception types, codes and stack traces.
