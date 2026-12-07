param(
    [ValidatePattern('^v\d+\.\d+\.\d+(?:\.\d+)?$')]
    [string] $Version,
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'Installers'),
    [string] $CompilerPath = $env:INNO_SETUP_COMPILER
)

$ErrorActionPreference = 'Stop'

function Format-ReleaseTag([version] $Number) {
    'v' + $Number.ToString($(if ($Number.Revision -gt 0) { 4 } else { 3 }))
}

if (-not $Version) {
    $program = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Program.cs') -Raw
    $assemblyVersion = [regex]::Match($program, 'AssemblyVersion\("([\d.]+)"\)').Groups[1].Value
    $fileVersion = [regex]::Match($program, 'AssemblyFileVersion\("([\d.]+)"\)').Groups[1].Value
    if (-not $fileVersion -or $fileVersion -ne $assemblyVersion) {
        throw 'Set matching AssemblyVersion and AssemblyFileVersion values in Program.cs.'
    }
    $Version = Format-ReleaseTag ([version] $fileVersion)
}

$portable = Join-Path $PSScriptRoot "Versions\$Version\AssignmentDesk.exe"
if (-not (Test-Path -LiteralPath $portable -PathType Leaf)) {
    throw "Portable build $Version is missing. Run Build.ps1 to archive the current version first."
}
$portableVersion = [version] [Diagnostics.FileVersionInfo]::GetVersionInfo($portable).FileVersion
if ((Format-ReleaseTag $portableVersion) -ne $Version -or
    [Reflection.AssemblyName]::GetAssemblyName($portable).Version -ne $portableVersion) {
    throw "The EXE under Versions\$Version has a mismatched version."
}

if (-not $CompilerPath) {
    $inPath = Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue
    $compilerLocations = @(
        $inPath.Source
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $CompilerPath = $compilerLocations |
        Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } |
        Select-Object -First 1
}
if (-not $CompilerPath -or -not (Test-Path -LiteralPath $CompilerPath -PathType Leaf)) {
    throw 'Install Inno Setup 6 or pass -CompilerPath with the full path to ISCC.exe.'
}
$CompilerPath = (Resolve-Path -LiteralPath $CompilerPath).Path

$outputRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$releaseDirectory = Join-Path $outputRoot $Version
if (Test-Path -LiteralPath $releaseDirectory) {
    throw "The installer package already exists at $releaseDirectory. Use a separate -OutputDirectory to rebuild it."
}

$staging = Join-Path $outputRoot ('.package-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($staging)
$setupName = "AssignmentDesk-Setup-$Version.exe"
$portableName = "AssignmentDesk-Portable-$Version.exe"
$checksumName = 'SHA256SUMS.txt'
try {
    $definition = Join-Path $PSScriptRoot 'installer\AssignmentDesk.iss'
    & $CompilerPath /Q "/O$staging" "/DReleaseVersion=$($Version.Substring(1))" "/DAppBinary=$portable" $definition |
        Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE."
    }

    [IO.File]::Copy($portable, (Join-Path $staging $portableName))
    $checksums = foreach ($name in $setupName, $portableName) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $staging $name) -Algorithm SHA256).Hash
        '{0}  {1}' -f $hash.ToLowerInvariant(), $name
    }
    [IO.File]::WriteAllLines((Join-Path $staging $checksumName), [string[]] $checksums, [Text.Encoding]::ASCII)
    [IO.Directory]::Move($staging, $releaseDirectory)
    Get-Item -LiteralPath (Join-Path $releaseDirectory $setupName)
} finally {
    if ([IO.Directory]::Exists($staging)) {
        foreach ($name in $setupName, $portableName, $checksumName) {
            [IO.File]::Delete((Join-Path $staging $name))
        }
        [IO.Directory]::Delete($staging)
    }
}
