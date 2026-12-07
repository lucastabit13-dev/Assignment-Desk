param(
    [string] $Output,
    [version] $ReleaseVersion
)

$ErrorActionPreference = 'Stop'
$compiler = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe')
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

if (-not $compiler) {
    throw 'The .NET Framework 4.x C# compiler is required.'
}

$hasOutput = $PSBoundParameters.ContainsKey('Output')
$exeName = 'AssignmentDesk.exe'
if ($hasOutput) {
    $fullOutput = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
    $exeName = [IO.Path]::GetFileName($fullOutput)
    if (-not $exeName) {
        throw 'Provide a file path for -Output.'
    }
}

$buildId = [Guid]::NewGuid().ToString('N')
$buildDirectory = Join-Path ([IO.Path]::GetTempPath()) "assignment-desk-build-$buildId"
$null = [IO.Directory]::CreateDirectory($buildDirectory)
$builtExe = Join-Path $buildDirectory $exeName
$source = Join-Path $PSScriptRoot 'src'
$versionSource = Join-Path $source 'AssemblyVersion.cs'
$generatedVersion = Join-Path $buildDirectory 'AssemblyVersion.cs'

$arguments = @(
    '/nologo'
    '/target:winexe'
    '/platform:anycpu'
    '/optimize+'
    '/codepage:65001'
    '/r:System.Drawing.dll'
    '/r:System.Windows.Forms.dll'
    '/r:System.Web.Extensions.dll'
    "/out:$builtExe"
    "/win32icon:$(Join-Path $source 'AssignmentDesk.ico')"
    "/resource:$(Join-Path $PSScriptRoot 'Workflow.txt'),Workflow.txt"
    (Join-Path $source 'Program.cs')
    (Join-Path $source 'MainForm.cs')
    (Join-Path $source 'PresetDialog.cs')
    (Join-Path $source 'PresetStore.cs')
    (Join-Path $source 'PaperControls.cs')
    (Join-Path $source 'CodexBackend.cs')
)

try {
    if ($ReleaseVersion) {
        if ($ReleaseVersion.Build -lt 0) { throw 'Provide a release version such as 1.4.2 or 1.4.2.0.' }
        $number = [version]::new($ReleaseVersion.Major, $ReleaseVersion.Minor, $ReleaseVersion.Build,
            [Math]::Max(0, $ReleaseVersion.Revision))
        [IO.File]::WriteAllLines($generatedVersion, @(
            'using System.Reflection;'
            "[assembly: AssemblyVersion(""$number"")]"
            "[assembly: AssemblyFileVersion(""$number"")]"
        ))
        $versionSource = $generatedVersion
    }
    & $compiler @arguments $versionSource
    if ($LASTEXITCODE -ne 0) {
        throw "The build failed with exit code $LASTEXITCODE."
    }

    if (-not $hasOutput) {
        $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($builtExe)
        $release = 'v{0}.{1}.{2}' -f $version.FileMajorPart, $version.FileMinorPart, $version.FileBuildPart
        if ($version.FilePrivatePart -gt 0) {
            $release += ".$($version.FilePrivatePart)"
        }
        $fullOutput = Join-Path $PSScriptRoot "Versions\$release\$exeName"
        if (Test-Path -LiteralPath $fullOutput) {
            throw "$release is already archived. Set -ReleaseVersion to build another version, or use -Output for a test build."
        }
    }

    $outputDirectory = Split-Path -Parent $fullOutput
    $null = [IO.Directory]::CreateDirectory($outputDirectory)
    $pendingExe = Join-Path $outputDirectory ".assignment-desk-build-$buildId.tmp"
    try {
        [IO.File]::Copy($builtExe, $pendingExe, $false)
        if ($hasOutput -and [IO.File]::Exists($fullOutput)) {
            [IO.File]::Replace($pendingExe, $fullOutput, [NullString]::Value)
        } else {
            [IO.File]::Move($pendingExe, $fullOutput)
        }
    } finally {
        [IO.File]::Delete($pendingExe)
    }

    Get-Item -LiteralPath $fullOutput
} finally {
    [IO.File]::Delete($builtExe)
    [IO.File]::Delete($generatedVersion)
    [IO.Directory]::Delete($buildDirectory)
}
