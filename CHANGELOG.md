# Changelog

This file records the development history. Earlier versions were development packages, not necessarily public GitHub releases. The candidate version is not presumed released until the maintainer publishes it.

## [0.1.5] — Release candidate

### Added
- English project overview with real application screenshots and a detailed German guide.
- MIT license (SXS14), contribution guidelines, privacy and security policies.
- Windows GitHub Actions pipeline: tests, self-contained publish, versioned ZIP, SHA-256 and build provenance.
- Issue templates, Dependabot updates for pinned workflow actions, expanded ignore rules and release checklist.

### Changed
- The app and assembly version are now 0.1.5.
- Removed the developer-specific “Add previous list” shortcut and built-in mod IDs. Users can still enter, import and save their own mod lists; existing saved mod lists are not deleted.
- Replaced conversation-specific mod IDs in the smoke test data with synthetic IDs; tests remain available.
- Explicit dark background and title foreground values to improve readability observed in the supplied v0.1.4 screenshots. Requires Windows visual verification.
- Other RCON, player, chat, lifecycle and profile features are carried forward from v0.1.4.

## [0.1.4]
- Editable RCON IP or hostname with endpoint-aware password handling and persistence.
- LAN/VPN remote administration; local process operations restricted to loopback targets.
- Host normalization, remote-target checks, LAN profile and connection tests.

## [0.1.3]
- Renamed application ASARCON and added an original application icon.
- Improved settings persistence in the local application data folder.
- Optional Windows current-user DPAPI protection for remembered RCON credentials.
- Self-contained Windows x64 publication and profile/DPAPI smoke tests.

## [0.1.2]
- Aligned Save World & Exit with normal RCON request/reply and server-side disconnect handling.
- Removed the previous immediate-close shutdown approach and strengthened mock RCON coverage.

## [0.1.1]
- Separated RCON-only Save World & Exit from local executable/process validation.
- Retained process exit validation for managed local restart.

## [0.1.0]
- Initial development version: WPF overview, RCON console, players, chat, administration, mod staging and local server lifecycle/monitoring.
