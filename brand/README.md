# Best Clean mark

The app icon (`src/DryCleanPro/app.ico`) and the sidebar logo (`UI/Brand.cs`) are the same drawing:
a white hanger on the teal gradient tile, with a sparkle for "fresh".

- `mark.py` writes `mark.svg` (64 px and up), `mark-medium.svg` (40-48 px, no dot) and `mark-small.svg` (32 px, bolder, no sparkle).
- `tiny.py` writes `tiny16/20/24.svg`, drawn on the pixel grid so the smallest icons stay sharp.
- `node render.js "$PWD"` renders them with Chromium into `out/`, then `python3 ico.py ../src/DryCleanPro/app.ico` packs the .ico
  (32-bit BMP frames for 16-128 px, PNG for 256 px). Delete `out/` afterwards.
- If you change the shape, change `Brand.cs` too (same 256-unit coordinates).
