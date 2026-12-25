# Maintainer release checklist

This repository builds packages automatically, but publishing a public Release is a deliberate manual action. Do not publish until the candidate has passed Windows smoke tests, a manual WPF check and appropriate test-server checks.

## 1. Prepare source
- Update the Version property in `src/AsaServerControl/AsaServerControl.csproj`, the displayed version in MainWindow.xaml and CHANGELOG.md together.
- Review git changes; ensure no `profile.json`, true passwords, keys, private server INI, logs, local paths, private screenshots or output directories are tracked. An ignore file does not untrack already committed files. Rotate any exposed secrets immediately even if deleted from Git history.
- Review dependency and security scan alerts. Assess findings rather than dismissing them automatically.
- Run `Build.cmd`, check the UI, and perform applicable real ASA test-server tests described in TESTING.md. Update screenshots only with verified, sanitized app captures.
- Commit and push the source to main. Confirm that the Windows build workflow succeeded. Ensure Actions is enabled in repository settings.

## 2. Build the release from its exact source tag
- Create the tag matching the project version, e.g. `v0.1.5`, on the reviewed commit. In GitHub Desktop open History, create the tag on the intended commit and push it. Alternatively use `git tag -a v0.1.5 -m "ASARCON v0.1.5"` on the reviewed commit, then `git push origin v0.1.5`. Update these example tag names for later releases.
- When pushing a tag, GitHub Actions runs again and verifies the tag equals the project version.
- Under **Actions → Windows build**, open the successful run for that tag. Confirm the source commit is the intended release commit.
- Download the **ASARCON-win-x64-...** artifact from that run. Extract the outer Actions artifact ZIP. Inside are the exact versioned distribution ZIP (e.g. `ASARCON-v0.1.5-win-x64.zip`) and `SHA256SUMS.txt`.
- Verify the ZIP against the checksum and open it. Check the embedded `BUILD-INFO.json` version, sourceCommit and workflowRun. Keep the exact original ZIP and checksum; do not change or re-zip the contents.
- Check the actual Microsoft runtime and WPF distribution notices for the pack versions used; include any required runtime license/third-party notices before publishing (regenerate the archive and checksum through a new reviewed build if packaging changes are needed).
- Test the downloaded executable on Windows. An unsigned binary may be flagged by reputation-based protections; do not disable protections. Independently scan the exact binary where appropriate. An external malware scanning service can share uploads; submit only the intended public binary, never server files or credentials. Include a report only if it exists for the exact release binary.

## 3. Publish
- Go to **Releases → Draft a new release**. Select the existing version tag.
- Name it `ASARCON v0.1.5 – GitHub-ready edition` (adjust title/version in future).
- Add release notes from CHANGELOG.md and link the successful tagged Actions run. State that the EXE is unsigned and list remaining test/compatibility limitations.
- Attach the distribution ZIP and `SHA256SUMS.txt` from the same run. GitHub creates source archives from the tag automatically.
- For an early or insufficiently tested version, select **This is a pre-release**. Publish when satisfied.
- Verify the public download and its checksum once more. Never replace a published binary under the same version; create a new version instead.

## Local alternative
On Windows, install .NET 10 SDK and PowerShell 7. Run `pwsh -File .\scripts\Build-Release.ps1` to test, publish, zip and hash the exact distribution in dist. The embedded manifest leaves sourceCommit/workflowRun empty for a local build. Publish CI output preferentially for traceability. Existing output is not overwritten; choose another output directory if needed.

A SHA-256 match is an integrity check, not a code signature or an independent security approval.
