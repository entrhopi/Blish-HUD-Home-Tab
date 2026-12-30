# Changelog

All notable changes to Home Tab are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.7.0] - 2026-12-30

### Added

- Wizard's Vault weekly objectives block with weekly meta progress toward six objectives, objective rows, track badges, progress, and Astral Acclaim.
- German, French, and Spanish translations for weekly objectives and messages.

### Changed

- Renamed the Wizard's Vault Daily and Weekly blocks in quadrant selection and headings.
- Simplified the project to SDK-style build files with Blish HUD debug launch profiles and `.bhm` packaging.
- Removed the auto-tag GitHub Actions workflow; releases are managed manually.

## [1.6.1] - 2026-12-22

### Fixed

- Corrected upcoming event feed URLs and error handling.

## [1.6.0] - 2026-12-22

### Added

- Compact Wizard's Vault dailies view with meta progress card, objective rows, track badges, progress, and Astral Acclaim.
- Quadrant title-bar refresh buttons using GW2 refresh icon assets.
- Narrow right sidebar with a cog icon linking directly to Home Tab module settings.

### Changed

- Dailies use the full available width when content does not need to scroll.

### Fixed

- Invalid API token responses for dailies now show a localized message and retry when the token updates.

## [1.5.0] - 2026-12-17

### Added

- Upcoming Events block with localized feeds, disk caching, and handling for unavailable or Cloudflare-protected feeds.
- Configurable left and right column split settings for quadrant heights.
- Reset configuration button in module settings.
- Tabbed Blish Modules block combining Module Updates and New Modules.
- Dates on feed entries.
- Link to the feed page when a feed is unavailable.

### Changed

- Improved RSS feed handling and feed list layout.
- Feeds refresh hourly with a random offset and staggered requests.

## [1.4.2] - 2026-12-16

### Added

- Automatic release tagging and GitHub release workflows.

### Fixed

- Unload the Home Tab icon and view when the module is disabled.

## [1.4.1] - 2026-12-11

### Changed

- Updated project and package references for package-based Blish HUD builds.

## [1.4.0] - 2026-12-11

### Added

- Home Tab with configurable quadrants and an extension point for external blocks.
- Latest News, Latest Game Update, GW2 News, module feeds, and Wizard's Vault dailies blocks.
- Official GW2 API integration using Blish HUD's managed API connection.
- Localization support with German, French, and Spanish translations.
- Clickable feed links, formatted dates, and responsive feed text trimming.
- Home Tab selected as the start tab with a workaround for Blish HUD active-tab overrides.
- Optional account and progression API permissions for dailies.
