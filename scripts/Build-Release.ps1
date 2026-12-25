# Build and package a distributable archive. Run from any directory on Windows.
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\dist')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:OS -ne 'Windows_NT') { throw 'ASARCON requires a Windows build host for WPF and DPAPI tests.' }

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src\AsaServerControl\AsaServerControl.csproj'
$testProject = Join-Path $root 'tests\AsaServerControl.Tests\AsaServerControl.Tests.csproj'
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$versionNode = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version')
if ($null -eq $versionNode) { throw 'Project version missing.' }
$version = $versionNode.InnerText
if ($version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Invalid version: $version" }

$isCI = $env:GITHUB_ACTIONS -eq 'true'
if ($isCI -and $env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -ne "v$version") {
    throw "The Git tag must match the project version (v$version)."
}
$fullOutput = [IO.Path]::GetFullPath($OutputDirectory)
$archiveName = "ASARCON-v$version-win-x64.zip"
$archivePath = Join-Path $fullOutput $archiveName
$checksumPath = Join-Path $fullOutput 'SHA256SUMS.txt'
if ((Test-Path -LiteralPath $archivePath) -or (Test-Path -LiteralPath $checksumPath)) {
    throw 'Release output already exists. Use a new output directory; do not overwrite a published archive.'
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('ASARCON-build-' + [Guid]::NewGuid().ToString('N'))
$publish = Join-Path $work 'publish'
New-Item -ItemType Directory -Path $publish -Force | Out-Null

Push-Location $root
try {
    & dotnet --version | Out-Host
    if ($LASTEXITCODE -ne 0) { throw '.NET SDK not available.' }
    $sdkVersion = (& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot determine SDK version.' }

    & dotnet run --project $testProject -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Smoke tests failed.' }
    & dotnet publish $project -c Release -r win-x64 --self-contained true '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:DebugType=None' '-p:DebugSymbols=false' -o $publish
    if ($LASTEXITCODE -ne 0) { throw 'Publication failed.' }
    if (-not (Test-Path -LiteralPath (Join-Path $publish 'ASARCON.exe') -PathType Leaf)) { throw 'Expected ASARCON.exe is missing.' }

    Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $publish 'LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $root 'docs\QUICKSTART.txt') -Destination (Join-Path $publish 'QUICKSTART.txt')
    Copy-Item -LiteralPath (Join-Path $root 'docs\THIRD-PARTY.md') -Destination (Join-Path $publish 'THIRD-PARTY.md')

    # Build provenance describes the CI run, not a digital signature or independent attestation.
    $commit = if ($isCI) { $env:GITHUB_SHA } else { $null }
    $runUrl = if ($isCI) { "$($env:GITHUB_SERVER_URL)/$($env:GITHUB_REPOSITORY)/actions/runs/$($env:GITHUB_RUN_ID)" } else { $null }
    [ordered]@{
        version = $version
        platform = 'win-x64'
        sourceCommit = $commit
        workflowRun = $runUrl
        dotnetSdk = $sdkVersion
        buildUtc = [DateTime]::UtcNow.ToString('o')
        unsigned = $true
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $publish 'BUILD-INFO.json') -Encoding UTF8

    # Archive from the clean, unique publish directory. Keep all output files.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $stagedArchive = Join-Path $work $archiveName
    [IO.Compression.ZipFile]::CreateFromDirectory($publish, $stagedArchive, [IO.Compression.CompressionLevel]::Optimal, $false)
    $hash = (Get-FileHash -LiteralPath $stagedArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    $stagedChecksum = Join-Path $work 'SHA256SUMS.txt'
    "$hash  $archiveName" | Set-Content -LiteralPath $stagedChecksum -Encoding ASCII

    New-Item -ItemType Directory -Path $fullOutput -Force | Out-Null
    # Move without overwrite; publish only the newly generated archive and its checksum.
    [IO.File]::Move($stagedArchive, $archivePath)
    [IO.File]::Move($stagedChecksum, $checksumPath)
    Write-Host "Created: $archivePath"
    Write-Host "SHA-256: $hash"
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
