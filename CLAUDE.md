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

Batch 2 (Raf's list, commanded 2026-12-16), all done in the "Batch upgrade 2" commit (v1.2.0):
1. [x] Sharp on high-DPI screens: SystemAware DPI + every pixel size through UI/Dpi.cs S(); minimum size fits 1280x720 logical.
2. [x] Login PIN (UI/Security.cs LockScreen), auto-lock after idle minutes, Ctrl+9 locks.
3. [x] Card info password for showing Info 1-3, credit tags with card info and exporting card info (5 minute window).
4. [x] Name typed on a Credit line looks up the customer and fills the ID (Core CustomerLookup).
5. [x] Shortcuts are Ctrl+number (UI/Shortcuts.cs).
6. [x] Import/export chooser (UI/DataChooser.cs): weeks, Totals, prices, customers, card info.
7. [x] Price list is a SheetGrid spreadsheet, saves as you type, own undo/redo.
8. [x] Multiplier off the sheet UI; אחראי in a side panel with notes (UI/SheetParts.cs ResponsiblePanel), can be hidden.
9. [x] Excel-like sheet: letters/row numbers, formula bar, fill handle, Ctrl+D/R, sum bar, resizable remembered column widths.
10. [x] Shortcuts programmable in Settings > Keyboard shortcuts.
11. [x] Tested on a fresh install under Wine at 100 % and 150 %; self-scored 9/10.

Batch 3 (Raf's list, commanded 2026-12-19, "make new version of manager with these features"):
1. [ ] Credit tags print "/" instead of "y" in the card info (e.g. 05y28 -> 05/28).
2. [ ] A Credit line with an empty ID prints with customer 1's details.
3. [ ] אחראי always gets one suit and nothing else (fixed in the panel).
4. [ ] Shortcuts for next week and previous week.
5. [ ] Color-blind setting: stronger colours, safe for red-green colour blindness, plus symbols (not colour alone).
6. [ ] Books opens without lag; the whole UI feels instant.
7. [ ] Dated price changes: a new price starts from a date, so past weeks keep their prices (option to change all weeks).
8. [ ] Lines-per-week setting works below 9 (and without a restart).
9. [ ] A second copy of the app can run with other books (Mayfair), with its own data; the same books can't open twice.
10. [ ] Re-evaluate the bundled .NET runtime vs a smaller exe, and recommend one.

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

- DPI: the app is SystemAware and scales itself. Wrap every literal pixel size in S()/Pad()/Pt()/Sz()/Rc()/RcF() (global
  `using static DryCleanPro.UI.Dpi`). Fonts stay in points; TextRenderer.MeasureText is already in pixels (don't scale it again).
  Forms/pages use AutoScaleMode.None. Theme.Rounded takes a scaled radius. Test with env BESTCLEAN_SCALE=1.5.
- Security: settings `pin_hash` / `card_password_hash` (PBKDF2-SHA256, Core Passwords; falls back to a hand-made PBKDF2 when the
  system has none, e.g. Wine). Clearing `pin_hash` in the db resets the PIN. `auto_lock_minutes` (default 15, 0 = never).
- Shortcuts: settings `key.<id>`; MainForm.ProcessCmdKey dispatches go.* / app.lock, the rest to Page.RunCommand(id).
- Column widths: SheetColumns, settings `colw.<key>` in 100 % pixels; Notes fills what is left. Settings has "Reset column widths".
- Multiplier is gone from the sheet UI but is still in the week Excel/CSV export and the printouts (same as Raf's sheets).
- אחראי panel visibility: setting `resp_panel`; first run shows it only if the screen is at least 1500 logical px wide.
- Wine: printouts rendered to PNG show Hebrew reversed (Wine's gdiplus has no bidi); the screen and real Windows are fine.
- Scroll panels that jump on click: use SteadyScrollPanel (Theme.cs).

## Build and test
- Build: `dotnet build`, tests: `dotnet test` (DryClean.Core logic + xunit).
- `DryCleanPro.exe --render-sample <dir>` renders sample printouts to PNG; `--render-icons <dir>` draws every icon and the logo at real sizes to icons.png. Env `BESTCLEAN_DATA_DIR` picks the data folder,
  `BESTCLEAN_RENDER_DIR` renders print jobs to PNG instead of a printer.
