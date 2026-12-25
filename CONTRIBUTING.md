# Contributing to ASARCON

Thank you for helping improve this independent ASA community tool.

1. Check [existing issues](https://github.com/SXS14/ASARCON/issues) and discuss substantial changes before implementation.
2. Fork the repository, create a focused branch, and install the .NET 10 SDK on Windows.
3. Run the smoke harness and build the WPF app with `Build.cmd`. See [README](README.md) and [TESTING.md](TESTING.md).
4. Add or update tests when modifying the RCON protocol, command handling, profile persistence, player/chat parsers or launch argument logic.
5. Open a pull request describing the problem, behavior change, testing performed and remaining limitations. For UI changes, include sanitized screenshots.

Keep the existing C#/WPF workflow, English UI and local-first design. Avoid unnecessary dependencies, external network calls and elevated operating-system privileges. Do not bundle personal mod lists, live server addresses, credentials, private config or binary output. Use synthetic fixtures and a temporary profile plus mocked RCON server for automated tests.

Never use an actual public or private server in CI. Tests must not require any secrets. Do not run destructive commands on a live production server while testing.

Security vulnerabilities belong in private reporting; see [SECURITY.md](SECURITY.md). Public contributions are intended for distribution under the repository's MIT license.
