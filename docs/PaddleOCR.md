# Document Intelligence on Windows

## Setup and verification

1. Back up the closed app's local data before the SQLite 5 upgrade. Start the framework-dependent Windows build with the .NET 10 desktop runtime and WebView2. Native extraction works with offline mode on and needs no Python.
2. For scans, install CPython 3.14 x64 in the standard per-user Python manager location (%LOCALAPPDATA%/Python/pythoncore-3.14-64). Open Settings → Document Intelligence. Choose a local parent folder before installing. Keep 3–5 GB free for downloads, pip and temporary files.
3. To install, temporarily allow networking and confirm Install OCR module. The installer uses PyPI wheels with hashes, Hugging Face weights and the GitHub CPU archive. It verifies SHA-256 before use. Re-enable offline mode. Use Test OCR after install and each restart. It checks the runtime and reads a generated English line. Verify the actual text. A failed test disables recognition. Diagnostics shows paths, revisions and the runtime memory limit. The update indication compares a local release marker with the bundled release. There is no online version check.
4. Try a short PDF in Library. Select a digital page and a scan and choose Automatic. Native skips scans. OCR forces recognition of selected raster or PDF pages. Use native mode for DOCX. Inspect both previews and reading order, correct mistakes and insert a table into a disposable thesis. Edit a cell, save and reopen. Verify that removing the Library record leaves the inserted image intact. Try Cancel during recognition and run another job. See [workspace actions](Workspaces.md).
5. Clear extraction cache removes job records. Pictures are content-addressed and retained separately, including potentially unused assets. Uninstall removes matching model files and Studio's dedicated runtime folders. Keep personal files outside those folders. An integrity mismatch may require manual inspection. Never copy secrets into diagnostic output.

## Selection and provenance

The [official pipeline](https://www.paddleocr.ai/latest/en/version3.x/pipeline_usage/PaddleOCR-VL.html) uses layout and recognition. PaddleOCR 3.8 was available but neither CPU package index provided a matching PaddlePaddle wheel for this machine's Python 3.14. Other Python versions remain untested. NVIDIA serving examples do not match this integrated Radeon. The [Transformers path](https://huggingface.co/PaddlePaddle/PaddleOCR-VL-1.8) offers element recognition. Its 1,917,255,968-byte safetensors file was not downloaded. No GPU path was enabled.

Studio uses a custom local CPU pipeline with these official Apache-2.0 weights. The selected GGUF uses BF16. No lower-bit quantization was assumed.

| Component | Pinned revision | Bytes |
|---|---|---:|
| [PaddleOCR-VL-1.8 GGUF](https://huggingface.co/PaddlePaddle/PaddleOCR-VL-1.8-GGUF/tree/160d75aebaf1c56c6bd3b8b195e14d2a2b9b52a2) | 160d75aebaf1c56c6bd3b8b195e14d2a2b9b52a2 | 935,768,736 |
| Matching vision projector | same | 881,770,560 |
| [PP-DocLayoutV4 ONNX](https://huggingface.co/PaddlePaddle/PP-DocLayoutV4_onnx/tree/70eac53301e3c064b848e7c9ec89b30a6f8d65ff) | 70eac53301e3c064b848e7c9ec89b30a6f8d65ff | 136,864,450 |

Total weights 1,954,403,746 bytes. The measured qualification folder with one archive, weights, expanded CPU runtime and virtual environment was 2,195,903,738 bytes. This excludes base Python and pip's external cache. [llama.cpp b13269](https://github.com/ggml-org/llama.cpp/releases/tag/b13269) (27,236,400-byte Windows CPU zip) and ONNX Runtime 1.32.0 use MIT licenses. PdfPig and PdfPig.Rendering.Skia use Apache-2.0. Retain the respective third-party notices when redistributing components.

The Python worker reads bounded JSON from private standard streams. It runs the detector once per image, ranks quadrilaterals using pairwise order scores and suppresses overlapping candidates. The 0.35 threshold and preference for text over nested inline math were tuned on the small qualification set. The experimental mtmd CLI uses the model's single-turn framing and offline CPU mode. It reloads the recognizer per region. Layout scores measure region detection only. Recognition confidence is unknown. Explicit diagnostics retain raw worker JSON with content in the local SQLite cache. Default diagnostics omit it. Local documents and cache are not encrypted by the application.

## CPU qualification on 15 December 2026

Windows 11 Pro x64, Ryzen 5 5600U, 12 logical processors, 15.3 GiB visible, integrated Radeon, .NET SDK 10.0.401. Python imports and layout initialization took 1.82 s. Synthetic pages contain short academic examples. Whitespace is normalized before character edit distance. The CPU column combines process CPU times divided by elapsed time and 12. Memory samples sum worker and active recognizer working sets every 50 ms. These measurements exclude WPF, may include shared pages twice and can miss brief peaks. Other host activity varied. The repeat uses the same detector session. Disk caches were not flushed.

| Input | Seconds | Peak MiB | CPU % | Character edits / reference length |
|---|---:|---:|---:|---|
| english | 11.69 | 2000 | 24.1 | 0 / 67 |
| french | 12.13 | 2112 | 27.2 | 0 / 67 |
| arabic | 6.76 | 2108 | 25.9 | 0 / 52 |
| mixed | 13.43 | 2109 | 27.0 | 0 / 48 |
| formula | 6.68 | 2107 | 25.9 | LaTeX, see below |
| columns | 25.91 | 2110 | 27.1 | 0 / 54 |
| table | 16.19 | 2147 | 29.1 | 9/9 cells matched |
| rotated | 7.93 | 2109 | 26.1 | 0 / 35 |
| perspective | 14.32 | 2111 | 31.6 | 0 / 33 |
| english-warm | 14.68 | 2112 | 31.1 | 0 / 67 |

All seven distinct text samples had zero missing lines in the revised run. The Arabic output preserved logical order. The two-column sample returned Methods before Results with their correct body lines. An earlier pass missed three column lines, one skewed line and the French temperature sentence. These are tuning results on reused examples. General accuracy remains unmeasured. Rotation was corrected manually by 270°. The perspective fixture uses synthetic skew.

The 3 × 3 table retained all values and structure. The recognizer returned E = mc² as LaTeX with roman math formatting. Literal distance was 26 edits against seven characters and the string comparison flagged one missing line. Table markup contributed 66 edits against 30 characters. Compare structure and mathematical meaning separately. WPF preserved the equation as editable notation. It does not typeset LaTeX.

## Limits and repeatability

A DOCX is one flow unit. Supported structures include direct formatting, headings, basic lists, grid spans, pictures, footnotes, linear math, hyperlinks and section metadata. DOCX preview is text. Digital PDF tables require repeated aligned numeric rows. Complex merged OCR tables remain markup for review. Columns, heading hierarchy and captions are heuristic. OCR boxes are processed pixels, PDF boxes use points. No automatic perspective correction, cross-page joining, chart data inference, exact pagination or indexing. Untrusted input is bounded but native decoders run in process.

Select up to 100 pages per job from at most 5,000 pages. Native PDF parallelism can be set to two. Automatic and OCR processing stay sequential. Each OCR page has five minutes, each recognition crop 150 seconds. Input rasters are limited to 32 million pixels. Page images are resized to fit 2000 × 2600 and crops to fit 1200 × 1200. Dense pages can time out or lose detail. Always compare scientific values with the original.

For development, run the README smoke pair to generate artifacts/phase3/corpus. Stage the exact files named in OcrModule.cs under artifacts/ocr with bin and venv subfolders. From the repository root use the following commands in a trusted checkout. Only the explicit Debug qualification check executes the staged interpreter. Repeat the ordinary smoke pair afterwards to restore the smoke marker.

```powershell
artifacts/ocr/venv/Scripts/python.exe -I tests/qualify_cpu.py
dotnet src/SmartBubble.Desktop/bin/Debug/net10.0-windows10.0.19041.0/SmartBubble.Desktop.dll --smoke --qualify-ocr
```

## Windows paths exercised

A four-page hybrid PDF provided English, French and two-column native text followed by an Arabic image-only page. The published native smoke run measured 788.5, 5.8, 5.6 and 10.4 ms respectively inside the page reading and validation stages under concurrent benchmark load. The digital pages matched the expected lines in order. With the module absent, page 4 correctly produced a partial job. With CPU recognition enabled in the Debug harness, the same page yielded both Arabic lines with correct page provenance. Time from cancellation request to the awaited exception was 25.6 ms in one active-worker test. Subsequent recognition succeeded.

The Open XML checks covered bold text, a heading, French accents, Arabic logical order, a merged table, an embedded picture and a linear equation. WPF tests used a separate rectangular DOCX table for editing, reformatting and reopening. Native checks and real OCR are separate. No cloud inference was used.

To reuse the locally staged weights, before installation copy only the two GGUF files and inference.onnx from artifacts/ocr into the SmartBubble-Models-18 folder shown by Diagnostics. The installer verifies existing files and skips downloading matching weights. Keep the runtime's venv and bin separate from the staged benchmark environment.
## Photographic stress test

[Biblia 20.jpg by Biblia2026](https://commons.wikimedia.org/wiki/File:Biblia_20.jpg) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)) is a 1,362 × 1,817 photograph with old type. To reproduce, place the original as artifacts/phase3/corpus/Biblia_20.jpg and pass photo to tests/qualify_cpu.py. The separate benchmark runs without the desktop's five-minute page deadline and retains region counts instead of text. No image or transcription is bundled.

The first run failed while decoding recognition output at 136.47 s, 2,073 MiB peak and 35.5% CPU. The worker now preserves readable bytes and marks invalid UTF-8 with the replacement character, which the document validator flags. The detector found eleven regions including overlapping text boxes. There is no ground-truth transcription. Treat dense photographs as unqualified and check reading order and omissions manually.

The repeat completed in 205.25 s at 35.25% CPU and 2,096 MiB sampled peak. It returned nine regions containing characters and two visual regions. Two replacement characters remained. This confirms the failure recovery only. It does not establish transcription accuracy.
