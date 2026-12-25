# Rovian architecture

## Foundation

Rovian uses the Corestrap source tree as its technical foundation. The existing
project structure, the WPF UI library fork (`wpfui/`), the Roblox bootstrapper
and download pipeline, the protocol handling, the fast flag manager, the mod
preset system, Discord Rich Presence and the settings persistence are reused.

The C# namespace `Bloxstrap` is kept on purpose. Renaming it would touch every
file without changing behaviour. Only user-visible branding, the assembly name
(`Rovian.exe`), the uninstall registry key and the web/telemetry helpers are
changed.

## Code layout

| Area | Location |
| --- | --- |
| App entry, static services | `Bloxstrap/App.xaml.cs` |
| Library data model | `Bloxstrap/Models/Persistable/LibraryEntry.cs`, `LibraryState.cs` |
| Roblox API models | `Bloxstrap/Models/APIs/Roblox/DiscoveryModels.cs` |
| Library persistence | `Bloxstrap/Services/LibraryService.cs` |
| Roblox web API access | `Bloxstrap/Services/RobloxApi.cs` |
| Discovery providers | `Bloxstrap/Services/DiscoveryService.cs` |
| Experience launch | `Bloxstrap/Services/ExperienceLauncher.cs` |
| Windows startup entry | `Bloxstrap/Services/StartupService.cs` |
| Image download cache | `Bloxstrap/UI/Utility/ImageLoader.cs` |
| Card / details view model | `Bloxstrap/UI/ViewModels/Rovian/ExperienceViewModel.cs` |
| Settings view model | `Bloxstrap/UI/ViewModels/Rovian/SettingsViewModel.cs` |
| Launcher window | `Bloxstrap/UI/Elements/Rovian/MainWindow.xaml(.cs)` |
| Pages | `Bloxstrap/UI/Elements/Rovian/Pages/*` |
| Add experience dialog | `Bloxstrap/UI/Elements/Rovian/AddExperienceDialog.xaml(.cs)` |
| Design system | `Bloxstrap/UI/Style/Rovian.xaml` |

The existing Corestrap settings window (`UI/Elements/Settings/MainWindow`) is
kept and opened from the Rovian settings page as "Advanced settings". It is
started on its own only when needed and no longer shuts down the app when it is
opened inside the Rovian window.

## Data and persistence

- `Library.json` holds `LibraryState.Entries`. Each `LibraryEntry` stores the
  universe ID, place ID, name, creator, description, icon and thumbnail URLs,
  genre, vote counts, added time, last played time, play count, favorite flag and
  up to 8 user tags. Tags are edited on the details page and can filter the library.
- `LibraryService` is the only writer. It loads lazily (after `Paths.Initialize`),
  saves after every change and raises `Changed`. Pages listen to `Changed` and
  reload, so Home and Library stay in sync.
- Playing an experience calls `RecordPlay`, which adds the experience to the
  library if needed, updates its metadata and sets `LastPlayedAt`.
-   `Settings.json` gains Rovian options: `StartWithWindows`, `ShowLaunchProgress`,
  `LowEndMode`, `AutoDetectPerformance`, `EnableThumbnailDiskCache`,
  `ThumbnailCacheSizeGb` (5 to 50, default 10), `ThumbnailCacheFolder` (empty
  means `Thumbnails` inside the install folder), `OfflineMode` (default off) and
  `MetadataRefreshMinutes` (1 to 15, default 1), `StartPage` (home, library or
  discovery, used when the launcher opens, including `last` for the last opened
  page), `AlwaysOnTop`, `ShowHomeDiscovery` (Home trending row), `ShowHomeRecent`,
  `ShowHomeFavorites` and `ShowHomeAdded` (Home rows), `ConfirmRemoveFromLibrary`,
  `DisableAnimations` (reduce motion), `RememberWindowSize`,
  `WPFSoftwareRender` (software rendering, applied on the next start),
  `LibrarySort` (added, played, name or rating), `UseLauncherPresence`, `HomeRowCount`
  (5 to 15 cards per Home row, default 10), `ShowToasts` (pop-up messages),
  `AutoCheckLauncherUpdates` (check for a newer Rovian version when the launcher
  opens and show a message), `UpdateChannel` (stable or alpha),
  `UpdateCheckIntervalMinutes` (5 to 1440, default 60), `MinimizeToTray` (tray
  icon and minimize to tray, default off) and `LastUpdateCheckUtc` in `State.json`.
  The Settings page has an Updates section with the current version, a Check now
  button, What's New, update channel, update interval, in-app update download,
  a link to the releases page and the update check toggles. It also has settings
  backup (export/import/reset) and a local log viewer in About. Low-end mode
  adds 6 cards per batch instead of 18, lowers the image cache to 8 MB / 16
  images, limits image downloads to 2 at a time, decodes images at a smaller
  size and turns off page transitions. `DeviceProfile` detects RAM, CPU threads
  and the primary screen resolution; `AutoDetectPerformance` turns low-end mode
  on by itself on devices with 4 GB RAM or less or 2 CPU threads or less. The
  screen resolution picks the image decode size and keeps the window inside the
  screen. The settings page also has a button to clear the in-memory image
  cache. Settings save to `Settings.json` in the install folder automatically
  about 0.6 seconds after the last change, and again when the main window
  closes. The Save button saves at once.
- `GameMetadataService` owns `RovianCache.json` in the install folder. Each
  entry stores universe ID, place ID, name, creator, description, genre, visits,
  favorites, likes, dislikes, CCU (playing), max players, icon/thumbnail URLs,
  the matching `.rvthumb` file names and an update time, plus cached discovery
  sorts, category pages and search pages for Offline Mode. While the launcher
  window is open a background loop refreshes the cached details and votes from
  Roblox (every 1 minute by default, up to 200 experiences per pass, oldest
  update first). `OfflineMode` in Settings cancels that loop and makes
  `RobloxApi`, `ImageLoader` and `DiscoveryService` read from the cache file and
  the thumbnail folder instead of the network; pages only show what was saved
  before and load from disk. The Settings page has the Offline Mode toggle, the
  refresh interval slider and the cache status/path.
- `ThumbnailDiskCache` keeps downloaded thumbnail and icon files in a folder on
  disk as `.rvthumb` files. The folder defaults to `Thumbnails` inside the
  install folder. The settings page has a toggle, a 5 to 50 GB size slider
  (10 GB default), a usage bar, a folder picker and a clear button. When the
  folder is over the limit, the least recently used files are deleted first.
  Only `.rvthumb` files are counted or deleted, so choosing an existing folder
  never touches other files.
- `ImageLoader` checks the memory cache, then the disk cache, then the network.
  Downloaded images are saved to the disk cache. In Offline Mode it only reads
  saved files and never downloads. `RobloxApi` remembers thumbnail and icon URLs
  for the run, and `DiscoveryService` caches sorts, category content and search
  pages with a 15 minute (content) or 10 minute (search) time to live, and saves
  them to `RovianCache.json` for Offline Mode.
- Discord Rich Presence uses `DiscordAppId` from `Settings.json` (Settings page,
  Integrations). The application ID comes from a Discord application and defines
  the name and icons shown in Discord. With an empty ID, Rich Presence stays off.
  While the launcher window is open, `RovianLauncherRichPresence` shows Rovian
  and the current page in Discord. When Roblox Player is running, the launcher
  clears its own presence and the watcher process shows the game presence.

## Roblox integration

### Launching

Rovian does not download or install single experiences. It launches the Roblox
client with the standard deep link:

```
roblox://experiences/start?placeId=<placeId>
```

`ExperienceLauncher.Launch` starts a new Rovian process with
`-player "roblox://experiences/start?placeId=<id>"` (plus `-quiet` when the user
turns off the launch progress window). That process runs the existing
Corestrap bootstrapper, which checks for Roblox updates, applies mods and fast
flags, registers the protocol handlers and passes the launch URI to
`RobloxPlayerBeta.exe`. If starting the process fails, Rovian falls back to the
system protocol handler. Invalid IDs and failures are reported with a snackbar.

Because a separate process runs the bootstrapper, the launcher window stays
open, and the Corestrap single-instance and cancellation logic keeps working.

### Roblox endpoints

These public endpoints were tested against the live service while building
Rovian:

| Purpose | Endpoint |
| --- | --- |
| Place ID to universe ID | `https://apis.roblox.com/universes/v1/places/{placeId}/universe` |
| Game details | `https://games.roblox.com/v1/games?universeIds=...` |
| Likes and dislikes | `https://games.roblox.com/v1/games/votes?universeIds=...` |
| Wide thumbnails | `https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds=...&size=768x432&format=Jpeg&isCircular=false&countPerUniverse=1` |
| Icons | `https://thumbnails.roblox.com/v1/games/icons?universeIds=...&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false` |
| Explore categories | `https://apis.roblox.com/explore-api/v1/get-sorts?sessionId=...` |
| Category content | `https://apis.roblox.com/explore-api/v1/get-sort-content?sessionId=...&sortId=...&device=computer` |
| Search | `https://apis.roblox.com/search-api/omni-search?searchQuery=...&pageToken=...&sessionId=...&pageType=all` |

`RobloxApi` checks the HTTP status, treats missing or invalid JSON as empty
data and never throws into the UI. Image URLs are validated to be absolute
http(s) URLs before download, and downloaded content must be an image under
8 MB. Images are decoded off the UI thread and cached in memory.

### Discovery provider abstraction

`IDiscoveryProvider` defines the contract used by the UI. The shipped
implementation, `RobloxDiscoveryProvider`, uses the Explore and Search APIs.
`DiscoveryService` caches category and content results for the session. To use
a different source later, implement `IDiscoveryProvider` and pass it to
`new DiscoveryService(...)` in `App.xaml.cs`; no page code needs to change.

If Roblox discovery is unavailable, the pages show an error card with a retry
button. No discovery data is fabricated.

## Interface

- `MainWindow` hosts a custom title bar, a fixed sidebar (Home, Library,
  Discovery, Settings), a page title, a global search box and a snackbar.
- Pages implement `IRefreshablePage` and reload when shown.
- `ExperienceViewModel` is shared by all pages and cards. The card template
  (`RovianExperienceCardTemplate` in `UI/Style/Rovian.xaml`) provides details,
  play, add/remove, favorite and last played display. It uses the same palette
  and control resources as the rest of the app.
- The details page shows data already in memory, then refreshes live details
  from Roblox in the background.
- Settings changes take effect immediately where safe (theme). Saving writes
  `Settings.json`, `State.json` and updates the Windows startup registry entry.
- `AddExperienceDialog` accepts a numeric place ID, a `roblox.com/games/...`
  link, a games/start link or a `roblox://` URI, resolves it on Roblox and saves
  it to the library.

## Safety and performance notes

- `RobloxApi` only sends requests to `games.roblox.com`, `thumbnails.roblox.com`
  and `apis.roblox.com` over HTTPS. Image URLs must be HTTPS and come from a
  Roblox image host (`rbxcdn.com`, `roblox.com`, `robloxcdn.com`). Plain HTTP
  image URLs are rejected.
- `AddExperienceDialog.ParsePlaceId` accepts a numeric place ID, a link on
  `roblox.com` or a subdomain (path `/games/<id>` or `placeId=` query), or a
  `roblox://` link. Other hosts and schemes are rejected.
- Self-updates only download from HTTPS GitHub hosts
  (`Utilities.IsTrustedGitHubDownloadUrl`). The asset name must be a plain `.exe`
  file name. The downloaded file must match the release asset size and, when
  GitHub publishes it, its SHA-256 digest. Roblox package downloads already
  check their MD5 hash in the bootstrapper.
- Home, Library and Discovery skip rebuilding their lists when the data did not
  change (`LibraryService.Version`), so switching tabs keeps the scroll position
  and does less work.

## Privacy and removed Corestrap services

- `App.SendStat` and `App.SendLog` are no-ops. Rovian does not upload usage data
  or logs.
- The Corestrap newsfeed and hosted web service URLs are no longer used by the
  launcher. Links point to the Rovian repository (`getrovian/rovian`).
- The Rovian website lives in the `documentation/` folder and is served by
  GitHub Pages at `https://getrovian.github.io/rovian/`. The URL is set in
  `StaticContent.WebsiteBase` in `Bloxstrap/StaticContent.cs`; all help, privacy
  policy and download links read from it.
- Launcher update checks request `https://api.kovano.lat/version.json` first
  (`StaticContent.VersionApiURL`) with an 8-second cap. If that API is unreachable,
  times out or returns no usable release data, `App.GetLatestRelease` falls back to
  the GitHub releases API for `getrovian/rovian`. Update downloads are only accepted from trusted
  GitHub hosts. The API site also serves `releases.json`, `downloads.json`,
  `repository.json`, `index.json`, `news.json`, `status.json` and
  `announcements.json`.
  Its source is in the gitignored `api-website/` folder, deployed separately to
  `https://api.kovano.lat`; that page links to and checks the main website.
  Offline Mode skips the update check.

## Known limitations

- Roblox does not allow third parties to install or own individual experiences
  locally. Rovian only stores references and asks the installed Roblox client
  to join them. Signing in is still done by Roblox.
- The actual join into a running game could not be exercised in the test
  environment, because another Roblox session was active on the test machine.
  The launch URI format, argument parsing, failure handling and bootstrapper
  reuse are tested; the live join should be checked once by clicking Play.
- Rovian's library and discovery do not use the signed-in Roblox account, so
  per-user data (owned items, recommendations, cloud favorites) is not shown.
- The Corestrap installer strings and translations were rebranded by text
  replacement; a few advanced settings descriptions still refer to "Roblox"
  features exactly as before.
