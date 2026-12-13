#!/usr/bin/env bash
# Runs Best Clean Manager (the Windows exe) on Linux Mint / Ubuntu with Wine, to preview it.
#
#   1. Put BestCleanManager.exe in the same folder as this script.
#   2. Run:  bash preview-on-linux.sh
#
# Kept small on purpose: it uses Mint's own Wine package (64-bit only, no extras) and no extra fonts.
# Takes about 1.7 GB in total. It checks you have room first.
# The first run asks for your password once to install Wine. After that it just opens the program, and the
# Mint menu has a "Best Clean (Windows preview)" entry.
#
# To remove everything again:  bash preview-on-linux.sh --remove
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
HOME_DIR="$HOME/.local/share/bestclean-preview"
export WINEPREFIX="$HOME_DIR/wine"
export WINEARCH=win64
export WINEDEBUG=-all
export WINEDLLOVERRIDES="mscoree,mshtml="   # don't download Wine Mono / Gecko (not needed, saves ~200 MB)
APP="$WINEPREFIX/drive_c/BestClean/BestCleanManager.exe"
NEED_MB=2500   # ~1.7 GB used, plus room to spare

say() { printf '\n\033[1;34m== %s\033[0m\n' "$*"; }
free_mb() { df -Pm "$1" | awk 'NR==2{print $4}'; }

if [ "${1:-}" = "--remove" ]; then
    say "Removing the preview and its data"
    wineserver -k 2>/dev/null || true
    rm -rf "$HOME_DIR" "$HOME/.local/share/applications/bestclean-preview.desktop"
    echo "Removed. To remove Wine itself too:  sudo apt-get remove --autoremove wine64"
    exit 0
fi

# ---------------------------------------------------------------- 1. Wine (Mint's own package)
if ! command -v wine >/dev/null && ! command -v wine64 >/dev/null; then
    have=$(free_mb /)
    if [ "$have" -lt "$NEED_MB" ]; then
        echo "Not enough free space: you have ${have} MB, this needs about ${NEED_MB} MB."
        echo "Use preview.html in your browser instead. It needs no space."
        exit 1
    fi
    say "Installing Wine (you'll be asked for your password)"
    sudo apt-get update
    sudo apt-get install -y --no-install-recommends wine64
    sudo apt-get clean   # delete the downloaded package files to give the space back
fi
WINE_BIN="$(command -v wine || command -v wine64)"
ver="$("$WINE_BIN" --version 2>/dev/null | sed -E 's/^wine-([0-9]+).*/\1/')"
echo "Using $("$WINE_BIN" --version)"
if [ "${ver:-0}" -lt 8 ]; then
    echo "This Wine is too old for the program (needs version 8 or newer; Mint 22 has it)."
    echo "Use preview.html in your browser instead."
    exit 1
fi

# ---------------------------------------------------------------- 2. A Windows 10 setup (first run only)
if [ ! -f "$HOME_DIR/.setup-done" ]; then
    have=$(free_mb "$HOME")
    if [ "$have" -lt 1200 ]; then
        echo "Not enough free space in your home folder (${have} MB). Use preview.html instead."
        exit 1
    fi
    say "Setting up a Windows 10 environment (first run only, about a minute)"
    mkdir -p "$HOME_DIR"
    "$WINE_BIN" wineboot -i >/dev/null 2>&1 || true
    "$WINE_BIN" reg add "HKCU\\Software\\Wine" /v Version /d win10 /f >/dev/null 2>&1
    # The program is designed for Segoe UI (Windows' own font). Use the closest font Mint already has.
    for f in "Segoe UI" "Segoe UI Semibold" "Arial" "Tahoma"; do
        "$WINE_BIN" reg add "HKCU\\Software\\Wine\\Fonts\\Replacements" /v "$f" /d "Liberation Sans" /f >/dev/null 2>&1
    done
    # smooth text, like Windows ClearType
    "$WINE_BIN" reg add "HKCU\\Control Panel\\Desktop" /v FontSmoothing /d 2 /f >/dev/null 2>&1
    "$WINE_BIN" reg add "HKCU\\Control Panel\\Desktop" /v FontSmoothingType /t REG_DWORD /d 2 /f >/dev/null 2>&1
    "$WINE_BIN" reg add "HKCU\\Control Panel\\Desktop" /v FontSmoothingOrientation /t REG_DWORD /d 1 /f >/dev/null 2>&1
    wineserver -w 2>/dev/null || true
    touch "$HOME_DIR/.setup-done"
fi

# ---------------------------------------------------------------- 3. Copy in the newest exe
if [ -f "$HERE/BestCleanManager.exe" ]; then
    mkdir -p "$(dirname "$APP")"
    # copied off the USB stick: USB drives are often mounted so programs can't run from them
    if [ ! -f "$APP" ] || ! cmp -s "$HERE/BestCleanManager.exe" "$APP"; then
        say "Copying BestCleanManager.exe"
        cp "$HERE/BestCleanManager.exe" "$APP"
    fi
elif [ ! -f "$APP" ]; then
    echo "Put BestCleanManager.exe in $HERE (next to this script) and run it again."
    exit 1
fi

# ---------------------------------------------------------------- 4. Menu entry (first run)
LAUNCHER="$HOME_DIR/open.sh"
if [ ! -f "$LAUNCHER" ]; then
    cat > "$LAUNCHER" <<EOF
#!/usr/bin/env bash
export WINEPREFIX="$WINEPREFIX" WINEARCH=win64 WINEDEBUG=-all WINEDLLOVERRIDES="mscoree,mshtml="
exec "$WINE_BIN" "$APP"
EOF
    chmod +x "$LAUNCHER"
    mkdir -p "$HOME/.local/share/applications"
    cat > "$HOME/.local/share/applications/bestclean-preview.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Best Clean (Windows preview)
Comment=Runs the Windows Best Clean Manager with Wine
Exec=$LAUNCHER
Icon=wine
Terminal=false
Categories=Office;
EOF
fi

say "Opening Best Clean Manager"
exec "$WINE_BIN" "$APP"
