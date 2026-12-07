param(
    [string] $Output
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
    "/win32icon:$(Join-Path $PSScriptRoot 'AssignmentDesk.ico')"
    "/resource:$(Join-Path $PSScriptRoot 'Workflow.txt'),Workflow.txt"
    (Join-Path $PSScriptRoot 'Program.cs')
    (Join-Path $PSScriptRoot 'MainForm.cs')
    (Join-Path $PSScriptRoot 'PresetDialog.cs')
    (Join-Path $PSScriptRoot 'PresetStore.cs')
    (Join-Path $PSScriptRoot 'PaperControls.cs')
    (Join-Path $PSScriptRoot 'CodexBackend.cs')
)

try {
    & $compiler @arguments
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
            throw "$release is already archived. Set a new release version in Program.cs or use -Output for a test build."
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
    [IO.Directory]::Delete($buildDirectory)
}
