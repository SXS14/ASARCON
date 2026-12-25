# Privacy and network behavior

This document describes the ASARCON desktop application's current design as inspected in source. It does not make statements about external services' retention policies or promise a security audit.

## Data flow

| Data or action | Destination / storage | When |
| --- | --- | --- |
| RCON password, commands and responses (including chat, player information) | Configured ASA server via unencrypted TCP; app session memory | On connect, polling and command execution |
| Server address, port, paths, sanitized-by-known-pattern launch arguments, mod IDs, saved favorites and options | `%LOCALAPPDATA%\ASARCON\profile.json` | On first run, successful connection, save or normal close |
| Remembered RCON password | DPAPI-encrypted ciphertext in the same local profile (current Windows user) | Only when remembering is enabled and settings are saved |
| CurseForge API key and requested mod project ID | `https://api.curseforge.com/v1/mods/{id}` (HTTPS) | Only when the user requests mod metadata; key held in session memory |
| Resolved mod names/URLs | Local mod list in the saved profile | On save |
| RCON console and chat history | Session memory | During the session; no persistent logging implemented by the app |
| External website or folder | System's browser / file explorer | Only when an explicit open action is used |

ASARCON has no implemented telemetry, background analytics, advertising or automatic update service. It may perform DNS resolution for configured hostnames and HTTPS requests for the optional lookup. Windows, antivirus software, the server, DNS providers and third-party services have their own behavior and policies. An application crash, crash dump, OS logging or screenshots may expose data held in memory.

## Credentials and local settings

The profile is local to the Windows user. It can be opened via Settings → **Open settings folder**. Legacy profiles from the former ASA Server Control location are migrated if needed. The password is optional, encrypted through Windows Data Protection API, and scoped to the saved server endpoint. Changing host/port clears the password entry rather than reusing it for another endpoint.

DPAPI is not protection against an attacker running under the same user identity. Disable **Remember RCON password** and save settings to remove the stored password. To reset all settings, close ASARCON and delete or move its local profile after making a suitable backup if needed. Never upload the profile, neither encrypted nor plaintext.

RCON itself is unencrypted; use a trusted LAN or VPN. Use a unique admin password. Do not place secrets in arbitrary commands, saved favorites or launch arguments: pattern-based validation is not a universal secret detector.

## External services

- CurseForge is only contacted on demand for mod metadata. The API key is sent in an HTTPS request header; redirects are disabled and project ID/website are validated. The API key is not saved in the profile. See [CurseForge API documentation](https://docs.curseforge.com/rest-api/).
- GitHub hosts source code, issues, builds and release downloads. Viewing the project, downloading releases or posting issues is subject to GitHub's own privacy and service terms; this does not create application telemetry.
- Builds can download .NET SDK/runtime components and dependencies from Microsoft/NuGet.

## Public reports and screenshots

Sanitize logs, command lines, screenshots and server details before creating public issues. Never include credentials, private addresses, player identifiers, personal paths or configuration files. A security issue should be reported privately according to [SECURITY.md](../SECURITY.md).
