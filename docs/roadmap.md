# uwPDF 1.0.x roadmap

**Proposed for approval.** The published baseline is [uwPDF 1.0.15.0](https://github.com/A-BenLi06/uwPDF/releases/tag/v1.0.15.0). The table uses short milestone numbers. For example, 1.0.16 maps to package version `1.0.16.0` and release tag `v1.0.16.0`.

The handwritten backlog supplies the item numbers below. Tabs and windows are separate milestones, as are the primary Live Tile and pinning a PDF to Start. The roadmap interprets the link gesture as Ctrl+click and allocates one milestone to physical touchscreen verification and fixes for defects it reproduces.

## Reading stability and navigation

| Milestone | Scope | Acceptance |
| --- | --- | --- |
| 1.0.16 | **Rapid-scroll flicker** (item 1) | Reproduce the issue on 1.0.15 and compare the same fast wheel and scrollbar sequences on short and long PDFs. Cover both directions, cold and warm rendering, and default and elevated zoom. Visible rendered pages stay stable, newly encountered pages resolve when scrolling settles, and the final reading position is correct. |
| 1.0.17 | **Zoom raster clarity** (item 7) | Check fine text and line art at 100%, 200%, and 400% across display scales on the same PDF. After zoom settles, pages refine to the target scale, text highlights and ink align, and raster memory remains within the existing policy. Include a scanned PDF to check behavior on image-based pages. |
| 1.0.18 | **Physical touchscreen verification** (item 9) | On a Windows 10 22H2 touchscreen, verify flick scrolling and reversal, pinch zoom, long-press text selection, and touch panning in ink mode. Where a pen is available, verify switching between finger panning and pen inking. Record the device, OS build, package version, and results. Scope any fixes to reproduced touch defects. |
| 1.0.19 | **Jump to a page by number** (item 5) | Enter a page number to jump to the first, middle, or last page. The current-page indicator and thumbnail selection follow the jump, and the reader respects its zoom mode. Invalid input keeps the current page and gives clear feedback. |
| 1.0.20 | **Search result arrow keys** (item 6) | With focus in the search field, Up selects the previous match and Down selects the next. Cross-page navigation and wraparound work, including with existing Enter and Shift+Enter shortcuts. Arrow keys still turn pages when the reader has focus. |
| 1.0.21 | **Ctrl+click embedded PDF links** (item 8) | Ctrl+click jumps to the linked destination inside the PDF or opens an HTTP(S) link in the default browser. Hit testing stays correct after zoom and scroll. Ordinary clicks, text selection, and inking retain their current behavior. |

## Files and document sessions

| Milestone | Scope | Acceptance |
| --- | --- | --- |
| 1.0.22 | **Show the current PDF in File Explorer** (item 10) | Open the parent folder and select the original PDF for documents opened from the picker and by file association. Show clear feedback if the source location is unavailable. Verify access and fallback behavior on the supported Windows baselines. |
| 1.0.23 | **Multiple document tabs** (item 2) | Open two PDFs in one window, switch tabs, and retain each document's page, zoom, and pending annotations. Saving or closing a tab acts on the correct PDF and handles pending edits. |
| 1.0.24 | **Independent document windows** (item 2) | Open a document in a second window and read two PDFs side by side. Each window keeps independent document state. Closing one leaves the other usable, and opening the same file twice cannot silently discard annotations. Use a UWP windowing approach compatible with the current baselines. |

## Windows shell integration

| Milestone | Scope | Acceptance |
| --- | --- | --- |
| 1.0.25 | **Primary Windows 10 Live Tile** (item 4) | Check the existing Start tile on Windows 10 22H2. Supported tile sizes show the expected cover and progress information. Switching PDFs or turning pages updates the appropriate content without stale details. |
| 1.0.26 | **Pin an individual PDF to Start** (item 4) | A confirmed pin creates a distinct Start entry. Launching it from a closed app opens the correct PDF. Unpinning works, and inaccessible or deleted PDFs get clear feedback. Verify on Windows 10 22H2. |
| 1.0.27 | **PDF thumbnails in File Explorer** (item 3) | In supported Explorer icon views, an installed thumbnail provider shows the PDF's first page. Unreadable PDFs fall back to a file icon, Explorer stays responsive, and package update and uninstall behave cleanly. Validate the package, architecture, and distribution path before promising coverage. |

## Approval and release

1. Approve the roadmap before starting 1.0.16.
2. For each active milestone, provide a versioned candidate, the focused acceptance results, and any device or package checks still pending. Use Windows 10 22H2 Pro for Workstations as the primary acceptance environment. Track runtime results separately from architecture build and package checks.
3. Revise the active milestone based on feedback. Begin the next milestone only after explicit acceptance of the current one.
4. For a GitHub release, publish signed installable packages with verified SHA-256 hashes, a tag pointing to the build source, and release notes that lead with the user-visible change. See the [release conventions](../AGENTS.md) and [release workflow](ci-cd.md).

The current package minimums are Windows 10 1607 for x86, x64, and ARM32, and 1809 for ARM64. Multi-window work can use UWP `ApplicationView` on those baselines. The documented packaged Explorer thumbnail handler requires a full-trust desktop entry point and Windows 10 1703 or later, so 1.0.27 has a feasibility checkpoint before implementation. Bring any proposed change to the supported package or OS baseline back for approval. [UWP windowing](https://learn.microsoft.com/en-us/windows/apps/design/layout/show-multiple-views) · [Explorer thumbnail handler](https://learn.microsoft.com/en-us/uwp/schemas/appxpackage/uapmanifestschema/element-desktop2-thumbnailhandler)

Live updates on the primary Start tile are a Windows 10 feature. The document pin milestone covers the per-document shortcut and its activation. [Microsoft Start tile guidance](https://learn.microsoft.com/en-us/windows/apps/design/shell/tiles-and-notifications/secondary-tiles)
