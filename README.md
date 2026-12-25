<p align="center">
  <img src="src/AsaServerControl/Assets/ASARCON.png" width="96" alt="ASARCON application icon">
</p>

<h1 align="center">ASARCON</h1>

<p align="center"><strong>ASA RCON &amp; Server Control</strong><br>
A lightweight Windows desktop tool for administering a single ARK: Survival Ascended dedicated server over RCON.</p>

<p align="center">
  <a href="https://github.com/SXS14/ASARCON/releases">Download releases</a> ·
  <a href="https://github.com/SXS14/ASARCON/issues">Report an issue</a> ·
  <a href="docs/USER-GUIDE-DE.md">Deutsche Anleitung</a>
</p>

[![Windows build](https://github.com/SXS14/ASARCON/actions/workflows/windows-build.yml/badge.svg)](https://github.com/SXS14/ASARCON/actions/workflows/windows-build.yml)
[MIT License](LICENSE)

ASARCON brings an RCON console, server chat, player administration, mod staging and local server lifecycle controls into one English-language WPF application. Connect to a server on the same computer or a trusted local network/VPN. It does not require access to the ASA executable for remote RCON tasks.

> **Early development:** v0.1.5 is a pre-release candidate. Test with a backed-up or disposable server before using destructive commands. This project is not independently security audited.

## Screenshots

Actual application screenshots from v0.1.4, provided by the maintainer. The v0.1.5 release candidate retains these screens, removes the personal mod preset and explicitly sets the intended dark canvas/title colors; the screenshots have not been altered to represent an untested build.

### Server overview

![ASARCON server overview with connection status, local process metrics and server actions](screenshots/overview.webp)

<details>
<summary>Administration and connection settings</summary>

![ASARCON administration with world, lifecycle, announcement and diagnostics controls](screenshots/administration.webp)

![ASARCON settings with editable RCON server IP, TCP port and empty password field](screenshots/settings.webp)

</details>

## Features

| Area | Functions |
| --- | --- |
| RCON console | Raw commands, response log, session history and saved favorites |
| Players | List players and EOS IDs, refresh, kick, ban, unban and private messages |
| Chat | Incoming chat polling, server chat and broadcasts |
| Administration | Save world, set time, wild dino wipe, messages of the day, game log |
| Mods | Import, order and stage project IDs; optional CurseForge name lookup |
| Server lifecycle | Save World & Exit via RCON, plus local start and coordinated restart |
| Monitoring | Local process state, CPU, memory and uptime; RCON player count |
| Connection | Editable IP address or hostname, TCP port and optional remembered password |

| Capability | Local loopback target | Remote LAN/VPN target |
| --- | --- | --- |
| RCON commands, players, chat and admin | Yes | Yes |
| Save World & Exit (RCON only) | Yes | Yes |
| Stage mod IDs locally | Yes | Yes (does not modify remote start arguments) |
| Local process metrics, start/restart, server folder | Yes | No |

ASARCON manages one server profile. It does not install or update dedicated servers, download mods, edit INI files, manage clusters, or implement backups.

## Download and run

1. Open [Releases](https://github.com/SXS14/ASARCON/releases). If no Windows release is available yet, build from source below.
2. Download the versioned **Windows x64 ZIP** and its matching `SHA256SUMS.txt`. Do not use GitHub's automatic **Source code** archive as the application download.
3. Verify the archive before extracting it (see below).
4. Extract all files into a folder and run `ASARCON.exe`.

**Requirements:** Windows 11 (x64), an ASA dedicated server with RCON enabled, and its existing admin password. The self-contained release includes the .NET runtime; the SDK is only needed to build the app. No administrator privileges are normally needed.

The executable is currently **unsigned**. Verify the published checksum and source, and use your normal endpoint security tools. Do not disable Windows security features.

### Verify SHA-256

In PowerShell, from the folder containing the downloaded ZIP and checksum file:

```powershell
$archive = 'ASARCON-v0.1.5-win-x64.zip'
$actual = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
$expected = (Get-Content -LiteralPath 'SHA256SUMS.txt' -Raw).Trim().Split(' ')[0]
if ($actual -ieq $expected) { 'SHA-256 matches' } else { throw 'SHA-256 mismatch; do not use this download.' }
```

Use the filename for the actual release version. A matching hash verifies file integrity against the published checksum; it is not proof that the application is safe or a substitute for code signing. Build metadata inside official CI-produced packages identifies the source commit and workflow run.

## Connect to your server

1. Stop your ASA server before editing its existing `ShooterGame\Saved\Config\WindowsServer\GameUserSettings.ini`. In the existing `[ServerSettings]` section, enable RCON and confirm the port and admin password. Do not duplicate the section.

   ```ini
   [ServerSettings]
   RCONEnabled=True
   RCONPort=27020
   ServerAdminPassword=REPLACE_WITH_YOUR_EXISTING_PASSWORD
   ```

   This is an example, not a configuration file to commit or share.

2. Restart the dedicated server. Open ASARCON → **Settings**:
   - **Server IP / host**: `127.0.0.1` for the local host; use the server's local IP or hostname on a trusted network.
   - **TCP port**: your RCON port (default `27020`).
   - **Admin password**: the existing server admin password.
   - **Remember RCON password**: optional current-Windows-user DPAPI encryption.
3. Click **Connect**. You can now use the console, players, chat and RCON admin controls.

> RCON transmits credentials and commands without transport encryption. Use a trusted LAN or VPN, restrict the server firewall to authorized clients, and never forward the RCON port to the public internet.

### Local start and restart

For local loopback targets only, choose `ArkAscendedServer.exe` in Settings and enter the existing launch arguments (not the BAT command, executable path, shell operators or passwords). Back up your world first. Avoid conflicting external restart loops/watchdogs.

**Save World & Exit** requires only authenticated RCON. It sends `SaveWorld`, waits the configured interval, then sends `DoExit`. A reply or disconnected RCON socket is not proof that the server process has exited or that all disk writes succeeded.

**Save & restart** also waits for the configured local server process to exit successfully before relaunching. It never force-kills the old process. Local CPU/RAM metrics, launch and file actions are disabled for remote targets.

### Mods

Enter your own CurseForge project IDs with **Add IDs**, or import `-mods=` from existing startup arguments. The list starts empty. **Resolve all** optionally requests names from the official CurseForge API using a user-supplied, session-only API key. Only managed local launches can apply the staged override. A remotely running server is not modified by editing this list.

Removing active mods can permanently remove modded content; create a world backup first.

Read the [detailed German user guide](docs/USER-GUIDE-DE.md) for setup, troubleshooting and server lifecycle limitations.

## Build from source

Install the official [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows x64. From the repository root, double-click `Build.cmd` or use:

```powershell
dotnet run --project tests/AsaServerControl.Tests/AsaServerControl.Tests.csproj -c Release
dotnet publish src/AsaServerControl/AsaServerControl.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64
```

`Build.cmd` runs the smoke tests before publishing the app. The output is `publish\win-x64\ASARCON.exe`; keep any accompanying files. The first build needs access to Microsoft's SDK/runtime and NuGet package sources. For development, use `Run-Development.cmd` or open `ASARCON.sln` in Visual Studio with .NET desktop development.

For the exact CI packaging process (versioned ZIP, build manifest, SHA-256):

```powershell
pwsh -File .\scripts\Build-Release.ps1
```

The results are written to `dist\`. Use a fresh output directory for each release. The script requires PowerShell 7 on Windows, checks the tag version in CI and stops if tests or publish fail.

## Automated builds and release integrity

The [Windows build workflow](.github/workflows/windows-build.yml) runs on pushes to `main`, release tags, pull requests and manual runs. It installs .NET 10, runs the executable smoke harness (including Windows DPAPI tests), publishes a self-contained Windows x64 package and generates its SHA-256 file. The official build actions are pinned to full commit hashes; Dependabot proposes updates.

Successful non-PR runs provide downloadable build artifacts. They **do not** automatically publish a GitHub release. The maintainer reviews and publishes the exact verified package according to the [release checklist](docs/RELEASING.md). Use the tagged release, not an arbitrary CI artifact, for normal installations.

## Security and privacy

- No application telemetry or automatic update mechanism is implemented.
- RCON credentials and commands are sent to the configured server; RCON is unencrypted.
- Settings reside in `%LOCALAPPDATA%\ASARCON\profile.json`; remembered passwords are encrypted for the current Windows user via DPAPI. This is not protection against malware running as that user.
- CurseForge lookup is optional. It sends the API key and requested project ID over HTTPS; the key is not persisted by ASARCON.
- Server chat and command output stay in session memory; do not share private logs, saved profiles or screenshots with secrets.

See [Security policy](SECURITY.md), [Privacy and network behavior](docs/PRIVACY.md) and [Testing and limitations](TESTING.md). For security issues, use the repository's private vulnerability reporting when available. Do not disclose secrets in public issues.

## Contributing

Bug reports and feature requests are welcome through [Issues](https://github.com/SXS14/ASARCON/issues). See [CONTRIBUTING.md](CONTRIBUTING.md) for build, test and reporting guidelines, and [CHANGELOG.md](CHANGELOG.md) for version history.

Core source lives in `src/AsaServerControl/`; mock RCON and validation tests live in `tests/AsaServerControl.Tests/`.

## License and affiliation

ASARCON source code and its original project assets are available under the [MIT License](LICENSE), copyright © 2026 SXS14. The self-contained .NET runtime and its third-party components are subject to their own licenses (see [third-party notices](docs/THIRD-PARTY.md)).

ASARCON is an independent community project. It is not affiliated with, endorsed by or sponsored by Studio Wildcard or the creators of ARKON. ARK: Survival Ascended and related names are used only to identify compatibility; trademarks belong to their respective owners.
