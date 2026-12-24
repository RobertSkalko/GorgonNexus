# Changelog

All notable changes to Gorgon Nexus are listed here. Each release section is published as the GitHub release notes and bundled into the app for the What's New screen. Entries start with 0.1.7, the first release built by the automated release workflow.

## [0.4.4] - 2026-12-24

### Changed
- Clicking anywhere on a Vendor Routes category card toggles that category, while price and item inputs keep working normally.
- Vendor routes now update automatically when categories, item selection, price limits, or minimum vendor money change.
- Removed the Find vendors button.

## [0.4.3] - 2026-12-19

### Changed
- The header badge next to Gorgon Nexus now shows the app version instead of the game data version.
- The game data version is only shown in the bottom-right status bar.
- Removed duplicate refresh and status text from the top-right header and bottom-left status bar.

## [0.4.2] - 2026-12-19

### Added
- MIT license in LICENSE.
- Gorgon eye application icon used by the executable, window headers, taskbar, tray, Start Menu shortcut, and installer.
- Download and install section in README.md with the recommended installer, portable options, and links to the latest release.
- App screenshots in the README.md Screenshots section.
- Bug reporting link in README.md pointing to GitHub Issues.
- App updates are checked again every six hours while the app stays open, showing the install banner when a new release is available.
- Open error log button in Settings when errors.log exists.

### Changed
- Staged update files and leftover download folders under the local app data Updates folder are cleaned up at startup.
- errors.log rotates to errors.old.log when it grows past 1 MB.
- Executable metadata now populates product name, company, description, and copyright.
- README.md documents updates, feedback, and the license.

### Fixed
- Old staged update executables no longer accumulate in the local app data Updates folder.

## [0.4.1] - 2026-12-19

### Added
- SHA-256 checksum verification for app updates. Each download is hashed while it streams and compared against the release checksum before it is staged.
- SHA256SUMS.txt is now published with each GitHub release for manual verification.

### Changed
- The release workflow generates SHA-256 checksums for all four release assets.
- Settings explains that app updates are verified before installing.

## [0.4.0] - 2026-12-19

### Added
- What's New window shown after an app update, with the release notes for the new version.
- What's new in this version button in Settings.
- App version shown in the status bar and in Settings.
- Release notes are authored in CHANGELOG.md and published with every GitHub release.
- Portable builds now show a note in Settings explaining how to switch to smaller framework-dependent updates.

### Changed
- The update section in Settings now describes installed and portable builds accurately.
- Build and release instructions in README.md are updated for the .NET 10 dual-build setup.

### Fixed
- The update restart script retries replacing the executable if Windows briefly locks the file.
- Unexpected background task errors are written to errors.log instead of being lost.
- Update checks are ignored while an update download is already running.

## [0.3.0] - 2026-12-16

### Added
- Per-user setup package installs the .NET 10 Desktop Runtime when it is missing.
- Separate small framework-dependent build for installed copies and self-contained portable build.

### Changed
- Moved to .NET 10.
- Installed copies download the small framework-dependent executable for updates, while portable copies download the full self-contained package.
- README.md documents the small-update setup for copies installed before 0.3.0.

## [0.2.4] - 2026-12-16

### Added
- Single-instance guard: launching Gorgon Nexus again restores and focuses the existing window.

### Changed
- Portable executable is compressed, shrinking the download from about 170 MB to about 74 MB.
- Tray balloon now only announces that a downloaded app update is ready to install.

## [0.2.3] - 2026-12-16

### Added
- Specific item lookup in Vendor Routes: search for an item by name to list every vendor that buys it.

### Changed
- Specific item searches use the item's full keyword set and are saved between sessions.

## [0.2.2] - 2026-12-15

### Changed
- Vendor categories now match item keywords from the current game data instead of a fixed list of vendor types.
- Skulls match vendors that buy corpse trophies and the keywords shared by skull items, so Amutasa, Jesina, and Arlan appear under Skulls.
- Skins no longer include corpse trophies.

## [0.2.1] - 2026-12-13

### Added
- Update banner with download progress and a 10-second restart countdown with a Restart now button.
- Tray balloon, taskbar flash, and automatic restart when an app update is ready.

### Changed
- App updates download with progress reporting and restart when the download finishes.

## [0.2.0] - 2026-12-13

### Added
- Potions selling category in Vendor Routes.

## [0.1.9] - 2026-12-13

### Changed
- Armor restrictions now appear on the Equipment category chip as well as in the accepted item types list.

## [0.1.8] - 2026-12-13

### Added
- Armor-only vendors show their material restriction, such as Armor (Metal only), Armor (Cloth only), or Armor (Leather only).

### Fixed
- Restoring from the tray keeps the window maximized when it was maximized before hiding.

## [0.1.7] - 2026-12-13

### Added
- Automated GitHub release workflow with the portable executable, portable zip, and per-user installer.
- Default update source is RobertSkalko/GorgonNexus on GitHub Releases.
