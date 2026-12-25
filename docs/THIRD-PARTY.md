# Third-party components and references

ASARCON's own source and original project assets are licensed under the repository's MIT license. No explicit third-party NuGet package references are declared by the app or smoke-test project.

A self-contained Windows distribution includes Microsoft .NET runtime, WPF, and associated runtime components, which have their own license and third-party notices. Review those notices for the exact SDK/runtime version shipped:

- [.NET runtime license](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT)
- [.NET runtime third-party notices](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT)
- [WPF license](https://github.com/dotnet/wpf/blob/main/LICENSE.TXT)
- [WPF third-party notices](https://github.com/dotnet/wpf/blob/main/THIRD-PARTY-NOTICES.TXT)

See the runtime/SDK distributions' included notices for the specific versions used. The app license does not relicense third-party components or game assets.

ASARCON uses the RCON protocol and optional official CurseForge metadata API; it does not include or distribute the ASA server, game files, mods, ARKON code or game branding. Relevant documentation:
- [ARK server configuration](https://ark.wiki.gg/wiki/Server_configuration)
- [ARK console commands](https://ark.wiki.gg/wiki/Console_commands)
- [Valve Source RCON protocol](https://developer.valvesoftware.com/wiki/Source_RCON_Protocol)
- [CurseForge REST API](https://docs.curseforge.com/rest-api/)
- [Microsoft .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/deploy-with-cli)
