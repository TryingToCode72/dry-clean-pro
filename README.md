# Best Clean Manager

A Windows program for the weekly dry cleaning sheet. It covers typing in the week's orders, printing the tags, printing the week summary and keeping the books. It follows the Best Clean Main workbook and `v3.py`.

## Download

Every push to `main` builds the program on GitHub. Open the **Actions** tab, pick the latest run and download **BestCleanManager-exe**. Push a tag such as `v1.3.0` and the exe is also attached to a Release.

It is one file, `DryCleanPro.exe`, so nothing needs installing. The first time you run it, Windows SmartScreen may say "Windows protected your PC". Click **More info**, then **Run anyway**.

## What it does

- **PIN.** The app opens with a PIN screen (chosen the first time you run it). It locks again after some minutes without use (Settings > Security, default 15) or with Ctrl+9.
- **Weekly sheet (Ctrl+1).** Works like Excel: column letters and row numbers, a formula bar, a fill handle, Ctrl+D / Ctrl+R fill, Average / Count / Sum of the selection, and columns you can widen by dragging. It has a Credit section and a Cash section with Suits, Jackets, Shirts, Pants, Ties and the extras.
  - Enter moves down and Tab moves right. Delete clears a cell, and Ctrl+V pastes a block copied from Excel.
  - Typing a name on a Credit line finds the customer and fills in the ID. Typing an ID fills in the name.
  - Price is calculated from the counts. You can type over it, and a typed price is shaded orange.
  - The אחראי line sits in its own panel beside the sheet, with a notes box. The toolbar button shows or hides it. The אחראי always gets one suit.
  - Ctrl+PgUp / Ctrl+PgDn go to the previous / next week.
  - Settings > Weekly sheet sets how many empty lines a week shows (any number from 1). It applies straight away.
  - Everything saves as you type. Ctrl+Z / Ctrl+Y undo and redo.
- **Tags.** "Check and print tags" first runs the same checks `v3.py` does. Credit tags with card info (Info 1-3) ask for the card info password first.
  A "y" between numbers in the card info prints as "/" (05y28 prints as 05/28). A Credit line with an empty ID prints with customer 1's details.
- **Week summary.** Prints the week like the sheet, with the totals box.
- **Customers (Ctrl+2).** The Personal Info list, where the ID is the line number, as in `Personal Info Main.csv`. Card info (Info 1-3) is hidden until the card info password is typed.
- **Books (Ctrl+3).** Every week's totals and the settlement periods, plus the Historic block.
- **Import / export.** One Excel workbook in the Best Clean Main layout. Both ask what to include: which weeks, which Totals sheets, the price list, the customers and (export only) the card info.
- **Price list (Ctrl+4).** A spreadsheet of items, Hebrew tag words and prices. Saves as you type.
  A new price asks from which date it starts. Weeks before that date keep the old price, so past books never change.
  Turn on "Every week, old ones too" only to fix a price that was wrong all along. The "Price changes" column shows the history; double-click it to take a change back.
- **Settings (Ctrl+5).** Shop name, cut %, colours (a colour-blind friendly mode: blue and orange instead of green and red, plus ▲ ▼ ● symbols), PIN and card info password, keyboard shortcuts (all can be changed), tags, printers and backups.
- **Other books.** The folder button at the bottom of the menu opens another set of books (for example Mayfair) in its own window, with its own weeks, customers and totals. Both windows can be open at once. New books start with the same PIN, card password, settings and price list. The same books can't be opened twice.

## Forgot the PIN?

On the PIN screen, "Forgot your PIN?" lets you choose a new one after typing the card info password. If no card info password was ever set, close the app, open `bestclean.db` with any SQLite tool and clear the `pin_hash` value in the `settings` table; the app then asks for a new PIN.

## Where the data is

Everything is kept in one file: `%LOCALAPPDATA%\BestCleanManager\bestclean.db`. Other books are in `%LOCALAPPDATA%\BestCleanManager\Other books\<name>\bestclean.db`. Settings has Back up / Restore / Open data folder buttons.

## Building it yourself

You need the .NET 10 SDK on Windows.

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
