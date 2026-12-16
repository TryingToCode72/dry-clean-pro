# Best Clean Manager: notes for Claude

## How Raf wants work done
- **To-do list rule:** Raf's requests go on the to-do list below. Do not implement them one by one.
  Implement them only when Raf gives the command for a batch upgrade, then do the whole batch together.
- Use Raf's `ui-ux-design` skill for any design work. SaaS look (gradients, smooth animation) that still runs well
  on weak hardware. Self-score honestly and keep improving until at least 9/10.
- Be meticulous: test your own work (Wine on Linux, fresh data folder) and redo it if needed.
- Keep real customer names and data out of the repo (it is public).

## To-do list
Status: [ ] waiting for a batch command, [x] done (with the commit that did it).

Batch 1 (commanded 2026-12-15), all done in the "Batch upgrade 1" commit:
1. [x] Remove "Our cut" from each weekly sheet/tab, its CSV/Excel export and its printout. Only partners see it, in Books and the Totals sheets.
2. [x] Better UI graphics: vector line icons (UI/Icons.cs), icon rail sidebar, header stat chips, icon stat tiles, empty states.
3. [x] Import/export of everything as one multi-sheet Excel workbook: week sheets, Totals sheets, Prices, Personal Info Main (UI/WorkbookIO.cs).
4. [x] Better print UI: themed print screen with page preview, printer, copies, zoom (Printing/PreviewForm.cs).
5. [x] Ctrl+Z / Ctrl+Y (also Ctrl+Shift+Z) undo/redo per week, plus a History menu to jump back (SheetHistory in UI/SheetPage.cs).
6. [x] Weekly sheet almost full screen: sidebar is a 68px icon rail that pops out on hover (pin with "Keep menu open"), week details in a slide-in panel (Ctrl+.), pop-out menus for Print / Export.
7. [x] The week summary prints on the אחראי tag of every tag print (Raf asked for it on that tag). Never shows Our cut.
8. [x] Self-scored 9/10 after testing on a fresh install.

Polish pass (Raf asked 2026-12-15, "polish them and everything again"), done in the "UI polish pass" commit:
- [x] Print screen top bar (pager, zoom group, copies stepper), Settings rebuilt as sections with a saved/unsaved status,
  clearer disabled buttons (undo/redo), icons on every main button, laptop size (1366 px) checked on every page.

Logo and icons (Raf asked 2026-12-15, "make sure all the logos are top tier and all the icons as well"), done in the "Logo and icons" commit:
- [x] New mark (teal tile, white hanger, sparkle) for the exe icon, window icon and sidebar logo; .ico has 10 sizes, 16-24 px hand-tuned.
- [x] UI icons: new undo/redo, person and restore icons; line weight scales with icon size. Check with `--render-icons <dir>`.

Batch 2 (Raf's list, 2026-12-16):
1. [ ] Sharp on high-DPI screens: on Raf's HP laptop everything looks blurry ("480p, not 4K"). Find why and fix it.
2. [ ] Login PIN to open the app.
3. [ ] Password to show credit card info (Info 1-3) and to print credit card tags. (So Info 1-3 are card details: keep them encrypted.)
4. [ ] Typing a new name on a Credit row looks the customer up by name automatically and fills the ID (no F4 needed).
5. [ ] All shortcuts move from F keys to Ctrl+number keys.
6. [ ] Import and export let you choose what to include: which weeks, price list or not, customers, Totals, etc.
7. [ ] Price list becomes a spreadsheet like the weekly sheet.
8. [ ] Remove Multiplier and the אחראי line from the main weekly sheet. אחראי becomes a separate side panel, with a notes box beside it.

Next batch: (empty, add Raf's requests here)

## Decisions and gotchas
- Menus are drawn by the app (UI/Menus.cs PopupMenu), not ToolStrip/ContextMenuStrip: with DpiUnawareGdiScaled, ToolStrip's
  modal menu filter threw "Failed to get thread's DpiAwareness context" and crashed under Wine. Do not reintroduce ToolStrip menus.
- Exe size: the self-contained bundle carried WPF (about 48 MB) that nothing uses. The csproj drops it (WpfOnlyFiles), 75 MB -> 55 MB.
  Trimming/NativeAOT are not supported for WinForms. Framework-dependent single file would be ~12 MB but needs the .NET 8 Desktop Runtime installed.
- Phone numbers starting with 0 are written to Excel as text (else Excel drops the 0).
- Import replaces a blank week with the same date (a new install starts with one); weeks with orders are never overwritten.
- linux-preview/preview.html still shows the older layout (before batch 1).
- Shared UI pieces in UI/Theme.cs: ButtonGroup (joined buttons), Toggle (switch), Callout (tinted note), KeyHints (key caps),
  Theme.PaintChecks (teal grid checkboxes), ColumnFitter (grid columns never cut off; drops low-priority columns on narrow screens),
  StatTile.SameSize (tiles in a row share figure size and short captions). Ask.Fields = themed dialog with inputs; use it, not a plain Form.

- Brand: `brand/` holds the mark's SVG sources and the scripts that make app.ico (see brand/README.md). UI/Brand.cs draws the
  same mark in GDI+ (same 256-unit coordinates); change both together. Windows get the icon from the embedded app.ico (all sizes).

## Build and test
- Build: `dotnet build`, tests: `dotnet test` (DryClean.Core logic + xunit).
- `DryCleanPro.exe --render-sample <dir>` renders sample printouts to PNG; `--render-icons <dir>` draws every icon and the logo at real sizes to icons.png. Env `BESTCLEAN_DATA_DIR` picks the data folder,
  `BESTCLEAN_RENDER_DIR` renders print jobs to PNG instead of a printer.
