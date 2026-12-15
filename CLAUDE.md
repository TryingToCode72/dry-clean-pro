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

1. [ ] Remove "Our cut" from each weekly sheet/tab. Only partners see it, in the back-end summary (Books), not workers.
2. [ ] Better UI graphics.
3. [ ] Import and export for all the documents, reading and writing a multi-sheet Excel workbook.
4. [ ] Better print UI.
5. [ ] Ctrl+Z (undo), Ctrl+Y (redo) and other history features.
6. [ ] Weekly sheet window almost full screen, with pop-out menus.
7. [ ] Print a summary with each tag (label) print.
8. [ ] Keep improving UI and function until it is very good.

Found in testing (2026-12-13), fix in the next batch:
- Customer finder (F4) window is unstyled (plain list and search box).
- Customers page has no empty-state message; footer says "1 customers".

## Build and test
- Build: `dotnet build`, tests: `dotnet test` (DryClean.Core logic + xunit).
- `DryCleanPro.exe --render-sample <dir>` renders sample printouts to PNG. Env `BESTCLEAN_DATA_DIR` picks the data folder,
  `BESTCLEAN_RENDER_DIR` renders print jobs to PNG instead of a printer.
