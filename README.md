# ZipLaunch

Transparent desktop launcher for `.zip` archives on Linux (and Windows).

When you double-click a `.zip` file:
- If the archive contains **a single real file** (ignoring directory entries and OS metadata such as `__MACOSX/`, `.DS_Store`, `Thumbs.db`, `desktop.ini`), ZipLaunch extracts it into a temporary directory preserving its original file name and opens it with that file's default application (e.g., `Super Mario Bros.zip` -> `Super Mario Bros.nes` -> your default NES emulator).
- If the archive is **empty**, contains **multiple files**, contains a **nested `.zip`**, or cannot be extracted directly (e.g., password-protected), ZipLaunch delegates it to your fallback archive manager (such as File Roller, Ark, Engrampa, or Explorer on Windows).

## Building (NativeAOT)

Linux (`linux-x64`):
```bash
dotnet publish src/ZipLaunch/ZipLaunch.csproj -c Release -r linux-x64
```

Windows (`win-x64`):
```bash
dotnet publish src/ZipLaunch/ZipLaunch.csproj -c Release -r win-x64
```

## Installation & Usage

Install as the default `.zip` handler (automatically remembers your previous archive manager as fallback and copies the standalone binary to `~/.local/bin/ziplaunch` on Linux):

```bash
./src/ZipLaunch/bin/Release/net10.0/linux-x64/publish/ziplaunch --install
```

Other commands:
```bash
ziplaunch <archive.zip> [archive2.zip ...]
ziplaunch --status
ziplaunch --set-fallback org.gnome.FileRoller.desktop
ziplaunch --clean
ziplaunch --uninstall
```

## Configuration

Stored at `~/.config/ziplaunch/config.json` on Linux (or `%APPDATA%\ZipLaunch\config.json` on Windows):

```json
{
  "fallbackHandler": "org.gnome.FileRoller.desktop",
  "tempDirectory": null,
  "tempRetentionHours": 24
}
```
