# Gorgon Nexus

<img src="docs/icon.png" width="96" align="right" alt="Gorgon Nexus gorgon eye icon" />

Gorgon Nexus is a Windows companion app for Project Gorgon. It keeps a local copy of the live game data catalogue, reads character exports from the game's `Reports` folder, and provides focused tools for Work Orders and vendor selling routes.

The app is built with C# and WPF on .NET 10, uses a dark interface, runs in the system tray, and can update both game data and itself from GitHub Releases.

## Download and install

1. Open the [latest release](https://github.com/RobertSkalko/GorgonNexus/releases/latest).
2. Download `GorgonNexusSetup-{version}.exe` and run it. It installs Gorgon Nexus for your Windows user, adds a Start Menu shortcut and an optional desktop shortcut, installs the .NET 10 Desktop Runtime when it is missing, and receives small updates automatically.
3. Start **Gorgon Nexus** from the Start Menu.

Prefer no installation? Download the portable `GorgonNexus.exe` or `GorgonNexus-{version}-win-x64.zip` instead. The portable build is self-contained, runs from any folder, and does not need a separate .NET Desktop Runtime, but each update downloads the full executable. `GorgonNexus-framework.exe` is the small framework-dependent build used by the installer and in-app updates. `SHA256SUMS.txt` lists checksums for verifying downloads; see [Updates](#updates).

## Screenshots

<p>
  <img src="docs/screenshots/overview.png" width="49%" alt="Overview" />
  <img src="docs/screenshots/work-orders.png" width="49%" alt="Work Orders" />
</p>
<p>
  <img src="docs/screenshots/vendor-routes.png" width="49%" alt="Vendor Routes" />
  <img src="docs/screenshots/settings.png" width="49%" alt="Settings" />
</p>

## Features

### Base app

- Downloads and caches the current Project Gorgon CDN data set on first launch.
- Checks for game data updates automatically at startup and every five minutes.
- Reads character and storage exports from the Project Gorgon `Reports` folder.
- Refreshes automatically when report files change, with manual refresh buttons as an override.
- Automatically uses the newest export for each character.
- Stores settings, game data, work-order history, and staged updates under `%LOCALAPPDATA%\GorgonNexus`.
- Minimizes to the system tray when the window is closed, by default.
- Starts maximized by default; starting maximized and starting hidden in the tray can both be changed in Settings.
- Shows alerts only inside the app through a highlighted notification button and notification panel.
- Supports optional automatic update checks on launch, periodic rechecks while open, and a manual "Check app update" action.
- Verifies downloaded app updates against the release's SHA-256 checksum before installing.
- Shows a What's New window after an app update, with release notes for the new version.
- Shows the app version and game data version in the status bar, and lets you reopen the release notes from Settings.
- Uses a dark theme designed for low eye strain while keeping status colors readable.

### Work Orders

- Browse all 1,300+ work orders from the current game data.
- Select optional work orders to track.
- Always track the Hellfreeze work orders (`quest_50750` through `quest_50754`).
- Only consider work orders within each character's Industry level.
- Match active and completed work orders from exports using both quest keys and exported internal names.
- Estimate work-order cooldowns from the export timestamp that first shows an order as completed, using the CDN reuse period, typically 30 days.
- Show required items, quantities, boards, rewards, XP, skill, and Industry requirements in one table.
- Show which characters currently have all eligible tracked work orders available.
- Highlight the in-app notification button when a character has every eligible tracked work order ready.
- Keep a notification panel with the latest alerts, available from the button in the header.

### Vendor Routes

- Select the item categories you want to sell: Books, Equipment, Jewelry, Potions, Skins, and Skulls. Click anywhere on a category card to toggle it.
- Match each category to the item keywords that category actually carries in the current game data, instead of a fixed list of vendor types. A vendor appears when it accepts any type shared by the category's items.
- Treat Equipment as weapons, armor, shields, and clothing without jewelry. Vendors that buy the game's `Equipment` type also buy jewelry, so they appear under both Equipment and Jewelry.
- Ignore parchment and gem buy types, since those are not selling categories in this app.
- Match Potions to vendors that buy `Potion` items.
- Match Skulls to vendors that buy `Skull` or `CorpseTrophy`, plus vendors that buy the other types every skull carries, such as `AlchemyIngredient`, `Bone`, and `BodyOrgan`.
- Match Skins to vendors that buy `Skin`, `Skinning`, or `Fur` items.
- Search for a specific item by name to list every vendor that buys it. Suggestions come from the current game data, and the search matches the item's full keyword set.
- Show vendors per character, with clickable character filters for each exported report.
- List every accepted item type for each vendor, including narrow restrictions such as `Metal Armor` or `Parchment`. Armor-only vendors are shown as `Armor (Metal only)`, `Armor (Cloth only)`, or `Armor (Leather only)`, and the Equipment category chip repeats the restriction.
- Set an optional minimum max-sell price per category, so vendors that pay too little for a single item are ignored. These values persist across restarts.
- Update vendor routes automatically when categories, item selection, category price limits, or the minimum vendor money change, and persist those settings across restarts.
- Derive each vendor's max sell price per item from its weekly council pool and accepted item types, then apply the character's `NPC_MOD_MAXSALESVALUE` bonus.
- Set a minimum vendor money threshold, defaulting to 3,000 councils.
- List matching zones, NPCs, accepted item types, and available vendor money.
- Read vendor weekly pools from NPC `Store` services and subtract each character's councils spent.
- Mark vendors as high priority when their reset timer is not running, normal priority while more than 20% of their money remains, and low priority once less than 20% remains.
- Treat the exported `VendorResetTime` as the next reset time and fall back to a 168-hour timer from the export timestamp when needed.
- Detect characters whose vendors are fully reset.
- Calculate reset times locally and show relative timers such as `Resets in 2d` or `Resets in 5h`.
- Color-code accepted item types by estimated sell quality.

## Requirements

- Windows 10 or Windows 11, 64-bit.
- .NET 10 Desktop Runtime for the framework-dependent build. The setup package installs it automatically when it is missing.
- Project Gorgon installed with character reports exported to the default Reports folder, or a custom game folder selected in Settings.
- .NET 10 SDK for building from source.

## Getting started

1. Start Gorgon Nexus.
2. On first launch, wait for the game data download to finish. The app downloads the same CDN snapshot used by the game client and stores it under `%LOCALAPPDATA%\GorgonNexus\GameData`.
3. Confirm the game folder in Settings. The default is:
   `%USERPROFILE%\AppData\LocalLow\Elder Game\Project Gorgon`
4. Export your characters from Project Gorgon so JSON reports appear in the `Reports` folder.
5. Click **Refresh exports** in the app. Character rows appear on the Overview and Work Orders pages.
6. Open **Work Orders** and add the optional work orders you want to track. Hellfreeze work orders are included automatically.
7. Open **Vendor Routes** and choose categories or adjust thresholds; the vendor list updates automatically.

## Tray behavior

Closing the main window hides the app to the system tray by default. Use the tray icon to restore the window or exit the app. Restoring keeps the window in the state it had before hiding, including maximized. This behavior can be changed in Settings, along with the option to start minimized.

Gorgon Nexus allows only one running copy. Launching the app again restores and focuses the window that is already open instead of adding another tray icon. Closing the app from the tray menu exits it completely.

Gorgon Nexus does not use Windows toast notifications. Work-order alerts stay inside the app and are surfaced by the highlighted notification button in the header. Click the button to read or dismiss the alerts. A tray balloon is used only to announce that a downloaded app update is ready to install.

## Updates

### Game data

The app reads the live version from:

`https://client.projectgorgon.com/fileversion.txt`

When the version changes, it downloads the matching data files from:

`https://cdn.projectgorgon.com/v{version}/data/{file}.json`

Old data versions are removed after a successful update. Downloads run in a temporary folder first, so a failed update does not replace the working data set.

### Application

Gorgon Nexus checks `RobertSkalko/GorgonNexus` on GitHub Releases by default. The owner and repository can be changed in Settings; leaving either field blank falls back to the official repository.

The latest release is read from the GitHub Releases API. The app picks the asset that matches its own build: `GorgonNexus-framework.exe` for the installed framework-dependent build, or `GorgonNexus.exe` for the portable self-contained build. A `.zip` asset containing `GorgonNexus.exe` also works, and installer packages are skipped. The release tag must use semantic versioning such as `v0.4.4`; the app compares that tag against its own version.

The setup package installs the .NET 10 Desktop Runtime once if it is missing. Installed copies therefore download only the small framework-dependent executable for each update, while the portable self-contained build still downloads the full package because it carries the runtime inside the executable. Installing the runtime is a one-time step, and Windows may ask for permission to install it.

Copies installed before `0.3.0` use the self-contained build. Running the `0.3.0` or newer setup package over them switches to the framework-dependent build so later updates stay small.

After downloading an update, the app stages the executable under `%LOCALAPPDATA%\GorgonNexus\Updates` and uses a small restart script to replace the running executable and relaunch the app. The restart script waits for the app to exit and retries the replace if Windows briefly locks the file. The installer places the app in `%LOCALAPPDATA%\Programs\GorgonNexus`, so self-updates do not need administrator rights.

Automatic updates are shown in a banner at the top of the window with download progress. When the download finishes, the app flashes in the taskbar, shows a tray notification, and displays a 10-second restart countdown with a `Restart now` button. While the app stays open, it checks for app updates again every six hours and shows the install banner if a new release is available. Staged update files from earlier runs are cleaned up from `%LOCALAPPDATA%\GorgonNexus\Updates` at startup.

Each update download is hashed with SHA-256 while it streams and compared against the expected checksum before the file is staged. The app uses the `digest` field that GitHub returns for the release asset, and falls back to `SHA256SUMS.txt` in the release when the digest is not present. If the checksum does not match, the download is discarded and the banner offers a retry; the running copy is not touched. Checksums catch truncated or corrupted downloads. They come from the same GitHub release as the executable, so they are not a replacement for code signing.

To verify a manual download, compare its hash with `SHA256SUMS.txt`:

```powershell
Get-FileHash .\GorgonNexus-framework.exe -Algorithm SHA256
```

### What's new

Release notes are written in `CHANGELOG.md` at the repository root. The section for a version becomes the GitHub release notes for that tag, and the full changelog is bundled into the app.

After an update, Gorgon Nexus shows a What's New window with the changes since the last version you ran. If the app starts minimized to the tray, the window appears the next time you restore the app. Fresh installs do not show the window. You can reopen the notes for the current version at any time with **What's new in this version** in Settings. The What's New window also links to the release page on GitHub.

Settings also shows whether the running copy is the installed framework-dependent build or the portable self-contained build. Portable copies include a note about switching to the installed build for smaller updates.

### Release page

Each GitHub release provides:

- `GorgonNexus-framework.exe`: small framework-dependent build used by the installer and by in-app updates.
- `GorgonNexus.exe`: portable self-contained build with the runtime included.
- `GorgonNexus-{version}-win-x64.zip`: the portable executable in a zip archive.
- `GorgonNexusSetup-{version}.exe`: per-user installer with Start Menu and optional desktop shortcuts; installs the .NET Desktop Runtime when needed.
- `SHA256SUMS.txt`: SHA-256 checksums for the four assets above.

Pushing a tag such as `v0.4.4` runs `.github/workflows/release.yml`, which builds, tests, packages, generates `SHA256SUMS.txt`, publishes the release assets automatically, and publishes the matching `CHANGELOG.md` section as the release notes. The workflow fails if `CHANGELOG.md` has no section for the version being released.

## Build

```powershell
dotnet restore GorgonNexus.sln
dotnet build GorgonNexus.sln
dotnet test GorgonNexus.sln
```

## Publish

Framework-dependent single-file build:

```powershell
dotnet publish src\GorgonNexus.App\GorgonNexus.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish\framework
```

Self-contained build that does not require a separate .NET desktop runtime:

```powershell
dotnet publish src\GorgonNexus.App\GorgonNexus.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DistributionFlavor=Portable -o publish\portable
```

The release workflow renames the framework-dependent executable to `GorgonNexus-framework.exe` so it can sit beside the portable `GorgonNexus.exe` asset.

Installer build, after [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed and the framework-dependent build is in `publish\framework` along with the .NET Desktop Runtime installer at `installer\redist\windowsdesktop-runtime-win-x64.exe`:

```powershell
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer\GorgonNexus.iss
```

The installer is written to `artifacts\GorgonNexusSetup-{version}.exe`.

To publish a release, add the release notes to `CHANGELOG.md`, bump the version in `Directory.Build.props` to match, commit both, then push a matching tag:

```powershell
git tag v0.4.4
git push origin master --tags
```

GitHub Actions then builds, tests, and attaches the framework-dependent executable, the portable executable, the portable zip, the installer, and `SHA256SUMS.txt` to the release, with the matching `CHANGELOG.md` section as the release notes.

## Project layout

- `src/GorgonNexus.Core`: shared API, game models, CDN updates, settings, exports, and app updates.
- `src/GorgonNexus.WorkOrders`: work-order catalogue, tracking, cooldown history, and alerts.
- `src/GorgonNexus.VendorRoutes`: sell-category parsing, vendor caps, route matching, and reset calculations.
- `src/GorgonNexus.App`: WPF shell, dark theme, navigation, tray integration, and view models.
- `docs`: app icon and README screenshots.
- `tests/GorgonNexus.Tests`: xUnit coverage for parsing, work-order eligibility, cooldowns, vendor matching, reset timers, changelog parsing, and update checksum verification.
- `CHANGELOG.md`: release notes for every version, used by GitHub releases and the in-app What's New window.
- `LICENSE`: MIT license terms.

## Versioning

Versions follow `x.y.z`:

- `x` changes for a massive release.
- `y` changes for a new feature or major overhaul.
- `z` changes for minor additions, tweaks, and fixes.

The current release is `0.4.4`.

## Feedback

Report bugs or request features on [GitHub Issues](https://github.com/RobertSkalko/GorgonNexus/issues). Include the app version from the status bar or Settings, steps to reproduce, and any relevant lines from `%LOCALAPPDATA%\GorgonNexus\errors.log`.

## License

Gorgon Nexus is released under the [MIT License](LICENSE).

## Notes and limitations

- Release executables are not code-signed yet, so Windows SmartScreen may show a warning on first launch.
- Unexpected errors are written to `%LOCALAPPDATA%\GorgonNexus\errors.log` and roll over to `errors.old.log` when the log passes 1 MB. Settings has an **Open error log** button when the log exists.
- Work-order completion dates are not present in character exports, so cooldowns use the export timestamp that first shows an order as completed plus the CDN reuse period.
- Vendor max sell prices per item are estimated from each vendor's weekly pool: 2% for vendors that accept specific item types and 25% for general vendors, matching the known low-volume exceptions.
- Vendor caps and reset timers depend on data present in the exported character report.
- Storage export support reads the same Reports folder as character exports.
- The app never injects into or modifies the Project Gorgon client.
