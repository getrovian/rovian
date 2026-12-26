# Rovian

Rovian is a standalone desktop launcher and library for Roblox experiences, built on the Corestrap codebase (formerly Bloxstrap). It provides a home page, an experience library, discovery, experience details, search, settings and Roblox launching with the Corestrap-derived bootstrapper.

Rovian is a third-party project. It is not affiliated with Roblox Corporation or with the Corestrap/Bloxstrap projects.

## Features

- **Home** - recently played, favorites, most played, recently added, quick launch and a Roblox discovery strip.
- **Library** - saved experiences with name, thumbnail, experience ID, creator, last played time. Add by Roblox link or place ID, remove, mark favorites, add up to 8 tags per experience, keep private notes, filter by tag, minimum visits, rating and players, sort by Top rated or Most played, open a random experience with Surprise me, and export or import a JSON backup on another PC.
- **Discovery** - categories and search results from the public Roblox Explore and Search APIs.
- **Details** - banner, name, creator, description, live stats, your play count and last played time, library tags and notes, Play, favorite and library controls.
- **Keyboard shortcuts** - `Ctrl+F` search, `Ctrl+1`–`4` switch pages, `F5` refresh, `Alt+Left` go back and `F1` for the About window with diagnostics.
- **Caching and Offline Mode** - downloaded thumbnails are kept on disk (10 GB default, 5 to 50 GB) and game details (name, visits, favorites, likes, dislikes, CCU, max players) are saved to `RovianCache.json` and refreshed in the background every minute. Offline Mode stops that background updater and all Roblox/GitHub requests, loading pages from `RovianCache.json` and the saved thumbnail files instead.
- **Settings** - theme, startup, launch behavior, integrations and application preferences. Choose the stable or alpha update channel, change the update check interval, keep Rovian in the system tray with quick Play, reset settings, export/import a settings backup, and view the local log in About. A button opens the advanced settings (mods, fast flags, integrations, shortcuts).
- **Launching** - Rovian starts Roblox through its own bootstrapper, so updates, fast flags, mods and Discord Rich Presence still work.
- **Updates** - Rovian asks `https://api.kovano.lat/version.json` on the stable or alpha channel, falls back to the GitHub releases API if the API is unreachable, shows a What's New window, and downloads and starts updates from GitHub inside the app.

## Requirements

- Windows 10 or newer
- .NET 6 SDK (the project rolls forward to newer SDKs)

## Build

```
dotnet build Bloxstrap/Bloxstrap.csproj
```

The output executable is `Bloxstrap/bin/Debug/net6.0-windows/Rovian.exe`.

On a machine without a Rovian install, first run starts the installer. The installer registers Rovian as the `roblox` and `roblox-player` protocol handler, creates shortcuts and stores settings in `%LOCALAPPDATA%\Rovian`.

## Data files

All files are stored in the Rovian install folder:

- `Settings.json` - user settings
- `State.json` - app state and window positions
- `Library.json` - saved experiences, favorites and play history
- `RovianCache.json` - cached thumbnail file names and experience details (name, visits, favorites, likes, dislikes, CCU, max players) plus saved discovery pages for Offline Mode
- `Thumbnails/` - cached thumbnails and icons (`.rvthumb` files)
- `Logs/` - local log files (never uploaded)

## Architecture

See [ROVIAN.md](ROVIAN.md) for the architecture, the Roblox endpoints used and the design decisions.

## License

MIT, see [LICENSE](LICENSE). Corestrap's code is MIT licensed; Rovian keeps that license and attribution.
