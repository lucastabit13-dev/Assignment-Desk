param(
    [switch] $Register,
    [switch] $Unregister
)

$ErrorActionPreference = 'Stop'
$settings = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'AssignmentDesk'
$setupAsset = 'AssignmentDesk-Setup.exe'
$checksumAsset = 'SHA256SUMS.txt'
$repositoryPattern = '^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+$'

function Write-UpdateStatus([string] $Message) {
    $null = [IO.Directory]::CreateDirectory($settings)
    $status = '{0:o} {1}' -f [DateTimeOffset]::Now, $Message
    Set-Content -LiteralPath (Join-Path $settings 'update-status.txt') -Value $status -Encoding UTF8
    Write-Host $status
}

function Get-UpdateRepository {
    $installedSource = Join-Path $PSScriptRoot 'UpdateRepository.txt'
    $localSource = Join-Path $settings 'update-repository.txt'
    foreach ($path in $installedSource, $localSource) {
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            $repository = (Get-Content -LiteralPath $path -Raw).Trim()
            if ($repository -notmatch $repositoryPattern) { throw 'The GitHub update source is invalid.' }
            return $repository
        }
    }

    $checkoutFile = Join-Path $settings 'update-checkout.txt'
    if (-not (Test-Path -LiteralPath $checkoutFile -PathType Leaf)) { return }
    $checkout = (Get-Content -LiteralPath $checkoutFile -Raw).Trim()
    if (-not (Test-Path -LiteralPath $checkout -PathType Container)) { return }
    $git = Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue
    if (-not $git) { return }
    $origin = & $git.Source -C $checkout config --local --get remote.origin.url
    if ($LASTEXITCODE -ne 0) { return }
    $match = [regex]::Match([string] $origin, '^(?:https://github\.com/|git@github\.com:|ssh://git@github\.com/)([A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+?)(?:\.git)?/?$', 'IgnoreCase')
    if ($match.Success) {
        $repository = $match.Groups[1].Value
        Set-Content -LiteralPath $localSource -Value $repository -Encoding ASCII
        return $repository
    }
}

function Register-UpdateTask([string] $TaskName, $Identity) {
    $shell = Join-Path $PSHOME 'powershell.exe'
    $arguments = '-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "' + $PSCommandPath + '"'
    $existing = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    if ($existing -and $existing.Actions.Execute -eq $shell -and $existing.Actions.Arguments -eq $arguments) { return }

    $action = New-ScheduledTaskAction -Execute $shell -Argument $arguments
    $logon = New-ScheduledTaskTrigger -AtLogOn -User $Identity.Name
    $interval = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 30)
    $principal = New-ScheduledTaskPrincipal -UserId $Identity.Name -LogonType Interactive -RunLevel Limited
    $options = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 10)
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $logon,$interval -Principal $principal -Settings $options -Force | Out-Null
}

function Get-VerifiedSetup([string] $Directory, [version] $Version) {
    $setup = Join-Path $Directory $setupAsset
    $sum = Join-Path $Directory $checksumAsset
    $checks = @(Get-Content -LiteralPath $sum | Where-Object { $_ -match '^[a-fA-F0-9]{64}  AssignmentDesk-Setup\.exe$' })
    if ($checks.Count -ne 1) { throw 'The release does not have a single installer checksum.' }
    if ((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash -ne $checks[0].Substring(0,64)) {
        throw 'The downloaded installer failed its SHA-256 check.'
    }
    $metadata = [Diagnostics.FileVersionInfo]::GetVersionInfo($setup)
    $number = [version]::new($metadata.FileMajorPart, $metadata.FileMinorPart, $metadata.FileBuildPart, $metadata.FilePrivatePart)
    if ($number -ne $Version -or ([string] $metadata.FileDescription).Trim() -ne 'Assignment Desk Setup') {
        throw 'The installer metadata does not match this release.'
    }
    return $setup
}

function Get-ReleaseVersion([string] $Tag) {
    if ($Tag -notmatch '^v\d+\.\d+\.\d+(?:\.\d+)?$') { return }
    $parsed = [version] $Tag.Substring(1)
    return [version]::new($parsed.Major, $parsed.Minor, $parsed.Build, [Math]::Max(0, $parsed.Revision))
}

function Update-AssignmentDesk([string] $Repository) {
    $app = Join-Path $PSScriptRoot 'AssignmentDesk.exe'
    if (-not (Test-Path -LiteralPath $app -PathType Leaf)) { return }
    if (Get-Process -Name AssignmentDesk -ErrorAction SilentlyContinue) {
        Write-UpdateStatus 'Assignment Desk is open. The updater will try again after it is closed.'
        return
    }

    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $headers = @{ Accept = 'application/vnd.github+json'; 'User-Agent' = 'AssignmentDesk-Updater' }
    $cli = $null
    try {
        $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repository/releases/latest" -Headers $headers -TimeoutSec 20
    } catch {
        if (-not $_.Exception.Response -or [int] $_.Exception.Response.StatusCode -ne 404) { throw }
        $cli = Get-Command gh.exe -CommandType Application -ErrorAction SilentlyContinue
        if (-not $cli) {
            Write-UpdateStatus 'No public release is available yet. Private repositories require a GitHub CLI sign-in.'
            return
        }
        $json = & $cli.Source api "repos/$Repository/releases/latest" 2>$null
        if ($LASTEXITCODE -ne 0) {
            Write-UpdateStatus 'No release could be read. Check Releases or the GitHub CLI sign-in.'
            return
        }
        $release = ($json -join [Environment]::NewLine) | ConvertFrom-Json
    }

    $latest = Get-ReleaseVersion $release.tag_name
    $installed = [version] [Diagnostics.FileVersionInfo]::GetVersionInfo($app).FileVersion
    if ($release.draft -or $release.prerelease -or -not $latest -or $latest -le $installed) {
        Write-UpdateStatus "Assignment Desk $installed is up to date."
        return
    }
    $assetNames = @($release.assets | ForEach-Object { $_.name })
    if ($setupAsset -notin $assetNames -or $checksumAsset -notin $assetNames) {
        throw 'The latest release is missing the installer or its checksum.'
    }

    $directory = Join-Path ([IO.Path]::GetTempPath()) ('assignment-desk-update-' + [Guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory($directory)
    try {
        if ($cli) {
            & $cli.Source release download $release.tag_name --repo $Repository --dir $directory --pattern $setupAsset --pattern $checksumAsset
            if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI could not download the installer package.' }
        } else {
            foreach ($asset in $setupAsset, $checksumAsset) {
                $url = "https://github.com/$Repository/releases/download/$($release.tag_name)/$asset"
                Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 60 -OutFile (Join-Path $directory $asset)
            }
        }

        $setup = Get-VerifiedSetup $directory $latest
        if (Get-Process -Name AssignmentDesk -ErrorAction SilentlyContinue) {
            Write-UpdateStatus 'Assignment Desk reopened. Installation will wait until the next check.'
            return
        }
        $installer = Start-Process -FilePath $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOCLOSEAPPLICATIONS' -WindowStyle Hidden -PassThru -Wait
        if ($installer.ExitCode -ne 0 -or [version] [Diagnostics.FileVersionInfo]::GetVersionInfo($app).FileVersion -ne $latest) {
            throw 'Windows Setup did not finish the update. The updater will retry.'
        }
        Write-UpdateStatus "Installed Assignment Desk $($release.tag_name)."
    } finally {
        foreach ($name in $setupAsset, $checksumAsset) {
            [IO.File]::Delete((Join-Path $directory $name))
        }
        [IO.Directory]::Delete($directory)
    }
}

if ($MyInvocation.InvocationName -eq '.') { return }

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$taskName = 'Assignment Desk Updates (' + $identity.User.Value + ')'
try {
    if ($Register) {
        Register-UpdateTask $taskName $identity
    } elseif ($Unregister) {
        if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
            Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
        }
    } else {
        $repository = Get-UpdateRepository
        if ($repository) {
            Update-AssignmentDesk $repository
        } else {
            Write-UpdateStatus 'Waiting for the Assignment Desk GitHub repository.'
        }
    }
} catch {
    Write-UpdateStatus $_.Exception.Message
    exit 1
}
