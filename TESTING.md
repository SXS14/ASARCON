# Testing and verification

## Current status — v0.1.5 release candidate

This is a source distribution. The C# / WPF build, PowerShell packaging script and the GitHub-hosted workflow cannot be executed in the Linux preparation environment; they must pass on Windows before a release. No real ASA server test, independent security audit, malware scan, signed EXE or certified release is claimed for v0.1.5. The screenshots are genuine v0.1.4 captures; the explicit contrast adjustments have not been visually re-tested.

Static checks for the GitHub-ready package include:
- XML parsing of the WPF XAML and project files; verified 64 event bindings (48 distinct handlers), all 65 named controls and all named static-resource references.
- Source comparison against v0.1.4: only the version/metadata, the personal mod preset removal, theme/title readability values and generic test fixture IDs change the app/test source. RCON transport, shutdown sequence, credential handling and lifecycle implementations otherwise remain unchanged.
- YAML structure checks for the Windows build, Dependabot and issue templates, including read-only build permissions and pinned official action references.
- Verification of repository-relative documentation links and screenshot files, ignore rules, absence of previous personal mod IDs, version consistency and archive integrity.

Static checks are not a substitute for C# compilation or execution. See the [Windows build workflow](.github/workflows/windows-build.yml) for actual future run results.

## Automated smoke harness

Run on Windows using .NET 10 SDK:

```powershell
dotnet run --project tests/AsaServerControl.Tests/AsaServerControl.Tests.csproj -c Release
```

The dependency-free executable aborts on failed assertions (nonzero exit). It uses synthetic fixtures and temporary local data, and starts a mock RCON server on loopback rather than using a real ASA server. Coverage includes:
- Host normalization and loopback/remote distinctions.
- RCON authentication, split/multipart responses, bad credentials, protocol failures and shutdown behavior.
- SaveWorld → delay → DoExit sequencing, server-initiated disconnect and normal reply.
- Player/EOS and rolling chat parsers.
- Mod ID ordering, duplicate removal and launch argument validation.
- Profile save/load, default/legacy host, endpoint retention fields.
- Windows current-user DPAPI encryption, recovery, no plaintext JSON, clearing remembered credentials.

`Build.cmd` runs this harness before publishing. `scripts/Build-Release.ps1` additionally packages a fresh publish output, generates build metadata and computes SHA-256 on the final ZIP. CI runs that script on Windows without a live server or repository secrets.

## Manual Windows acceptance checklist

Use a backed-up test world/server, and never perform disruptive commands on a live server without authorization.

- [ ] Run the fresh build and verify the entire WPF UI renders, including the intended dark canvas/title readability and v0.1.5 version. Confirm the Mods tab has no personal preset.
- [ ] Make sure program startup, closing, GUI navigation and empty/offline state work without a server.
- [ ] Save settings with no server EXE path; close and reopen. Check host/port, remembered password behavior, and that profile JSON contains no plaintext. Disable remembering, save, reopen and check that the password is gone. Use dummy credentials.
- [ ] Connect to a local ASA test server at 127.0.0.1; verify the console, ListPlayers and GetChat.
- [ ] Disconnect, enter the LAN IP/hostname of a test server, re-enter the credentials and connect. Verify remote local-process actions/metrics are disabled.
- [ ] SaveWorld; verify the server log and save timestamps. Test chat/broadcast with a voluntary test player; use a test account for kick/ban/unban.
- [ ] Confirm the CPU/RAM displays against Task Manager when using the local target.
- [ ] Import and reorder dummy/appropriate mod IDs and preview launch arguments. Do not remove active mods from a real world without a backup.
- [ ] Test RCON Save World & Exit with the EXE field empty. Independently confirm the real server exits after saving. Before testing managed restart, configure the local executable/start arguments and disable any conflicting restart loop; verify no duplicate process is spawned.
- [ ] Build the downloadable package with the CI script, check the matching SHA-256, extract it to a clean Windows folder and run the executable with all packaged files.
- [ ] Review GitHub CodeQL/Dependabot/secret-scanning findings before a public release.

Known limitations and risks: [README](README.md), [Security](SECURITY.md), [Privacy](docs/PRIVACY.md) and [German user guide](docs/USER-GUIDE-DE.md).
