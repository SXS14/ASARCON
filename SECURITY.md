# Security policy

## Supported versions

ASARCON is an early-stage community project. Security fixes are intended for the most recent maintained version; there is no guaranteed support timetable. Public releases and their status are listed on [GitHub Releases](https://github.com/SXS14/ASARCON/releases).

| Version | Status |
| --- | --- |
| 0.1.5 | Release candidate; intended current development line |
| 0.1.0–0.1.4 | Historical development versions; upgrade to a tested newer release when available |

## Report a vulnerability

Use [private vulnerability reporting](https://github.com/SXS14/ASARCON/security) when enabled by the maintainer. Include the affected version, a clear description, minimal reproducible steps, impact and relevant sanitized logs. If private reporting is unavailable, open an issue only to request a private contact channel; omit the vulnerability details.

Never post passwords, API keys, player data, full server configuration, personal paths, private IP addresses or unpublished exploit details in public issues. Report responsibly and give the maintainer reasonable time to investigate. There is no guaranteed response time or bug bounty.

## Operating safely

- Use a trusted private LAN or VPN. RCON uses unencrypted TCP; never expose its port to the public internet. Limit firewall access to authorized clients.
- Use a unique strong ASA admin password and protect the user's Windows account.
- If remembering credentials is enabled, DPAPI encrypts the password for the current Windows user. Malware under the same account may be able to decrypt it. Disable remembering and save settings to delete the stored ciphertext. Never upload the profile.
- Avoid putting passwords into launch arguments, favorites or arbitrary RCON commands. The app rejects recognized password-related launch parameters; it cannot recognize every possible secret.
- Back up the game world before destructive commands, mod changes, shutdown or restart. RCON success text alone is not proof of a successful save or process exit.
- Review changes to dependencies and GitHub Actions before merging. Keep Windows, .NET build tooling and ASA current.

## Software distribution

Official downloads should come from this repository's Releases page. Verify the matching SHA-256 and the source commit/build run in the package manifest. Build actions are pinned to specific commits and the build token is read-only. No automatic release publication is configured.

The executable is unsigned and no independent security audit or malware certification has been performed. A successful test suite, vulnerability scan or matching checksum does not prove absence of malicious code or vulnerabilities. Do not disable operating-system security features to run the app. Review the code or build it yourself if needed.

See [Privacy](docs/PRIVACY.md), [Testing](TESTING.md) and [Release checklist](docs/RELEASING.md).
