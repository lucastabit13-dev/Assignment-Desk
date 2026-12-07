param(
    [ValidatePattern('^v\d+\.\d+\.\d+(?:\.\d+)?$')]
    [string] $Version,
    [string] $PortablePath,
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+$')]
    [string] $UpdateRepository,
    [switch] $StableAssetNames,
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'Installers'),
    [string] $CompilerPath = $env:INNO_SETUP_COMPILER
)

$ErrorActionPreference = 'Stop'

function Format-ReleaseTag([version] $Number) {
    'v' + $Number.ToString($(if ($Number.Revision -gt 0) { 4 } else { 3 }))
}

if (-not $Version -and -not $PortablePath) {
    $program = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src\AssemblyVersion.cs') -Raw
    $assemblyVersion = [regex]::Match($program, 'AssemblyVersion\("([\d.]+)"\)').Groups[1].Value
    $fileVersion = [regex]::Match($program, 'AssemblyFileVersion\("([\d.]+)"\)').Groups[1].Value
    if (-not $fileVersion -or $fileVersion -ne $assemblyVersion) {
        throw 'Set matching AssemblyVersion and AssemblyFileVersion values in src\AssemblyVersion.cs.'
    }
    $Version = Format-ReleaseTag ([version] $fileVersion)
}

$portable = if ($PortablePath) { $PortablePath } else { Join-Path $PSScriptRoot "Versions\$Version\AssignmentDesk.exe" }
if (-not (Test-Path -LiteralPath $portable -PathType Leaf)) {
    throw "Portable build is missing at $portable. Run Build.ps1 first or pass the path to a built EXE."
}
$portable = (Resolve-Path -LiteralPath $portable).Path
$portableVersion = [version] [Diagnostics.FileVersionInfo]::GetVersionInfo($portable).FileVersion
if (-not $Version) { $Version = Format-ReleaseTag $portableVersion }
if ((Format-ReleaseTag $portableVersion) -ne $Version -or
    [Reflection.AssemblyName]::GetAssemblyName($portable).Version -ne $portableVersion) {
    throw "The portable EXE does not match $Version."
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
$suffix = if ($StableAssetNames) { '' } else { "-$Version" }
$setupName = "AssignmentDesk-Setup$suffix.exe"
$portableName = "AssignmentDesk-Portable$suffix.exe"
$checksumName = 'SHA256SUMS.txt'
$repositoryFile = Join-Path $staging 'UpdateRepository.txt'
try {
    $definition = Join-Path $PSScriptRoot 'installer\AssignmentDesk.iss'
    $compilerArgs = @('/Q', "/O$staging", "/F$([IO.Path]::GetFileNameWithoutExtension($setupName))",
        "/DReleaseVersion=$($Version.Substring(1))", "/DAppBinary=$portable")
    if ($UpdateRepository) {
        [IO.File]::WriteAllText($repositoryFile, $UpdateRepository)
        $compilerArgs += "/DUpdateRepositoryFile=$repositoryFile"
    }
    & $CompilerPath @compilerArgs $definition | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE."
    }

    [IO.File]::Copy($portable, (Join-Path $staging $portableName))
    $checksums = foreach ($name in $setupName, $portableName) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $staging $name) -Algorithm SHA256).Hash
        '{0}  {1}' -f $hash.ToLowerInvariant(), $name
    }
    [IO.File]::WriteAllLines((Join-Path $staging $checksumName), [string[]] $checksums, [Text.Encoding]::ASCII)
    [IO.File]::Delete($repositoryFile)
    [IO.Directory]::Move($staging, $releaseDirectory)
    Get-Item -LiteralPath (Join-Path $releaseDirectory $setupName)
} finally {
    if ([IO.Directory]::Exists($staging)) {
        [IO.File]::Delete($repositoryFile)
        foreach ($name in $setupName, $portableName, $checksumName) {
            [IO.File]::Delete((Join-Path $staging $name))
        }
        [IO.Directory]::Delete($staging)
    }
}
