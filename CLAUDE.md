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

Batch 3 (Raf's list, commanded 2026-12-19, "make new version of manager with these features"), all done in the "Batch upgrade 3" commit (v1.3.0):
1. [x] Credit tags print "/" instead of "y" in the card info (Core TagBuilder.CardText: only a y between digits).
2. [x] A Credit line with an empty ID prints with customer 1's details (TagBuilder.CustomerFor, BlankIdCustomer).
3. [x] אחראי always gets one suit and nothing else (ResponsiblePanel: Name / Gets / Price, Gets and Price read-only).
4. [x] Ctrl+PgUp / Ctrl+PgDn = previous / next week (sheet.prevweek / sheet.nextweek, programmable).
5. [x] Colour-blind setting (Settings > Look): blue/orange palette, darker lines, ▲ ▼ ● symbols via Theme.Flag.
6. [x] Books opens fast and page switches are instant (see "Speed" below). Big test book (156 weeks): Books ~190 ms first time, ~50 ms after.
7. [x] Dated price changes (Core Prices.cs PriceBook, table price_changes): past weeks keep their prices; "Every week" option.
8. [x] Lines-per-week works from 1 and applies without a restart (SectionView.MinRows set on DataChanged).
9. [x] Other books (Mayfair): folder button in the rail, each in its own window/process with its own data; a mutex per data folder.
10. [x] .NET: kept self-contained (no install on the shop PC) and moved to .NET 10 LTS (.NET 8 support ended Nov 2026). See Decisions.

Batch 4 (Raf's list, commanded 2026-12-22, "fix dry cleaning, first redefine the objectives"; spec = Raf's file + the coordinator's
fuller prompts, whose "assumption" lines Raf hasn't confirmed), all done in the "Batch upgrade 4" commit (v1.4.0):
1. [x] Tags print with no borders or cut lines, the same in preview, on paper and in a PDF. Tag text unchanged.
2. [x] Import fixes discrepancies from the notes: where a line's typed price is above what its counts add up to and the notes name
   an item (tallis / טלית, tzitzis / ציצית, sweater...), propose the missing count. Review list before saving: customer, note,
   count now, suggested count, price gap. Nothing ticked at the start (button to tick the ones that add up exactly). Ticked ones fill
   the count and drop the typed price (and the week's justified discrepancy). Gaps the notes can't explain are listed, unchanged.
3. [x] Week summary printout (סיכום) all in Hebrew and right-to-left: titles, columns, garment names, totals, dates. No אחראי section,
   the Hebrew name looked up for each customer ID (Raf: "it should retrieve the hebrew name for that id"), only notes written in
   Hebrew. IDs with no Hebrew name on file print the sheet's name and are listed after printing. The אחראי-tag summary in Hebrew too.
4. [x] Customers: a "card didn't go through" section: name, week and amount. Flag from the sheet (right-click a Credit line) or the
   customer list; the sheet warns when a flagged customer comes in again; the flag stays until marked paid; past flags are kept.
5. [x] Tags laid out automatically on A4: biggest tags and font that fit with no text cut off, up to 30 a page; above 30 the fewest
   pages, split evenly (31 -> 16 + 15); every tag in one print run the same size. Fixed grid and labels stay as options.
6. [x] Books history at a glance: income by week (credit vs cash), our cut, paid vs still owed, partners' figures, each with
   percentages and the change from the previous period; clear charts; fast.
7. [x] Resizable sections on every page: drag the edge between sections, sizes remembered after a restart, minimum sizes, a reset
   button (Settings); works on a 1366 px laptop and at 150 %.
8. [x] Colour-blind friendly everywhere (Raf: "the whole ui for everything", a setting or just corrections): the normal look uses
   colour pairs red-green colour-blind people can tell apart, and nothing relies on colour alone (▲ ▼ ● symbols, words, patterns)
   on every page, dialog, chart and printout; the existing setting stays for the stronger version.
9. [x] Tested on a fresh install and the demo books under Wine at 100 %, 1366 px and 150 %; 1.3.0 features rechecked; self-scored 9/10.

Batch 5 (Raf's list, collecting; not commanded yet):
1. [ ] Kiosk mode for self service, full screen, with a nice progress bar so the customer knows how much is left. Steps:
   (a) first page asks card or cash; (b) then the customer's name; if card, find his ID as he types, or have him add his
   card info; (c) he selects his items; (d) instruct him to write his name on a tag and put it in the bag with his clothing;
   (e) wish him a nice day. "Make it work well." Raf's words (2026-12-28): "add a kiosk mode to dry cleaning for self service.
   the first page asks for card or cash, then for name and if card then find his id as he inputs or make him add his card info,
   then have him select items, then instruct him to write his name on a tag and put it in the bag with his clothing, then wish
   him a nice day. Make this all in full screen mode. Make it work well and with nice progress bar so he knows how much is left"


## Decisions and gotchas
- Menus are drawn by the app (UI/Menus.cs PopupMenu), not ToolStrip/ContextMenuStrip: with DpiUnawareGdiScaled, ToolStrip's
  modal menu filter threw "Failed to get thread's DpiAwareness context" and crashed under Wine. Do not reintroduce ToolStrip menus.
- Exe size: the self-contained bundle carried WPF (about 48 MB) that nothing uses. The csproj drops it (WpfOnlyFiles), 75 MB -> 55 MB.
  Trimming/NativeAOT are not supported for WinForms. Framework-dependent single file would be ~13 MB but needs the .NET Desktop Runtime
  installed (and kept updated) on the shop PC. Recommended to Raf in batch 3: stay self-contained. ReadyToRun made it 67 MB for no visible gain.
- .NET 10 (LTS to Nov 2028) since v1.3.0; .NET 8 and 9 support ended Nov 2026. WFO1000 (designer analyzer) is suppressed: no designer is used.
  Microsoft.Data.Sqlite 10 also fixed the SQLitePCLRaw vulnerability warning.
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

- Prices: always price a week with App.GarmentsFor(week) (= App.Prices.At(week.Date)), never App.Garments, or old weeks change.
  garments.price_* is the price in force today (PriceBook.SyncListPrices). price_changes holds dated entries; the first change of an
  item also stores a 2000-01-01 entry with the old price. One entry left = no history (Tidy folds it back into the list price).
- Speed: Db keeps a pooled connection and caches settings (write-through). Db.Version goes up on every write; pages skip rebuilding
  when it hasn't moved (BooksPage). AllWeeks loads everything in 3 queries. Page switches have no fade. After a restore call
  Db.Invalidate(). Env BESTCLEAN_PROFILE=1 writes timings to perf.log in the data folder (Perf.cs).
- Other books: App.RootFolder\Other books\<name>; the exe is started again with `--books <name>`. Program.cs takes a mutex named
  from the data folder's path, so the same books can't open twice (it brings the open window to the front instead).
  New books copy all settings except shop_name, historic_received, we_paid and menu_pinned, plus the price list.
- Colour-blind: setting `colorblind`; Theme colours are static fields set by Theme.ApplyPalette, so a change rebuilds the main window
  (MainForm.Rebuild -> Program's loop, same session, no PIN; it keeps the window's place and reopens Settings).
- ColumnFitter sets FillWeight from what each column needs; DataGridView's Fill overflowed sideways when it had to clamp a column.
- Card flags (batch 4): table card_flags (customer_id, week_number, date, amount, note, paid_on NULL = open). App.CardFlags / App.OpenFlags(id)
  are cached and cleared by App.Reload. DeleteCustomer deletes them; an ID change moves them. UI in UI/CardFlags.cs (FlagsPanel, CardFlagUi).
- Note fixes (batch 4): Core NoteFixes.Find/Apply; WorkbookIO.Import shows NoteFixDialog after the chooser. Nothing is applied unless ticked.
- Tags (batch 4): setting tag_layout = auto (default; old "sheet" means auto) | grid | label. TagPrinter.PlanAuto picks the biggest common
  font for all tags of a run; TagPages.Split(n, 30) splits evenly. No borders anywhere. `--render-sample` also renders a 31-tag run.
- Hebrew summary (batch 4): Reports.WeekSummary is RTL (columns reversed by Rtl()); names via Customer.NameHe by ID, missing IDs toasted
  after the preview; only notes where Hebrew.IsMostlyHebrew. The אחראי-tag summary lines are Hebrew (TagBuilder.SummaryLines).
- Colours (batch 4): status colours are validated for red-green colour blindness (normal Success 0,105,158 / Warning 176,113,0 /
  Danger 155,29,90; stronger 0,76,153 / 138,90,0 / 139,22,80). Theme.Flag always adds ▲ ▼ ●. Chart series Theme.SeriesCredit/Cash/Cut.
  Don't use ✓ in text (Segoe UI may not have it; Wine shows a box): use Icons "check" or words.
- Resizable sections (batch 4): UI/Edge.cs (a Splitter) via Edge.Attach(panel, key, default, min, otherMin); setting split.<key> in 100 % px.
  It keeps the wanted size and re-clamps on every parent resize. Double-click is detected by timing (Splitter eats DoubleClick).
- Books History (UI/HistoryView.cs) is one owner-drawn control; BooksPage's Segmented switch, settings books_view / books_range.

## Build and test
- Build: `dotnet build`, tests: `dotnet test` (DryClean.Core logic + xunit).
- `DryCleanPro.exe --render-sample <dir>` renders sample printouts to PNG; `--render-icons <dir>` draws every icon and the logo at real sizes to icons.png. Env `BESTCLEAN_DATA_DIR` picks the data folder,
  `BESTCLEAN_RENDER_DIR` renders print jobs to PNG instead of a printer.
