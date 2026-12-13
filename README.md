# Best Clean Manager

A Windows program for the weekly dry cleaning sheet. It covers typing in the week's orders, printing the tags, printing the week summary and keeping the books. It follows the Best Clean Main workbook and `v3.py`.

## Download

Every push to `main` builds the program on GitHub. Open the **Actions** tab, pick the latest run and download **BestCleanManager-exe**. Push a tag such as `v1.0.0` and the exe is also attached to a Release.

It is one file, `DryCleanPro.exe`, so nothing needs installing. The first time you run it, Windows SmartScreen may say "Windows protected your PC". Click **More info**, then **Run anyway**.

## What it does

- **Weekly sheet (F2).** Works like the Excel sheet. It has a Credit section, a Cash section and the אחראי line, with Suits, Jackets, Shirts, Pants, Ties and the extras (tallit, tzitzit, sweater, beck/coat, vest).
  - Enter moves down and Tab moves right. Delete clears a cell, and Ctrl+V pastes a block copied from Excel.
  - Typing a credit ID fills in the name from the customer list. The "On file" column shows whose ID it is.
  - Price is calculated from the counts. You can type over it, and a typed price is shaded orange.
  - The sheet shows Totals, Multiplier and Discrepancy, then justified discrepancy, sum, Total and Our cut (22%), like the sheet.
  - The אחראי line is not counted in the totals, the same as the sheets. You can change this in Settings.
  - Everything saves as you type.
- **Tags.** "Check & print tags" first runs the same checks `v3.py` does: missing IDs, an ID that doesn't match the name, no pieces, and a price typed by hand. It then prints one tag per order on an A4 sheet to cut out, or on label paper. "Save tags as text file" writes exactly what `v3.py` writes.
- **Week summary.** Prints the week like the sheet, with the totals box.
- **Customers (F3).** Holds the Personal Info list, where the ID is the line number, as in `Personal Info Main.csv`. You can import that CSV directly. The three info fields are hidden unless you tick "Show / edit info fields".
- **Books (F5).** Shows every week's totals and the settlement periods (like the "Totals 1-4" sheets) with what Best Clean paid, plus the Historic block (received, we paid, profit, gain, total gain). "Import from Excel / CSV" reads your existing Best Clean Main workbook. "Export all to Excel" writes it back out in the same layout, with formulas.
- **Price list / Settings.** Set prices and Hebrew tag names, the cut %, tag layout, printers and backups.

## Where the data is

Everything is kept in one file: `%LOCALAPPDATA%\BestCleanManager\bestclean.db`. Settings has Back up / Restore / Open data folder buttons.

## Building it yourself

You need the .NET 8 SDK on Windows.

```
dotnet test tests/DryClean.Tests
dotnet publish src/DryCleanPro/DryCleanPro.csproj -c Release -o publish
```

Running `DryCleanPro.exe --render-sample <folder>` draws sample tags, a week summary and a period statement to PNG files without a printer. The GitHub build does this and uploads them as **sample-printouts**.

## Layout

- `src/DryClean.Core`: sheet calculations, tags, database, and Excel/CSV import and export. It has no Windows dependency and is unit tested.
- `src/DryCleanPro`: the Windows Forms program and printing.
- `tests/DryClean.Tests`: tests against a sample week in the CSV format. They check that the tag text matches `v3.py` byte for byte.

## Previewing on Linux

`linux-preview/` has two ways to see the program on a Linux computer:

- **`preview.html`** opens in any browser and needs no install or disk space. It copies the weekly sheet, the totals, the tag sheet and the week summary, using sample data. Everything else is shown in outline only.
- **`preview-on-linux.sh`** runs the real exe with Wine. Put `BestCleanManager.exe` next to the script and run `bash preview-on-linux.sh`. It uses Mint's own 64-bit Wine package and needs about 1.7 GB. Remove it with `bash preview-on-linux.sh --remove`.
  - Under Wine the sidebar icons are hidden.
  - Windows' Segoe UI font is replaced with Liberation Sans.
  - Wine doesn't lay out Hebrew right-to-left on printouts, so check printed tags on Windows itself (or look at the build's sample-printouts).
