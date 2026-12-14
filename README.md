# Smart Bubble Academic Studio

**AI-Powered Academic & Research Workspace**

*Research. Learn. Create.*

![Platform](https://img.shields.io/badge/Platform-Windows-blue)
![Framework](https://img.shields.io/badge/.NET-10-purple)
![Language](https://img.shields.io/badge/Language-C%23%20%7C%20Python-blue)
![Status](https://img.shields.io/badge/Status-In%20Development-orange)
![Architecture](https://img.shields.io/badge/Architecture-Modular-green)

---

## Current Windows build

Phase 3 adds native PDF and DOCX reading and optional local PaddleOCR-VL 1.8. [Setup, measured CPU results and limits](docs/PaddleOCR.md). Back up the closed app’s data folder before the schema 5 upgrade. The Windows artifact excludes the OCR environment and models.

[Workspace guide](docs/Workspaces.md) · [AI providers and privacy](docs/ResearchBrain.md) · [Validation status](PROJECT_STATE.md)

Research Brain organizes projects, subjects and evidence. Academic Agent hosts conversations. Thesis Builder opens a focused, section-based writing workspace. The broader objectives below describe the product roadmap.

## Overview

Smart Bubble Academic Studio is an AI-powered Windows desktop application designed for university students, academic researchers, postgraduate students, professors, and lecturers.

The project aims to provide a unified academic workspace combining scientific research, intelligent document processing, knowledge management, academic writing, thesis creation, personalized learning, and controlled AI-assisted task execution.

The application is built from scratch with a modular, privacy-focused, and offline-first architecture.

Its user experience is inspired by NotebookLM, Microsoft Word, Zotero, and ABBYY FineReader.

## Project Objectives

- Simplify academic research and scientific writing.
- Improve student learning and knowledge retention.
- Provide source-grounded academic AI assistance.
- Create and manage complete academic theses.
- Extract and reconstruct complex academic documents.
- Preserve document structure and formatting.
- Automate repetitive academic tasks.
- Organize scientific references and research materials.
- Support local and cloud AI providers.
- Reduce dependency on external services.
- Prevent fabricated citations and unsupported academic claims.

## Core Workspaces

### 1. Research Brain

The central academic intelligence and orchestration system.

Planned capabilities:

- Academic intent understanding.
- Research planning and organization.
- Context-aware academic conversations.
- Scientific literature discovery.
- Source-grounded answers.
- Literature review generation.
- Research gap identification.
- Scientific article comparison.
- Research methodology assistance.
- Academic outline generation.
- Personalized learning.
- Summarization.
- Mind maps.
- Flashcards.
- Quizzes and examinations.
- Teaching material generation.
- Academic context and memory management.

### 2. Academic Agent

An intelligent execution system that translates natural-language requests into controlled academic operations.

Planned capabilities:

- Multi-step task planning.
- Internal application tool execution.
- Document extraction and modification.
- Thesis section editing.
- Academic content organization.
- Table and image extraction.
- Document generation.
- Task progress monitoring.
- User approval workflows.
- Before-and-after previews.
- Cancellation and undo.
- Execution validation.

The Academic Agent operates through authorized internal application tools rather than general-purpose Windows desktop automation.

### 3. Thesis Builder

An advanced academic document creation and editing workspace.

Planned capabilities:

- Bachelor, Master, and PhD thesis projects.
- University templates.
- Hierarchical chapter and section management.
- Paginated A4 document editing.
- Academic formatting tools.
- Automatic table of contents.
- List of figures and tables.
- Headers and footers.
- Page numbering.
- Footnotes.
- Mathematical equations.
- Tables and images.
- Bibliography management.
- Citation insertion and validation.
- Context-aware academic writing assistance.
- Autosave and version history.
- DOCX and PDF export.
- Arabic RTL document support.

### 4. Reformatting

An intelligent document extraction, reconstruction, editing, and formatting workspace.

Planned capabilities:

- PDF, DOCX, and image import.
- Native document parsing.
- PaddleOCR-VL 1.8 integration.
- Document layout analysis.
- Text and table extraction.
- Mathematical equation recognition.
- Reading order detection.
- Original and editable document comparison.
- Selection-based editing.
- Document translation.
- Source formatting preservation.
- Template application.
- Document reconstruction.
- Layout validation.
- DOCX and PDF export.

Original documents must always be preserved.

### 5. Academic Library

A centralized academic knowledge and reference management system.

Planned capabilities:

- Scientific article management.
- Books and thesis collections.
- Course materials.
- Academic templates.
- Research datasets.
- Bibliographic metadata.
- DOI management.
- Document preview.
- Full-text search.
- Semantic search.
- Local knowledge indexing.
- Retrieval-Augmented Generation (RAG).
- Duplicate detection.
- Tags and collections.
- Citation export.
- Source traceability.

### 6. Settings

Centralized application configuration.

Planned capabilities:

- AI provider management.
- Default AI provider selection.
- Secure API key storage.
- Local AI model configuration.
- OCR model management.
- CPU and GPU configuration.
- Academic preferences.
- Citation style preferences.
- Language selection.
- Light and dark themes.
- Offline mode.
- Privacy controls.
- Storage management.
- Backup and restore.

## System Architecture

The application follows a modular architecture with clearly separated responsibilities.

```mermaid
flowchart TD
    UI[WPF Desktop Application]

    UI --> RB[Research Brain]
    UI --> AA[Academic Agent]
    UI --> TB[Thesis Builder]
    UI --> RF[Reformatting]
    UI --> LIB[Academic Library]
    UI --> ST[Settings]

    RB --> AI[AI Provider Manager]
    RB --> AE[Academic Engine]
    RB --> KE[Knowledge Engine]
    RB --> AA

    AA --> TOOLS[Authorized Internal Tools]

    TOOLS --> DWE[Document Workspace Engine]
    TOOLS --> KE
    TOOLS --> DIE[Document Intelligence Engine]

    TB --> DWE
    RF --> DWE
    RF --> DIE
    LIB --> KE

    DIE --> OCR[PaddleOCR-VL 1.8]
    DIE --> NP[Native Document Parsers]

    DIE --> UDM[Unified Document Model]
    DWE --> UDM
    KE --> UDM

    KE --> DB[SQLite and Local Knowledge Index]
    AI --> CLOUD[Cloud AI Providers]
    AI --> LOCAL[Local AI Models]
```

## Core Engines

| Engine | Responsibility |
|---|---|
| Research Brain | Intent understanding, academic context, planning, and orchestration |
| Academic Agent | Controlled task execution and validation |
| Academic Engine | Research, learning, writing, analysis, and citations |
| Knowledge Engine | Indexing, semantic retrieval, RAG, and source grounding |
| Document Intelligence Engine | OCR, native parsing, and document structure extraction |
| Document Workspace Engine | Editing, formatting, reconstruction, validation, and export |

## Technology Stack

| Component | Planned Technology |
|---|---|
| Desktop Framework | WPF |
| Runtime | .NET 10 LTS |
| Primary Language | C# |
| Specialized Engines | Python |
| UI Architecture | MVVM |
| Advanced Editor Host | WebView2 |
| Database | SQLite |
| Full-Text Search | SQLite FTS5 |
| Semantic Search | Local vector index |
| Document Intelligence | PaddleOCR-VL 1.8 |
| DOCX Processing | Open XML SDK |
| Interprocess Communication | Authenticated Named Pipes |
| Credential Protection | Windows DPAPI |
| Version Control | Git and GitHub |
| CI/CD | GitHub Actions |
| Development Assistant | OpenAI Codex |
| UI Design | Google Stitch |

Final editor libraries, embedding models, and vector index implementations will be selected after technical validation.

## Proposed Project Structure

```text
SmartBubble-Academic/
│
├── src/
│   ├── SmartBubble.Desktop/
│   ├── SmartBubble.Domain/
│   ├── SmartBubble.Application/
│   ├── SmartBubble.Infrastructure/
│   ├── SmartBubble.Documents/
│   ├── SmartBubble.AI/
│   └── SmartBubble.IPC/
│
├── engines/
│   ├── research_brain/
│   ├── academic_agent/
│   ├── academic_engine/
│   ├── knowledge_engine/
│   └── document_intelligence/
│
├── editor/
│   ├── shared/
│   ├── thesis/
│   └── reformatting/
│
├── tests/
│   ├── dotnet/
│   ├── python/
│   └── integration/
│
├── design/
│   └── stitch/
│
├── assets/
├── scripts/
├── docs/
├── installer/
│
├── .github/
│   └── workflows/
│
├── AGENTS.md
├── ARCHITECTURE.md
├── REQUIREMENTS.md
├── ROADMAP.md
├── PROJECT_STATE.md
├── README.md
├── .gitignore
└── SmartBubble.sln
```

## AI Provider Architecture

All AI model requests must pass through a centralized AI Provider Manager.

The architecture will support:

- Configurable cloud AI providers.
- OpenAI-compatible API endpoints.
- Local AI models.
- Default provider selection.
- Connection testing.
- Request cancellation.
- Context management.
- Provider error handling.
- Explicitly configured fallback routing.

Individual engines must not independently manage API credentials or bypass the centralized AI gateway.

## Scientific Research Integration

Planned scientific data sources include:

- OpenAlex.
- Semantic Scholar.
- Crossref.
- PubMed.
- arXiv.

Research results must retain verifiable source metadata, DOI identifiers where available, and citation information.

The application must never fabricate scientific references, experimental results, or bibliographic metadata.

## Document Intelligence Pipeline

```mermaid
flowchart TD
    A[Import Document] --> B[Document Type Detection]

    B --> C[Native PDF or DOCX Parsing]
    B --> D[Scanned PDF or Image]

    D --> E[PaddleOCR-VL 1.8]

    C --> F[Structure Normalization]
    E --> F

    F --> G[Unified Document Model]
    G --> H[Document Validation]

    H --> I[Academic Library]
    H --> J[Knowledge Engine]
    H --> K[Thesis Builder]
    H --> L[Reformatting]

    K --> M[DOCX and PDF Export]
    L --> M
```

## Offline and Online Modes

### Offline Mode

Planned local functionality:

- Thesis project management.
- Document editing.
- Document formatting.
- Local library management.
- Full-text document search.
- Local knowledge retrieval.
- OCR after model installation.
- Local AI inference when a compatible model is installed.
- Document export.

### Online Mode

Additional functionality:

- Cloud AI providers.
- Scientific literature discovery.
- Online bibliographic metadata retrieval.
- Advanced AI-assisted research.
- Cloud-assisted academic analysis.

The application must clearly distinguish offline functionality from features requiring an internet connection.

## Supported Languages

- English
- French
- Arabic

Arabic support includes right-to-left interfaces, document editing, mixed-direction text, OCR, and document export.

## Development Roadmap

| Phase | Description | Status |
|---|---|---|
| 00 | Architecture and UI design | In Progress |
| 01 | Application foundation and desktop UI | Implemented |
| 02 | AI Provider Manager and Research Brain Core | Implemented |
| 03 | Document Intelligence and PaddleOCR-VL | CPU evaluation |
| 04 | Academic Library and Knowledge Engine | Planned |
| 05 | Shared Advanced Document Editor | Planned |
| 06 | Complete Thesis Builder | Planned |
| 07 | Complete Reformatting Workspace | Planned |
| 08 | Scientific Research and Learning Engines | Planned |
| 09 | Academic Agent and Tool Execution | Planned |
| 10 | Production Readiness and Windows Installer | Planned |

## Development Environment

The primary development environment is a local Windows computer.

Required or planned development tools:

- Git.
- GitHub Desktop.
- Visual Studio Code.
- OpenAI Codex.
- .NET 10 SDK.
- Microsoft Edge WebView2 Runtime.
- Python, when required by specialized engines.

Windows version compatibility and hardware requirements must be validated before production deployment.

GitHub is used for source control, version history, collaboration, automated testing, and release distribution.

## Getting Started

Clone the repository using GitHub Desktop or Git.

Open the local repository folder in Visual Studio Code.

Connect Codex to the local workspace.

The Stitch design references should be stored under:

```text
design/stitch/
```

From PowerShell with the .NET 10 SDK installed, run

```powershell
dotnet restore SmartBubble.sln
dotnet build --no-restore
dotnet test --no-build
dotnet build -c Release --no-restore
dotnet run --project src/SmartBubble.Desktop --no-build -- --smoke
dotnet run --project src/SmartBubble.Desktop --no-build -- --smoke-reopen
dotnet run --project src/SmartBubble.Desktop --no-build
```

The smoke check uses a temporary profile and writes application captures under artifacts. Use Ctrl+1 through Ctrl+6 to navigate and Ctrl+K to search Library metadata. In Thesis Builder choose New project, enter a title and create it. Use the structure icon to switch sections, then return to Thesis Builder to rename the thesis. Import a document twice to check duplicate handling. Restart to verify settings and saved records. See PROJECT_STATE.md for tested scope.

### Research Brain quick start

Open Settings → AI providers. Local only is the default. Configure a running loopback server with a locally installed model, or explicitly allow remote requests under Storage & privacy. Save the profile, refresh its catalog if supported, select the model and save again. In Academic Agent use Ctrl+Enter to send and Esc to stop. Only paste content you intend to store locally and disclose to the chosen model. Imported files supply metadata only.

Read the [provider and research guide](docs/ResearchBrain.md) before live testing. Cloud inference may incur charges. The automatic tests do not contact providers.

## Development Principles

- Build from scratch.
- Maintain a modular and extensible architecture.
- Prefer free and open-source dependencies.
- Avoid unnecessary architectural complexity.
- Keep the interface simple and professional.
- Share document infrastructure between workspaces.
- Preserve original source documents.
- Validate AI-generated content.
- Require approval for sensitive modifications.
- Never present simulated functionality as completed functionality.
- Test each development phase before proceeding.
- Maintain accurate project documentation.
- Avoid unrelated desktop automation features.

## Security and Privacy

- Local-first document storage.
- Secure credential management.
- Explicit consent for cloud document processing.
- Restricted internal tool permissions.
- Validated communication between application components.
- Safe handling of untrusted documents.
- Controlled document modifications.
- No arbitrary shell execution through academic AI tools.
- No unauthorized external application automation.

## Testing and Continuous Integration

The project will use:

- .NET unit tests.
- Python unit tests.
- Integration tests.
- Document extraction tests.
- Document formatting tests.
- Localization tests.
- Database migration tests.
- Windows UI validation.
- GitHub Actions Windows build workflows.

Every development phase must document its actual test results, known limitations, and unverified functionality.

## Project Documentation

| File | Purpose |
|---|---|
| AGENTS.md | Persistent instructions for Codex |
| ARCHITECTURE.md | System architecture and technical decisions |
| REQUIREMENTS.md | Functional and technical requirements |
| ROADMAP.md | Development phases and acceptance criteria |
| PROJECT_STATE.md | Current progress, tests, blockers, and pending work |
| README.md | Project overview and development instructions |

## Project Status

The workspace redesign extends Phase 2 with local academic workspaces, Academic Agent chat, a shared ribbon and persistent thesis sections. See PROJECT_STATE.md for verified capabilities.

The features described in this README represent the intended product scope and development roadmap. They should not be interpreted as already implemented or validated functionality.

## License

The project license has not yet been selected.

---

**Smart Bubble Academic Studio**

*Research smarter. Learn deeper. Create better.*

Phase 2.1 supports editable tables and embedded pictures in the shared ribbon. Back up local data before opening older databases with schema 4. See [workspace instructions](docs/Workspaces.md) for insertion, Library removal, cleanup and layout limitations. Windows smoke runs write 15 additional captures to artifacts/phase21.
