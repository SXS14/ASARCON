# Verification status (v0.1.4)

Performed in the creation workspace:
- Parsed the two XAML files and two .csproj files as XML.
- Verified that all 65 declared XAML event bindings refer to named methods in the code-behind (49 unique handler names).
- Verified 65 distinct named window controls are referenced by the code-behind, and named StaticResource references resolve in App.xaml.
- Inspected the source for process lifecycle, RCON timeouts, settings persistence, mod arguments and event wiring.
- Regression check: Save World & Exit calls the RCON-only shutdown sequence without executable validation, process discovery, or launch arguments. The command order is SaveWorld → delay → DoExit. Restart retains the process exit check.
- Updated the mock RCON tests to call the same shared shutdown function from the test harness, without a local ASA EXE or process. They now cover server-initiated disconnect after a delay and a normal DoExit response with a still-open connection. The previous send-only immediate-close path was removed.
- Source inspection confirms both manual and combined DoExit use the normal request/reply code with read-side disconnect handling; timeout and write errors are not claimed as success.

- Inspected automatic profile creation, legacy migration, successful-connection and normal-close saving, and the optional user-scoped DPAPI password flow. The RCON profile does not require a valid ASA executable path to save. Added an isolated profile test and Windows-only DPAPI tests to Build.cmd's smoke harness.
- Verified the original multi-resolution ICO and PNG logo assets, project ApplicationIcon/Resource paths, and new executable name.

- Inspected host/port editing, endpoint-aware credential retention, remote-target process action guards, and use of the actual configured host in TCP connection. Added target validation, LAN-host profile roundtrip, legacy profile fallback, and connection peer assertions to the smoke harness.

Not performed:
- C# compilation, WPF XAML compiler validation or rendering: no .NET SDK / Windows desktop environment was available.
- Execution of the included C# smoke test harness.
- Real ASA RCON connection, gameplay tests, API key lookup, or process start/stop/restart on Windows.
- EXE publishing or signing.

Build.cmd runs the mock RCON tests before publishing. See README.md for the Windows acceptance checklist. The static checks above do not guarantee a successful build or runtime compatibility.
