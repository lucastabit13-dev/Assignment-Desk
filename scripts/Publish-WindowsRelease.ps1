param(
    [Parameter(Mandatory)][string] $Repository,
    [Parameter(Mandatory)][ValidatePattern('^v\d+\.\d+\.\d+$')][string] $Tag,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string] $Commit,
    [Parameter(Mandatory)][string] $PackageDirectory
)

$ErrorActionPreference = 'Stop'

function Invoke-GitHub([string[]] $CommandArguments) {
    & gh @CommandArguments
    if ($LASTEXITCODE -ne 0) { throw "GitHub CLI $($CommandArguments[0]) failed with exit code $LASTEXITCODE." }
}

$assetNames = 'AssignmentDesk-Setup.exe','AssignmentDesk-Portable.exe','SHA256SUMS.txt'
$assets = foreach ($name in $assetNames) {
    (Resolve-Path -LiteralPath (Join-Path $PackageDirectory $name)).Path
}
$tagRefs = Invoke-GitHub @('api', "repos/$Repository/git/matching-refs/tags/$Tag", '--jq', '.[].ref')
$tagExists = $tagRefs -contains "refs/tags/$Tag"
if ($tagExists) {
    $tagCommit = Invoke-GitHub @('api', "repos/$Repository/commits/$Tag", '--jq', '.sha')
    if ($tagCommit -ne $Commit) { throw "$Tag already points to another commit." }
}

$releases = @(Invoke-GitHub @('api', "repos/$Repository/releases?per_page=100", '--paginate', '--jq', '.[] | @json') |
    ForEach-Object { $_ | ConvertFrom-Json })
$existing = $releases | Where-Object tag_name -eq $Tag | Select-Object -First 1
if ($existing -and -not $existing.draft) {
    $publishedNames = @($existing.assets | ForEach-Object { $_.name })
    if (-not $tagExists -or ($assetNames | Where-Object { $_ -notin $publishedNames })) {
        throw "$Tag already has a published release that does not match the automatic package."
    }
    Write-Host "$Tag is already published for this commit."
    return
}

$number = [version] $Tag.Substring(1)
$newerRelease = $releases | Where-Object {
    $other = $null
    -not $_.draft -and -not $_.prerelease -and [version]::TryParse($_.tag_name.TrimStart('v'), [ref] $other) -and $other -gt $number
} | Select-Object -First 1
$latestMode = if ($newerRelease) { '--latest=false' } else { '--latest' }

if ($existing) {
    if ($existing.target_commitish -ne $Commit -and -not $tagExists) {
        throw "$Tag already has a draft for another commit."
    }
    Invoke-GitHub (@('release','upload',$Tag) + $assets + @('--repo',$Repository,'--clobber'))
    Invoke-GitHub @('release','edit',$Tag,'--repo',$Repository,'--draft=false',$latestMode)
} else {
    Invoke-GitHub (@('release','create',$Tag) + $assets + @('--repo',$Repository,'--target',$Commit,
        '--generate-notes','--title',"Assignment Desk $Tag",$latestMode))
}
