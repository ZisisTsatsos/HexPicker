# HexPicker

A tiny Windows tray eyedropper. Press **Ctrl+Alt+C** (or click the tray icon), click any pixel on screen, and its hex color code (e.g. `#EEDFCD`) is copied to your clipboard.

- Idle in the tray, no background polling, minimal memory
- No networking code at all
- Right-click the tray icon for the last 5 colors (kept in RAM only, never saved)
- Optional "Start with Windows"
- Esc or right-click cancels a pick

## Build

No installs needed — it uses the C# compiler built into Windows.

1. Download this repository (Code → Download ZIP) and extract it.
2. Double-click `build.bat`.
3. Run `HexPicker.exe`. It appears in the taskbar's hidden icons.

Move the exe to a permanent folder before enabling "Start with Windows".

## Optional: block network access completely

Run in an admin Command Prompt (adjust the path):

    netsh advfirewall firewall add rule name="Block HexPicker" dir=out action=block program="C:\path\HexPicker.exe"
