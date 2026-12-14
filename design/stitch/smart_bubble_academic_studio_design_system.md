---
name: "Smart Bubble Academic Studio"
description: "A precision-focused, information-rich Windows desktop design system for AI-assisted academic research, thesis authoring, document reconstruction, and citation management."
---

## Overview

Smart Bubble Academic Studio is a Windows desktop workspace (C# WPF with WebView2 document canvases) built for university students, researchers, PhD candidates, and faculty. It unifies the source-grounded intelligence of NotebookLM, the paginated rigor of Microsoft Word, the bibliographic structure of Zotero, and the OCR reconstruction precision of ABBYY FineReader.

The design language is **Modern Academic Precision**: quiet, dark-first (`#0F172A` ground, `#1E293B` elevated surfaces) with a crisp light-mode counterpart, governed by subtle 1px hairline borders, compact desktop information density, and restrained semantic accents (`#38BDF8` for primary actions, `#8B5CF6` for AI synthesis/agent execution, `#10B981` for verification/completion).

### Do's and Don'ts
- **Do** use 1px subtle borders (`outline-variant` / `outline`) and tonal surface steps (`background` -> `surface` -> `surface-container`) to separate resizable workspace panels.
- **Do** keep desktop layouts compact, scannable, and keyboard-first with `tabular-nums` for page numbers, confidence scores, dates, and progress metrics.
- **Do** support bidirectional layouts (`dir="ltr"` / `dir="rtl"`) using logical spacing and alignment where applicable.
- **Don't** use decorative gradients, glassmorphism (`backdrop-blur`), heavy drop shadows, neon glow blobs, or marketing-style hero cards.
- **Don't** overload toolbars with redundant buttons; use progressive disclosure and contextual inspector panels.

## Colors

The palette anchors on deep slate neutrals for long-duration reading and writing comfort, paired with Sky (`#38BDF8`) for primary focus, Violet (`#8B5CF6`) strictly for AI agent and synthesis affordances, and Emerald (`#10B981`) for verified citations, completed extractions, and sync status. Both dark (default) and light themes are supported.

```yaml
colors:
  primary-accent: "#38BDF8"
  ai-accent: "#8B5CF6"
  success: "#10B981"
  warning: "#F59E0B"
  error: "#EF4444"
  light:
    background: "#F8FAFC"
    on-background: "#0F172A"
    surface: "#FFFFFF"
    on-surface: "#0F172A"
    surface-container: "#F1F5F9"
    surface-container-high: "#E2E8F0"
    on-surface-variant: "#475569"
    primary: "#00668A"
    on-primary: "#FFFFFF"
    secondary: "#6D3BD7"
    on-secondary: "#FFFFFF"
    outline: "#CBD5E1"
    outline-variant: "#E2E8F0"
  dark:
    background: "#0F172A"
    on-background: "#F1F5F9"
    surface: "#1E293B"
    on-surface: "#F1F5F9"
    surface-container: "#283044"
    surface-container-high: "#334155"
    on-surface-variant: "#A3ABC4"
    primary: "#38BDF8"
    on-primary: "#001E2C"
    secondary: "#8B5CF6"
    on-secondary: "#130036"
    outline: "#3F465C"
    outline-variant: "#263143"
```

## Typography

**Inter** serves as the unified UI and academic reading typeface (substituting for Windows system `Segoe UI` in web-based previews), paired with **Spline Sans Mono** for DOIs, OCR coordinates, equation tokens, and status telemetry. Sizing is tuned for 1366×768 and 1920×1080 desktop viewports with crisp hierarchy and zero wasted vertical space.

```yaml
typography:
  headline-lg:
    fontFamily: "Inter"
    fontSize: 22px
    fontWeight: 600
    lineHeight: 28px
    letterSpacing: -0.3px
  headline-md:
    fontFamily: "Inter"
    fontSize: 16px
    fontWeight: 600
    lineHeight: 22px
    letterSpacing: -0.15px
  title-md:
    fontFamily: "Inter"
    fontSize: 14px
    fontWeight: 600
    lineHeight: 20px
    letterSpacing: 0px
  body-md:
    fontFamily: "Inter"
    fontSize: 13px
    fontWeight: 400
    lineHeight: 20px
    letterSpacing: 0px
  body-sm:
    fontFamily: "Inter"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 18px
    letterSpacing: 0px
  label-lg:
    fontFamily: "Inter"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 18px
    letterSpacing: 0px
  label-sm:
    fontFamily: "Inter"
    fontSize: 11px
    fontWeight: 500
    lineHeight: 14px
    letterSpacing: 0.2px
  mono-sm:
    fontFamily: "Spline Sans Mono"
    fontSize: 11px
    fontWeight: 400
    lineHeight: 16px
    letterSpacing: 0px
```

## Layout & Spacing

The application uses a **Desktop Multi-Pane Shell** with a fixed-height top utility bar (44px), a collapsible left navigation rail (220px expanded / 56px collapsed), a resizable 2- or 3-pane workspace body separated by 1px splitters, and a 26px bottom status bar. A 4px base grid governs internal component padding and panel gaps.

```yaml
spacing:
  gutter-xs: 4px
  gutter-sm: 8px
  gutter-md: 12px
  gutter-lg: 16px
  gutter-xl: 24px
  panel-pad: 16px
```

## Elevation & Depth

Hierarchy relies on **Tonal Layering + 1px Hairline Borders** rather than drop shadows. The outer window shell sits at `background` (`#0F172A`), primary panels and toolbars sit at `surface` (`#1E293B`), and nested interactive controls or active rows step up to `surface-container` (`#283044`). Floating dialogs and popovers use a crisp 1px `outline` border with a subtle ambient shadow.

## Shapes

Corners are restrained and technical—tight enough to maximize desktop workspace area without feeling harsh.

```yaml
rounded:
  sm: 4px
  DEFAULT: 6px
  md: 8px
  lg: 12px
  full: 9999px
```

## Motion & Micro-interaction

Transitions are immediate and functional, honoring `prefers-reduced-motion`. Panel collapses, tab switches, and hover states resolve within 120ms without spring bounce or decorative looping animations.

```yaml
motion:
  state-change:
    duration: 100ms
    delay: 0ms
    timingFunction: ease-out
  panel-toggle:
    duration: 150ms
    delay: 0ms
    timingFunction: cubic-bezier(0.2, 0, 0, 1)
```

## Voice & Content Strategy

- **Tone:** Precise, scholarly, and direct. Avoid marketing buzzwords.
- **Capitalisation:** Sentence case for all labels, menu items, and headings; Title Case only for formal academic titles and proper nouns.
- **Button labels:** Verb-first action phrases ("Import PDF", "Verify Citations", "Export DOCX", "Run Gap Analysis").
- **Telemetry & Metrics:** Use `tabular-nums` for all page counts, OCR confidence percentages, timestamps, and word counts.

## Components

Component implementations live as individual HTML sticker sheet files in
`components/`. Each file contains the canonical, styled HTML components with
`<!-- COMPONENT: name -->` comment markers. Read each file before use.

- **Button** → `@components/button.html` — `button-primary`, `button-icon`, `button-with-icon`
- **Input Field** → `@components/input-field.html` — `input-field-text`, `input-field-icon`
- **Modal** → `@components/modal.html` — `modal-standard`, `modal-alert`, `modal-drawer`
- **Table** → `@components/table.html` — `table-standard`, `table-interactive`, `table-selectable`
- **Typography** → `@components/typography.html` — `typography-display`, `typography-body`, `typography-label`
