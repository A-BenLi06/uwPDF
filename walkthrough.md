## 2026-12-04 16:58:39 +08:00 — Document tabs and windows integration

- Mount a document tab host on every ApplicationView. Track original PDF ownership per tab across all windows and reuse an open tab when the same source is opened within that view.
- Flush all tabs on view consolidation and release their leases only after the drafts are safe. Preserve the existing per-tab save prompt and marshal suspension, resume, and view events to each owning dispatcher.
- Point native QA startup hooks at the active tab in the primary view. Retain both milestone entries and use version 1.0.24.0 for the combined session source.

## 2026-12-04 16:18:39 +08:00 — Native reader QA setup

- Route the existing draft, editing, theme, and zoom smoke entry points through the primary reader window created by the session host.

## 2026-12-04 16:13:34 +08:00 — 1.0.24 independent document windows

- Create an ApplicationView on its own dispatcher for each new reader window. Construct separate reader, XAML brush, and document state on that view thread.
- Claim each source PDF for one window at a time to protect its annotations and draft. Flush each view on suspension or consolidation and release its file after cleanup.
- Added a concurrent document-ownership regression. The independent tabs and windows branches both touch app activation and should reconcile host lifetime when combined.
- Route the existing draft, editing, theme, and zoom smoke entry points through the active tab reader created by the session host.

## 2026-12-04 16:08:44 +08:00 — 1.0.23 document tabs

- Host one reader session per PDF. Switch the active XAML reader while retaining annotations, page geometry, and an explicit scroller position. Suspend inactive render workers and detach view-level event handlers.
- Reuse the existing Save, Don't Save, and Cancel flow before closing a document tab. Flush every session draft on app suspension and route repeated opens to the existing session.


## 2026-11-19 15:47:58 +08:00 — Website positioning and Microsoft Store controls

- Lead the four localized homepages with native UWP, the original Edge PDF reading experience, and the ease of opening PDFs in macOS Preview. Describe touch scrolling and simple ink and highlighting with Surface Pen.
- Remove decorative link symbols and keep the localized search title and description aligned with the homepage.
- Give the Microsoft Store badge and its fallback one layout slot. Select visibility from the browser's custom-element registration state so only one control takes space.
- Verified Astro checks, the eight-page build, and SEO output. The Browser plugin was unavailable, so Playwright checked four locales at widths from 320 to 1448 pixels with the vendor request blocked and then with simulated element registration.
- Include the existing untracked website source as the baseline for this repository's website.

## 2026-11-19 16:04:28 +08:00 — Restore the previous website

Restored the previous homepage copy, SEO text, decorative symbols, and Microsoft Store badge layout. Returned the website to its prior untracked state without deleting local files. The production build and SEO checks passed.

## 2026-12-04 00:55:27 +08:00 — Propose the 1.0.x roadmap

- Verified 1.0.15.0 as the latest GitHub release and current package version. Proposed 1.0.16 through 1.0.27 in [the roadmap](docs/roadmap.md), with rapid-scroll flicker first and explicit approval between milestones.
- Assigned separate versions to tabs and windows, and to the primary Live Tile and individual PDF pins. Gave physical touchscreen verification its own milestone and identified the packaged Explorer thumbnail compatibility checkpoint.

## 2026-12-04 01:07:41 +08:00 — Stabilize fast scrolling for 1.0.16.0

- Keep a cached page presenter ready on each side of the viewport at normal memory pressure, including at elevated zoom. Preload only rendered pages and load their annotations once they enter the viewport. Retain the existing memory budget and constrained-mode eviction.
- Prefetch missing pages without redrawing cached neighbors. Treat a native scrollbar thumb drag as active scrolling so visible first renders take priority over refinement and other settled work.
- Added production-method regressions for the warm cache, the presentation margin, annotation loading, and constrained eviction. The two targeted checks failed against 1.0.15.0 as expected. The candidate passed the focused memory, scheduler, render-loop, scroll activity, raster, keyboard, zoom, startup, and search navigation checks.
- Set both manifests to 1.0.16.0 and added release notes for the local acceptance candidate.

## 2026-12-04 13:09:03 +08:00 — Fix remaining flashes for the second 1.0.16.0 candidate

- The original capture showed the compact scrollbar losing contrast for about 233 ms during reverse wheel scrolling. Resolve native indicator and track states at the scrollbar template boundary so a conflicting storyboard cannot hide the thumb between updates.
- Use the document's page geometry to keep pending page outlines present when the native viewport moves ahead of rendering. Batch the outlines into lightweight paths. Attach available rasters for the next viewport, wake the renderer at normal priority, and use a smaller first raster during active input.
- Extend the production-method regression to cover attaching cached rasters for the next viewport, the pressure and zoom guards, and annotation loading on viewport entry. Keep the version at 1.0.16.0 and stage the revised candidate separately.

## 2026-12-04 13:39:43 +08:00 — Keep thumbnail cards present during fast sidebar scrolling

- A captured right-pane wheel run lost all cards and page labels for about 267 ms. Keep the current and upcoming thumbnail ranges mounted during the native view change. Add the destination cards before evicting old rows and retire their rasters through the existing frame queue.
- Render visible thumbnail images during independent sidebar scrolling while the document render scheduler retains priority. Buffer rows wait for sidebar motion to settle. An asynchronous render or failure may update only the thumbnail instance that requested it in the current document.
- Keep the user's sidebar viewport during wheel, touch, or thumb input. Prepare rows before a programmatic follow jump. Add a production-source regression for intermediate realization, bounded preparation, eviction order, and raster eligibility.

## 2026-12-04 13:45:49 +08:00 — Cover the thumbnail extent during compositor-only scrolling

- The viewport callbacks improved the distant thumb drag. The repeated wheel replay still exposed an empty sidebar for about 267 ms while the compositor moved between XAML callbacks.
- Reuse the batched paper geometry for a continuous layer of thumbnail card silhouettes sized from page aspect ratios. Realized buttons paint over the silhouettes on the same theme surface. The scrolling extent and thumbnail input still come from the native `ScrollViewer`.
- Keep numbered row visuals and image rasters virtualized. Verify the cold wheel replay separately from the thumb drag and the document-driven sidebar jump.

## 2026-12-04 13:49:15 +08:00 — Align thumbnail layers in short documents

- The short-document smoke test exposed an extra paper silhouette above the first thumbnail when the native scroller centered the rows. Set the height on the shared extent so both canvases receive the same placement in short and long documents. The viewport regression now checks which element owns that height.

## 2026-12-04 14:05:26 +08:00 — Prioritize visible raster density for 1.0.17.0

- Replace the fixed detail pixel limit with a visible crop planned in device pixels. Include padding only when it fits at the requested density, and share the existing cache budget by actual visible page area. Round interior crop boundaries on the pixel grid.
- Track achieved patch density and coverage so resizing, DPI changes, small zoom adjustments, and budget recovery refine the visible crop when needed. Keep the overview and the existing detail crop attached while work runs, and discard a stale completion.
- Cap the software fallback before allocation to account for its CPU and GPU copies. Preserve the native renderer, document coordinates, and the existing 64 MiB maximum raster cache policy.
- Add raster budget, rounding, clipped-page and fallback checks. Bump both package manifests and add 1.0.17.0 release notes.

## 2026-12-04 14:13:21 +08:00 — Refresh zoom detail after a viewport-only resize

- Wake the raster scheduler from the existing deferred resize callback. A resize can reveal more of the page while preserving native zoom and scroll offsets, so the settled viewport needs its own refinement notification.

## 2026-12-04 14:29:47 +08:00 — Refine the entire visible crop on short pages

- The 400% scan replay matched the enlarged 293-pixel overview. Offscreen native draws were sharp at the full 780-pixel output. The on-screen probe traced the difference to a native offset beyond the page extent, which made the detail scheduler treat the fully visible scan as offscreen.
- Clamp the reported scroll coordinates to the scaled page stack before selecting visible pages and computing detail regions. Preserve in-range offsets and add a regression for a fully visible page at 400%.
- Extend the isolated native zoom QA to check actual raster dimensions, physical density, retained bytes, layer alignment, and width-only resizing. Track the separate opening-frame probe alongside the focused zoom checks.

## 2026-12-04 14:35:18 +08:00 — Keep high-DPI fallback rasters within the pixel allocation

- The Windows stream renderer returned a 975×825 bitmap for a 780×660 size request on the 125% display. Convert the physical pixel target to DIPs before encoding and normalize the decoder output to the target when rounding or a display change leaves a difference.
- Account for the decoded bitmap dimensions when retaining CPU and GPU copies. Add a regression for 125% scaling and a change in the stream renderer's device scale between planning and decoding.

## 2026-12-04 14:47:44 +08:00 — Render ordinary zoom at the display pixel size

- The previous 100% candidate used the same 1.5x overview as 1.0.16. Offscreen native renders showed a loss of thin-rule contrast when resampling that overview at reading sizes. Chrome also displays the same nominal zoom label at a different physical size, so compare real captures at matched geometry.
- Draw visible pages at the physical display size through the usual fit and reading magnifications when they fit the existing raster budget. Replace both larger and smaller cached samples after the view settles so the final image does not depend on zoom direction. Retain the bounded overview and viewport detail model at high zoom.
- Cover physical target selection, exact-size reuse, the budget guard, and repeated normal-scale zoom-in and zoom-out in the raster and instrumented zoom checks.

## 2026-12-04 14:53:49 +08:00 — Align reading detail with the screen pixel grid

- The first device-sized reading build improved thin strokes at 100%. Its 125% replay still looked soft because native zoom places the page and its image at fractional physical pixels. Keep the full-page raster as a continuous underlay and express the sharper crop on the actual device grid.
- Use the realized page's position in the root visual to align both crop boundaries without moving PDF geometry, notes, or ink. Keep fractional page edges within the source bounds. Reuse the crop through whole-pixel movement and redraw it after a change in subpixel phase or raster density.
- Check fractional origins, alignment after zoom and panning, and reading raster limits alongside the existing high-zoom tests.

## 2026-12-04 15:07:41 +08:00 — Preserve reading detail through live optical zoom

- Paired captures of the same frame showed that the in-process image was sharp while live desktop compositing applied a further fractional translation. Changing Canvas placement to a render transform produced the same live pixels. A native raster and filtering model reproduced the blur and showed that two source samples per screen axis reduced its effect.
- Keep the exact-size page image at 100%. At other reading zooms, render the visible aligned patch at twice the physical sampling density where it fits the existing budget. Keep the page image and the existing detail behavior available when the denser viewport patch is outside that budget.
- Extend the grid regression to check the doubled sample count, preserve screen placement, and exclude reuse after a fractional pan or a density change.

## 2026-12-04 15:16:05 +08:00 — Apply zoom across the fit boundary as one layout change

- A maximized Letter document reproduced a XAML layout cycle during the animated 125% to Fit transition. An earlier signed 1.0.17 candidate also hit the same XAML fault when zooming from 100% across the vertical viewport boundary.
- Apply explicit zoom changes directly when the scaled page stack begins or ceases to fit in either dimension. Keep ordinary animation when both endpoints use the same scrollbar and centering layout. Cover both directions of the maximized Letter case and retain anchor and animation checks for other zooms.

## 2026-12-04 15:40:28 +08:00 — Commit text selection on a completed touch hold

- The isolated UWP reader reproduced a selected word and a native Copy menu remaining open after `Holding.Canceled`. At the start of a hold, remember the candidate word location. Commit selection and open the menu only when Windows completes the same hold. Invalidate the pending hold when another input or a document change supersedes it.
- Extend the reader editing harness to cover canceled and completed holds and preservation of an existing text range. The harness exercises the production hold handler and XAML flyout with a synthetic PDF.
- Set both manifests to 1.0.18.0 and add release notes. The local Windows 11 host exposes a virtual touchscreen. Flick and reversal, pinch, text selection, and finger panning in ink mode still require physical Windows 10 22H2 verification.

## 2026-12-04 15:51:19 +08:00 — Open the mouse selection menu on right-click

- Finalize mouse drag and double-click selection without opening a flyout. Keep the existing right-click menu and preserve the range when the click hits selected text. Selection handles capture only the primary mouse button so a right-click can reach the context handler.
- Use the releasing pointer type to open the menu after a touch grip drag and retain the touch hold and double-tap paths. Update the native reader checks for mouse release, touch grip release, and stale callbacks. Keep the package version at 1.0.18.0 for the revised candidate.

## 2026-12-04 16:07:35 +08:00 — Jump directly to a page number

- Add a page-number flyout to the existing HUD counter. Accept decimal page numbers and keep the current view while showing the valid range after invalid input. Scope the dialog to the document that was open when it appeared.
- Reuse the existing page and zoom navigation. Retain an explicit target when native scrolling clamps its top edge, so short ending pages still select their own counter and thumbnail.
- Add localized strings in all four app languages, validate input boundaries, and set both manifests to 1.0.19.0.

## 2026-12-04 16:15:12 +08:00 — Use the SDK 14393 numeric input scope syntax

- Set the page number field's native numeric input scope with the `TextBox.InputScope` attribute. The SDK 14393 XAML compiler requires its supported property syntax for this control.

## 2026-12-04 16:17:30 +08:00 — Run the page-number regression under Windows PowerShell

- Write the full-width digit fixture as a C# Unicode escape. The same test now reaches the intended character when CI invokes it through the legacy Windows PowerShell host.

## 2026-12-04 16:25:56 +08:00 — Exercise the page-jump reset in the zoom harness

- Include the page target in the isolated zoom model and verify that reopening a document discards an earlier numeric jump. The native reader replay covered invalid input, fit mode and a short last page.

## 2026-12-04 16:06:05 +08:00 — Navigate search results with Up and Down

- Route vertical keys from the focused search textbox through the shared previous and next match commands. Register for handled textbox events so native caret handling cannot swallow the shortcut. Leave modified arrows and in-progress IME composition with text input.
- Preserve Enter, Shift+Enter, Escape, and document navigation outside the search textbox. Reuse the existing asynchronous match navigation, including cross-page movement and wraparound.
- Extend the keyboard handler regression and run the existing text-search and search-scroll checks. Set both package manifests to 1.0.20.0 and add release notes.

## 2026-12-04 16:16:53 +08:00 — Follow embedded PDF links with Ctrl+click

- Route Ctrl-modified mouse taps to link hit testing. Use normalized page geometry from the existing native document worker, and discard lookups when the document or selection interaction changes during extraction.
- Resolve internal page destinations and their coordinates with MuPDF. Preserve the active fit behavior and pass only absolute HTTP and HTTPS URLs to the system browser. Unmodified clicks and ink tools retain their input paths.
- Extend the shared document-core test with a cropped page, an XYZ destination and an external URL. Set both manifests to 1.0.21.0.

## 2026-12-04 16:20:07 +08:00 — Compile link routing on the 14393 managed target

- Import the WinRT await extensions for the projected link collection and check the HTTP schemes through the available URI API. Keep hit testing in a task separate from mouse event routing so the isolated reader can verify it against actual PDF links.

## 2026-12-04 16:10:46 +08:00 — Reveal the original PDF in File Explorer

- Add a localized reader command for the original document. Resolve access from its granted StorageFile, pass that same file to Explorer for selection, and preserve the current reading and annotation state.
- Use the Windows 10 1809 path launcher through the version-checked C++/WinRT bridge when picker or file activation grants access to the PDF alone. Keep the StorageFolder launcher for older Windows and permitted parent folders. The command reports a localized message when Windows cannot find or open the original location.
- Exercise broker and folder routes, pathless and missing files, repeat clicks, and switching documents while the location is being resolved. Set both package manifests to 1.0.22.0 and check the native class registration during packaging.

## 2026-12-04 16:33:32 +08:00 — Verify the original PDF before opening its location

- A signed desktop test showed that Windows retained cached file properties after the already-open original was deleted. The shell opened the remaining folder without selecting a PDF.
- Open and immediately dispose a read stream from the granted StorageFile before launching Explorer. Use the same StorageFile and its current path so Windows can still follow a rename. Keep the existing dialog and document-switch checks.
- Exercise readable originals and cached metadata for a missing original. Verify that the missing file shows the localized notice without an Explorer launch and that a completed probe closes its stream even after a document switch.

## 2026-12-04 16:57:13 +08:00 — Integrate the reading navigation milestones

- Merge the page number, search arrows, embedded links and Explorer branches in version order. Retain both page-jump and Explorer checks in CI and set both integration manifests to 1.0.22.0.
- Keep the numeric jump's explicit target for clamped short pages. Clear that target on a link or ordinary page move. Use embedded coordinates in continuous view and retain whole-page fit when active.
- Exercise the shared production methods for a short final page, document coordinates at 200% zoom, ordinary scrolling after a link, and numeric and link destinations in fit mode.

## 2026-12-04 17:00:32 +08:00 — Combine document sessions with reader navigation

- Merge the tab and window integration into the navigation integration. Keep one tab host per window and both menu commands for opening a new window and revealing the original PDF in Explorer.
- Keep the navigation and document-session localizations and all related CI entries. Both package manifests advance to 1.0.24.0 at this merge.

## 2026-12-04 16:07:20 +08:00 — Update the Windows 10 Start Live Tile

- Page scrolling previously reached only the lightweight page indicators and skipped the Live Tile update. Schedule the tile from the shared indicator path so page turns and document changes publish the latest state.
- Measure cover dimensions before rasterizing, then scale the decoded pixels to the cover bounds. Keep the active cover intact while preparing the next notification, and discard stale page or document results.
- Validate the four notification layouts, portrait and landscape cover sizing, localized progress, and file-name escaping. Windows 11 is the local build host. Start tile appearance and behavior still need Windows 10 22H2 acceptance.

## 2026-12-04 16:10:41 +08:00 — Pin individual PDFs to Start

- Add a file-specific Start shortcut through the native secondary tile confirmation. Use an opaque tile token and the platform future-access list so the tile contains no file path and can reopen the PDF after the app closes.
- Detect existing pins by the saved storage item, retain the file grant while its tile exists, and reclaim grants for tiles removed from Start. Validate launch arguments against the invoking tile ID, and use the reader's unsaved-annotation prompt before a warm activation replaces an open file.
- Localize the pin and unpin actions and the missing-file message. Test the tile token and activation-route checks. The local Windows 11 host can verify the UWP build. Creating, opening from cold, and removing a document tile still need Windows 10 22H2 Start acceptance.

## 2026-12-04 16:21:47 +08:00 — Add an optional File Explorer PDF thumbnail companion

- Register the companion's own PDF association and packaged COM surrogate using the documented desktop thumbnail extension. Keep the reader's Windows and Store requirements unchanged. Installation leaves the current PDF default in place, and the companion opens selected PDFs through the reader's normal file activation.
- Render first pages from the Shell's read-only stream in the surrogate. Limit the input length and returned bitmap dimensions and let Explorer show the file icon when rendering fails.
- Add x86, x64, and ARM64 package builds and a native test for thumbnail pixels, bounds, stream initialization, and malformed input. On the available Windows 11 x64 host, register the companion, exercise the real packaged COM surrogate, and remove it with the existing PDF default intact. A separate Windows 10 22H2 Explorer visual acceptance pass remains open.
- Set the two reader manifests and the companion manifest to 1.0.27.0.

## 2026-12-04 16:25:30 +08:00 — Supply the selected file to the Explorer launcher

- The Shell listed the packaged companion as an Open With choice, but the initial smoke test did not launch the reader. Declare the documented quoted file parameter for packaged desktop associations so a path containing spaces reaches the launcher intact.
- Mark the companion association as accepting one file per command, matching the reader activation path.

## 2026-12-04 16:56:50 +08:00 — Integrate the Windows shell milestones

- Merge the Live Tile, PDF Start pinning, and optional Explorer thumbnail branches in order. Carry both focused reader regressions into CI and keep the companion in its own package.
- Set both reader manifests to 1.0.27.0 and keep their architecture-specific Windows requirements.

## 2026-12-04 17:04:05 +08:00 — Integrate Windows shell actions across reader sessions

- Open a pinned PDF through the active tab host and its document ownership checks. Serialize pin and unpin operations across windows so an unfinished Start confirmation retains its file grant.
- Publish the primary Live Tile from the selected document in the last activated reader window. Serialize shared cover writes, invalidate cached covers on ownership changes and discard pending publications from old owners.
- Keep all navigation and shell menu actions, four localization catalogs, all focused CI checks, and both reader manifests at 1.0.27.0. The Explorer thumbnail provider remains an optional desktop companion.

## 2026-12-04 17:08:28 +08:00 — Keep reader QA launch hooks compatible with the session host

- Update the isolated draft, editing, theme, and zoom launch scripts to match the integrated app's null-safe launch routing. Return the existing tab host from each injected QA path, the same return type as normal launch startup.

## 2026-12-04 17:17:31 +08:00 — Restore one PDF per reader window

- Remove the document tab host and its UI resources. Each Windows view owns one PDF reader. Keep the separate-window command and open additional PDFs from a multi-file activation in their own windows.
- Use the same replacement transaction for the picker, file activation, and pinned PDFs. Check the document lease and honor the annotation save prompt before changing files. Flush drafts when a window closes or the app suspends.
- Ignore pending prompt results after a view closes, and reject queued open requests once a secondary window finishes writing its draft for close.
- Keep the primary Live Tile tied to the last activated window and reject stale updates. Update the isolated reader launch hooks and focused tile tests for the single-reader window.

## 2026-12-19 12:59:38 +08:00 — Temporary worktree cleanup

Verified that all 34 uwPDF worktrees under C:\tmp were clean and their commits remained reachable. Used Git to remove the worktrees while retaining branches, including the separate Xbox commit. Preserved the standalone window lifecycle tests and two build scripts in the ignored artifacts/tmp-recovery-20261219 directory. Git unregistered all 34 worktrees but left part of uwpdf-122-feature with two dangling junctions. Local policy blocked direct removal of the residue. Free space increased by approximately 51.6 GiB. Left unrelated JavaScript files alone.

## 2026-12-19 13:34:40 +08:00 — Historical APPX cleanup

Unregistered 35 project QA deployments older than 1.0.27 for the current user with PreserveApplicationData. Checked each manifest before recycling its inactive deployment directory. Verified that the developer preview and both 1.0.27 QA registrations still have manifests.

Recycled 718 historical packaging files from AppPackages, CI, the duplicate 1.0.15 audit set and superseded candidates. The files and loose deployments total 2,943,186,242 bytes before filesystem accounting. Left the Recycle Bin intact for recovery. Kept release metadata and scripts. Verified SHA-256 against the installer manifests for 120 files across 15 release and latest candidate sets, and inventoried 20 local Store upload files. Local CSV inventories are in artifacts/package-cleanup-20261219-132850.

## 2026-12-26 20:50:59 +08:00 — Merge upstream workflow updates into main

- Merged origin/main at bacb6f8 into local main at ac7dd6e to retain the 1.0.27.0 reader work and the upstream GitHub Actions updates. The merge applied cleanly and changed only the build, CI, and release workflows before this log entry.
- Ran scripts/Invoke-CiTests.ps1 on the merged tree. All 24 regression suites passed, along with the release asset, release source, and localization checks. The localization check covered 239 resources in four languages.

## 2026-12-26 21:13:07 +08:00 — Publish uwPDF 1.0.27.0 on GitHub

- Built the [release](https://github.com/A-BenLi06/uwPDF/releases/tag/v1.0.27.0) from main at c41f8e1 in a clean detached worktree. The earlier four-platform candidate predated the removal of tabs. The annotated tag v1.0.27.0 resolves to the exact release source.
- Signed four reader packages and three optional Explorer thumbnail packages with the existing sideload certificate. Included four complete installer ZIPs, the public certificate, combined build metadata and SHA-256 checksums. The Chinese release notes cover the changes since 1.0.15.0 and explain how to install the optional companion.
- Verified architecture, Windows baselines, WinRT registration, package signatures and payloads, installer contents and dependency signatures. The x86 and x64 thumbnail fixtures passed. Downloaded all 14 draft assets and compared their hashes with the original files and GitHub digests before publication. Confirmed Latest status and rechecked the published digests.
- Archived the verified files under artifacts/releases/v1.0.27.0 and logs under artifacts/release-audit-1.0.27.0. ARM device testing and Windows 10 Start, Explorer and physical touch acceptance remain outstanding.
- Removed the shared source junction before cleanup. Git unregistered the temporary worktree but left files in C:\tmp\uwpdf-r27. Local policy blocked recursive removal of the remaining directory.

## 2026-12-26 23:04:40 +08:00 — Full-screen PDF presentation for issue #9

- Added More → Present and F5 in each reader window. Keep the reader viewport at its original size while a separate full-screen surface fits one PDF page at a time. The session tracks its own page and only exits full screen when it entered that mode. Reuse the temporary print snapshot for editable annotations and discard stale renders on rapid navigation or exit.
- Added mouse, wheel, swipe, keyboard and page-key remote navigation, G for page entry, B/W for blanking, and Esc to return. Localized the menu, exit action and errors in all four languages. Documented controls in README.md. Dual-display presenter view remains a separate follow-up.
- Ran scripts/Test-Presentation.ps1 in an isolated x64 Debug UWP package using a three-page mixed-orientation PDF. Verified real full-screen rendering, keyboard focus, page bounds, latest render selection, black/white covers, number validation, wheel and swipe logic, control hiding and exit during rendering. Returned to the original offsets at 135% and restored fitted page two on a second pass. The script invokes handlers in process. Physical touchscreen, remote input and multi-monitor hardware still need hands-on checks.
- All 27 existing CI checks passed with 243 resources per language. Rebuilt the x64 Debug APPX without the QA entry point and verified the executable. Left the published 1.0.27.0 tag unchanged.

## 2026-12-27 02:27:04 +08:00 — Unified UWP title bar and document tabs

- Adopted the Windows-style top tab row. One document has a single 40 DIP toolbar with its file name and page counter, and multiple documents add a 36 DIP tab row with system caption insets. Narrow windows move Share and Save into More. Used the UWP 14393 title bar, XAML and Composition APIs.
- Moved Pages and its toggle to the left, aligned the extent and preview cards at the top, and matched their virtualized backdrops. Updated button states and icons, added paper shadows and increased the gutters. The bottom controls only appear near the lower edge or on focus, fade after exit and release hit testing. Replaced the slider with width and page fit in the percentage flyout.
- Adapted the earlier tab host to retain each reader and route activation, draft cleanup, Live Tile ownership, keyboard shortcuts and presentation mode. Added a picker button, middle-click close, reopen history, reordering, moving to another window and merging via the tab or single-document filename. Moving edited PDFs prompts for a save decision. Transfer ownership only after the destination confirms its viewport, since an immediate move back could otherwise capture the initial 100% zoom.
- Ran scripts/Test-Presentation.ps1 with and without -Tabs in an isolated x64 UWP deployment. Checked single, narrow and three-tab layouts, switching, closing, reopening, live secondary-window transfer, immediate merge and full-screen presentation restoration. The tests invoke navigation and transfer handlers directly. Physical drag and key input, high contrast, ARM devices and an actual Windows 10 1607 device remain manual checks.
- All 27 CI checks passed. The x64 Debug build without QA hooks passed Test-PackageBaseline.ps1 with minimum and target 10.0.14393.0. Kept the published release and package versions unchanged.

## 2026-12-27 02:42:49 +08:00 — Page navigation for touch and keyboard

- Moved navigation to the title bar counter and kept zoom in the bottom controls. The counter opens a shared UWP flyout in the reader and presentation. Ctrl+G opens it directly, and G remains available during slides.
- Select the page number on open for replacement. Touch uses an optional 12-key pad with 44 DIP targets and a read-only display to avoid a second keyboard. The slider previews the target and commits on release to avoid rendering intermediate pages. The flyout checks document and presentation identity before navigating.
- Updated four locales, README and native QA. Poll the QA report directly to tolerate the file becoming available during a read. Initial full-screen runs failed at entry or initial slide visibility. A subsequent unmodified full-screen check passed, including jump validation and restoration of scroll, zoom and fit state. The tab suite passed keypad, range, slider and tab checks using handlers. Physical touch and a Windows 10 1607 device remain untested.
- All 27 CI checks passed, with 254 localized resources per language. The x64 Debug APPX passed minimum and target version checks at 10.0.14393.0. Prepared a separate 238-page local demo for the preview only.

## 2026-12-27 12:46:20 +08:00 — Direct page and width fit controls

- Added two touch targets beside zoom so readers can recover a whole page or fill the reading width without opening a menu. Kept the existing localized commands, keyboard shortcut and auto-hide behavior. Used 44 DIP targets for the zoom row and reviewed the rendered toolbar.
- The new native test exposed stale whole-page fit during manual position restoration. Clear fit before applying sidebar layout so an old refit cannot overwrite a restored zoom. Confirmed 135% and the original offsets survive a tab switch after using both fit actions.
- The x64 tabs suite, 27 CI checks and APPX minimum and target checks at 10.0.14393.0 passed. The suite invokes handlers directly. Physical touch was not tested.

## 2026-12-27 12:54:31 +08:00 — One fit button in the zoom toolbar

- Combined the two actions in a single 44 DIP button. Manual zoom leads to whole-page fit, then width fit. The icon, tooltip and accessible name follow the existing fit mode so keyboard and gesture changes also update the next action.
- Kept explicit choices in the percentage menu. Updated README and the native tab test. Verified the page, width and page sequence through the handler, checked both toolbar captures and confirmed tab restoration. Physical touch remains untested.
- All 27 CI checks passed. The x64 Debug APPX retained minimum and target 10.0.14393.0.

## 2026-12-27 13:00:17 +08:00 — Smooth transitions for the fit button

- Commit the native viewport once to avoid scrollbar oscillation when crossing the fit boundary. Animate the paper and its backdrop from their previous on-screen scale and position to the new view with a 220 ms cubic ease-out. Respect the Windows animation preference and cancel on manipulation, wheel input, unload or document reset.
- The native x64 tab suite checked the fit sequence from 53% to 88% and back, including an intermediate scale when Windows animations are enabled and a neutral transform at rest. This test calls the button handler directly. Physical touch remains untested.
- All 27 CI checks passed. Verified the x64 Debug package minimum and target at 10.0.14393.0.

## 2026-12-27 13:11:51 +08:00 — Responsive phone layout for UWP 14393

- Use the compact reader below 500 DIP and on Windows Mobile below 820 DIP. Lowered the desktop minimum width to 320 DIP. Keep a separate caption only where system caption buttons need space. Prioritize page navigation and 44 DIP toolbar actions. Move save, share and document details to More.
- Reduce canvas gutters and shrink oversized pages at startup. Track reading width through narrow resizes while retaining the top reading position. Keep manual zoom and full-page fit separate. Open Pages over the document, dismiss it on selection, backdrop tap or Back, and keep the wide sidebar preference. Wrap annotation tools and size the search card and keypad to the available space.
- Verified 320 and 390 DIP windows in the native x64 tabs suite. Reviewed screenshots of reading, search, annotations and the thumbnail drawer. Fixed search card rendering and the transition from desktop zoom to narrow reading width. Rechecked tab switching, fit, page jumps and transfer. All 27 CI checks passed.
- Built x64 and ARM Debug APPX packages with minimum and target 10.0.14393.0. Temporarily resolved the cached ARM toolchain paths against this checkout for the cross-build and restored the cache manifest. No physical phone or ARM runtime was available.

## 2026-12-27 14:16:33 +08:00 — Slide the Pages pane and restore the Save glyph

- Restored the original Segoe MDL2 Assets floppy disk glyph for Save. Kept the localized command, shortcut and compact menu behavior.
- Slide a fixed-width thumbnail pane from the left over 230 ms and close it over 180 ms. Animate the backdrop on phones and the reserved column on desktop. Keep the thumbnails visible until dismissal, reverse from the current position on repeated taps and respect disabled system animations.
- The native x64 tab suite checked intermediate motion, desktop space, mobile viewport stability, reversal and backdrop dismissal at 320 and 390 DIP. Inspected rendered layouts and the Save icon. All 27 CI checks passed. Both x64 and ARM Debug packages passed the 10.0.14393.0 minimum and target checks. Used temporary local paths for the cached ARM tools and restored the manifest. Physical phone input remains untested.

## 2026-12-27 14:20:57 +08:00 — Native UWP SplitView for Pages

- Moved the virtualized thumbnail list into the left pane of a platform SplitView. Inline reserves the rail width on desktop, while Overlay leaves the narrow reading viewport in place. Both modes close completely. Removed the custom storyboard, translation, placeholder column and dismissal overlay so Windows controls the transitions and light dismissal.
- Observe IsPaneOpen for toolbar and thumbnail state changes. Release thumbnails after PaneClosed, ignoring a stale close if the pane has already reopened. Preserve the desktop preference across compact layout changes and tab restoration.
- The native x64 suite checked desktop width recovery, 320 and 390 DIP overlay geometry, Back handling, rapid reopening, control-driven close and tab restoration. Reviewed the resulting screenshots. The close test sets IsPaneOpen directly. Physical outside taps and an ARM phone remain untested.
- All 27 CI checks passed. Built x64 and ARM Debug packages and verified minimum and target 10.0.14393.0. Temporarily resolved the cached ARM tools against this checkout and restored the local manifest.

## 2026-12-27 14:41:24 +08:00 · uwPDF 1.1.0 on PC, phone and Xbox

- Set the app manifests, file version and Explorer companion to 1.1.0.0. Validate the manifests against the executable file version so a stale hard-coded release number cannot pass unnoticed.
- Adapted the Xbox branch to the current shared reader. Device-family detection selects controller focus, TV-safe layout, larger controls, contextual hints and a local PDF list with a sample. Tabs, page entry, thumbnails, zoom, text search and presentation use the current reader state.
- Keep Xbox read-only and open the original PDF to preserve embedded annotations. Hide editing, OCR, sharing, printing, tiles and separate windows there. PC and phone retain the editing workflow. Updated four locales and the README.
- Passed all 27 CI checks and isolated desktop UWP presentation, tabs (including phone widths) and Xbox mode tests. Xbox tests exercise command handlers. Console deployment, real controller routing, external picking, TV margins and resume remain unverified on hardware.
- Verified Debug builds for x86, x64 and ARM at UWP 14393 and ARM64 at its existing 17763 minimum. Verified the x64 .NET Native Release sideload package at 14393, including native registrations, development signature, file blocks and three dependency signatures. No trust settings changed.
- Store source validation passed on the staged tree. The working directory also contains an untracked website with divergent privacy text. Left that content untouched.

## 2026-12-27 14:50:55 +08:00 · Prepare GitHub release v1.1.0.0

- Added release notes for presentation, tabs, touch navigation and the Xbox reader. Documented shared x64 deployment and the outstanding console checks.
- Build from a clean detached checkout of this commit to keep local web drafts and earlier test packages out of the release.

## 2026-12-27 15:00:03 +08:00 · Publish uwPDF 1.1.0 on GitHub

- Published [v1.1.0.0](https://github.com/A-BenLi06/uwPDF/releases/tag/v1.1.0.0) as Latest after [CI](https://github.com/A-BenLi06/uwPDF/actions/runs/52071303940) passed. The annotated remote tag resolves to cf5aba46f49cbf78b515dd387d743198fd37a0e1, the exact commit used for all seven signed packages.
- Verified the OS baselines, native binaries, WinRT registrations, package signatures, installer contents and dependency signatures. The x86 and x64 Explorer rendering tests passed. The release notes describe the Xbox and ARM hardware checks that remain open.
- Downloaded all 14 draft assets, compared each with local SHA-256 and GitHub digests, then rechecked the public release and Latest status. Archived the files in artifacts/releases/v1.1.0.0 and evidence in artifacts/release-audit-1.1.0.0.
- Detached the shared source junction. Git unregistered the temporary checkout but left build files in C:/tmp/uwpdf-r110.
