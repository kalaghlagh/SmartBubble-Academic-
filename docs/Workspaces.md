# Academic workspaces on Windows

## Research Brain

Create a project or subject in New workspace. Give it a name. Details holds optional metadata, including a thesis link for research projects. Use the card menu to rename, edit, archive or delete. Archive hides cards until restored. Confirmed deletion removes that workspace's memory, profile, materials, chats and source associations. Library records and other workspaces remain.

Inside the workspace, add local files or choose existing Library records. Use the source drawer to search, preview and check the records to pass to Academic Agent. Removing a link preserves the original. Library → Link to also supports theses and conversations. Images have local previews. PDF previews cover up to six pages and DOCX previews show text. Previewing a document never makes it evidence for generation.

Use Note to save and categorize learning or research material. Use the message menu to save an answer. The saved record includes the originating turn identifier and selected source hashes when available. AI material remains marked unverified. A link records context, not proof of a claim. The application does not verify literature, index sources or calculate course mastery. Mind maps are text outlines only where generated.

Use Settings → Academic preferences for global values. Nonblank workspace values override matching profile keys. Workspace language and citation fields take precedence over defaults. Enter confirmed facts, decisions, objectives, preferences and summaries in Project memory. Edit or clear the fields or turn off their use. Use separate notes for open questions and unverified findings. Review the cloud payload before approval. Keep credentials out of all academic fields.

## Academic Agent

Ask Academic Agent opens a fresh conversation with the workspace and checked source identifiers. The Agent header menu also allows working directly with a thesis. Remove a context chip to leave its scope. The history drawer searches recent chats and supports rename, open and confirmed deletion. The six welcome actions are visible only before the first turn. More tools contains specialized actions. Review the prepared draft before sending.

Use + or drop files into the composer. Remove a file chip to exclude its metadata. The evidence control accepts pasted text for summaries, quizzes and other evidence-dependent requests. The model selector can override the default for the session. Enter sends by default, Shift+Enter inserts a line, Ctrl+Enter sends and Esc stops. Settings can turn off Enter to send. Save useful responses explicitly. See [provider setup and live checks](ResearchBrain.md).

WindowsVoice uses System.Speech with an installed matching desktop recognizer and the default microphone. Unavailable languages disable the microphone. Press to dictate one utterance, press again to finish or use Esc to cancel. The app waits up to 45 seconds for recognition. Review and edit the inserted draft. It never auto-sends. No speech models are installed by Studio. Device permissions, drivers and language packs affect results.

## Thesis Builder and Reformatting

Create a project with a required title. The active thesis opens immediately. Logo and template paths are metadata only. The dashboard shows the last opened thesis first. Continue writing restores the saved element. The structure button beside Back opens a resizable tree. Use the plus menu to add a chapter or top-level element. Use the item menu to add children, rename, move among siblings, mark progress or delete. Confirming parent deletion removes its entire subtree and content. There is no recycle bin.

Completion is the rounded percentage of editable leaf elements marked completed. Parent nodes and generated lists are excluded. An empty denominator yields zero. A chapter can have its own introduction and separate child sections. Each section owns one document keyed by a stable GUID. Autosave runs after about 950 ms of inactivity. Ctrl+S saves immediately. Failed saves keep the draft dirty and block leaving. Retry Save after addressing the storage problem. Cursor offsets are session-local and undo applies to the loaded editing surface. Assembly traverses parents before children in sibling order and adds each body once. It is preparation for later export.

| Ribbon | Available now | Deferred |
| --- | --- | --- |
| Home | Plain-text paste, clipboard, undo and redo, fonts, size, emphasis, baseline, color presets, alignment, paragraph styles, direction, bullets, numbering and search | Multilevel numbering and advanced style management |
| Insert | Editable tables, pictures, captions, symbols, equations, links, footnotes, breaks and page settings | Physical page layout and automatic footnote placement |
| Layout | Paper presets, orientation, margin presets, spacing and indentation | Page flow and print fidelity |
| References | Manual bibliography section through the outline | Managed citations, cross-references and generated lists |
| Review | Word count, find and replace within runs, selected-text suggestions | Spelling, revision tracking and independent scientific verification |
| Export | Local Save remains available in the header | DOCX and PDF generation |

The white sheet is a continuous editing surface. Selection assistance sends the selected passage and academic context through the central manager. Inspect the proposed replacement, then reject or replace. Changes can be undone in the active editor. No autonomous task executor runs. Reformatting writes an independent draft associated with the original's hash. Hide Original for more space. The draft starts blank. Use Extract content to import editable blocks. Advanced templates and exact page reproduction remain deferred.

## Structured editing

Place the caret in a paragraph. Choose Insert → Table, set dimensions and type in the cells. With the caret in a cell, use Table tools for row and column changes or table removal. Use Caption to label the table. Nested tables are unsupported. Insert a picture from a local file, select it and use Edit object to change width and caption. The height follows the original aspect ratio. Use Home to align its paragraph. Save and reopen to check the result independently of the source file.

Equations use Unicode with simple superscript and subscript notation such as x^2 and x_{ij}. There is no TeX engine. Links retain HTTP or HTTPS targets without launching a browser. Footnotes store editable text with a marker. Page and section breaks mark boundaries. Headers, footers and number formats are section settings. The continuous WPF surface has no fixed-page compositor for placing footnotes, repeating headers or calculating page numbers. No DOCX or PDF writer consumes these settings yet.

Multilevel lists need persistent numbering definitions. Generated contents, managed citations, cross-references and figure lists need a document-wide reference index and field updates. The editor has no whole-document spelling or academic review service. Selection assistance remains available.

## Library removal

Use the document menu to inspect details or delete a record. Review the affected links before confirming. Cancel leaves everything intact. Confirmation removes the Library record and active associations. Historical hashes in saved knowledge and conversations remain. Reimport identical bytes to reopen a retained comparison draft. Only the generated managed copy is eligible for cleanup. If it is locked, close the program holding it and retry cleanup in Library. Embedded pictures are separate and survive deletion. Unused picture bytes are retained until a future reclamation policy is available.

## Storage and checks

Close Studio and back up the entire local SmartBubbleAcademic folder before using a development build with important material. Schema 4 upgrades prior databases transactionally. Older builds may refuse the upgraded database. DPAPI protects provider keys. The database itself stores academic text locally in plaintext. Avoid concurrent editing in multiple app instances.

Run the README smoke commands in order in the same directory and Windows account. They exercise isolated data, write 16 WPF captures into artifacts/redesign and 15 more into artifacts/phase21 and check reopening from another process. The missing-provider status is intentional. No live inference, microphone input or real user database is required.

For manual release checks, create a subject, link a file, select it and ask the Agent. Remove the chip and verify history isolation. Try dictation with each installed recognizer. Open a thesis, type different text into a chapter and child, rename and reorder them, mark completion, restart and verify the text and progress. Cancel a deletion before confirming on a disposable project. Try the six ribbon tabs, light and dark themes and Arabic RTL. Check keyboard reachability at 1366 × 768 and 1920 × 1080 with Windows scaling of 100%, 125%, 150% and 200%.

## Selected-page extraction

From Library open a document’s actions. From Thesis Builder use Insert → Extract content with the cursor in a body paragraph. Reformatting uses the current original. Choose pages and extraction mode, then check each page against the preview. Exclude pages or filter to tables or images. Edits apply to the selected insertion or copy. Reopening a cached result restores the original extraction. Append inserts at the end of the active section. Undo is available until leaving the editor.

Research Brain exposes associated records and their extraction status. In Academic Agent choose the extraction action next to an attachment, review the selection and choose Use as evidence. Check the excerpt before sending. No background indexing occurs. See [local runtime instructions](PaddleOCR.md).
