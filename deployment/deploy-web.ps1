<#
Deploy the web build to the live site in one go. Replaces copying files and clicking in GitHub Desktop.

  .\deployment\deploy-web.ps1              ship the build that is already in WebBuild\
  .\deployment\deploy-web.ps1 -Build       run the story test and a new web build first (Unity must be open)
  .\deployment\deploy-web.ps1 -DryRun      check everything, change nothing

It stops if the story test did not pass, the build failed, or the site folder has other changes.
Pushes ONLY to the personal site repo (DenniXDReal/nyp-cloud-game). Never touches the team repo.
#>
[CmdletBinding()]
param(
    [string]$Site,
    [string]$Message = 'Update web build',
    [string]$LiveUrl = 'https://dennixdreal.github.io/nyp-cloud-game',
    [string]$ExpectedRemote = 'DenniXDReal/nyp-cloud-game',
    [int]$LiveTimeoutSec = 600,
    [switch]$Build,
    [switch]$SkipStoryTest,
    [switch]$SkipLiveCheck,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
if (-not $Site) { $Site = Join-Path (Split-Path $project -Parent) 'nyp-cloud-game' }
$files = 'WebBuild.data.unityweb', 'WebBuild.framework.js.unityweb', 'WebBuild.wasm.unityweb', 'WebBuild.loader.js'
$out = Join-Path (Join-Path $project 'WebBuild') 'Build'

function Step($t) { Write-Host "== $t" -ForegroundColor Cyan }
function RepoGit {
    # git writes progress to stderr, which Windows PowerShell would treat as an error
    $ErrorActionPreference = 'Continue'
    $o = & git -C $Site @args 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed:`n$($o -join "`n")" }
    $o
}
function Request($name, $text, $done, $minutes) {
    $status = Join-Path $project "$name.status"
    if (Test-Path $status) { Clear-Content $status }
    [IO.File]::WriteAllText((Join-Path $project "$name.request"), $text)
    Write-Host "   waiting for Unity ($name) - click the Unity window if nothing happens"
    $end = (Get-Date).AddMinutes($minutes)
    while ((Get-Date) -lt $end) {
        Start-Sleep 2
        $s = if (Test-Path $status) { Get-Content $status -Raw } else { '' }
        if ($s -match $done) { return }
    }
    throw "$name did not finish in $minutes minutes."
}

if ($Build) {
    if ($DryRun) { throw 'Use -Build or -DryRun, not both.' }
    if (-not $SkipStoryTest) { Step 'Story test'; Request 'StoryTest' 'run' 'PASSED|FAILED' 20 }
}

if (-not $SkipStoryTest) {
    Step 'Checking the story test'
    $f = Join-Path $project 'StoryTest.status'
    $first = if (Test-Path $f) { Get-Content $f -TotalCount 1 } else { 'no StoryTest.status found' }
    if ($first -notmatch 'PASSED \d+ ok, 0 failed') { throw "Story test has not passed: $first" }
    Write-Host "   $first"
}
if ($Build) { Step 'Web build'; Request 'WebBuild' 'official' 'SUCCEEDED|FAILED' 30 }

Step 'Checking the build'
$f = Join-Path $project 'WebBuild.status'
$first = if (Test-Path $f) { Get-Content $f -TotalCount 1 } else { 'no WebBuild.status found' }
if ($first -notmatch 'SUCCEEDED') { throw "The last web build did not succeed: $first" }
Write-Host "   $first"
foreach ($n in $files) {
    $p = Join-Path $out $n
    if (-not (Test-Path $p) -or (Get-Item $p).Length -lt 1000) { throw "Missing or empty build file: $p" }
}

Step 'Checking the site folder'
if (-not (Test-Path (Join-Path $Site '.git'))) { throw "Not a git folder: $Site (use -Site to point at nyp-cloud-game)" }
$remote = RepoGit remote get-url origin
if ($remote -notlike "*$ExpectedRemote*") { throw "Wrong repo: $remote. This script only pushes to $ExpectedRemote." }
$branch = RepoGit rev-parse --abbrev-ref HEAD
if ($branch -ne 'main') { throw "The site folder is on '$branch', not main." }
$dirty = RepoGit status --porcelain
if ($dirty) { throw "The site folder has changes that are not committed:`n$($dirty -join "`n")" }

# next version: today's date + a letter, one after the last one used today
$versionFile = Join-Path $Site 'version.txt'
if (-not $DryRun) { RepoGit pull --ff-only origin main | Out-Null }
$old = (Get-Content $versionFile -Raw).Trim()
$today = (Get-Date).ToString('yyyyMMdd')
$letter = 'a'
if ($old -cmatch "^$today([a-z])$") {
    if ($Matches[1] -ceq 'z') { throw "Version letters for $today are used up." }
    $letter = [string][char]([int][char]$Matches[1] + 1)
}
$new = "$today$letter"
$indexFile = Join-Path $Site 'index.html'
$html = [IO.File]::ReadAllText($indexFile)
$pattern = 'var BUILD_VER = "[^"]*";'
if ([regex]::Matches($html, $pattern).Count -ne 1) { throw 'Expected exactly one BUILD_VER line in index.html.' }
Step "Version $old -> $new"
if ($DryRun) { Write-Host 'Dry run: everything checks out, nothing was changed.' -ForegroundColor Green; return }

$utf8 = New-Object Text.UTF8Encoding $false
foreach ($n in $files) { Copy-Item (Join-Path $out $n) (Join-Path (Join-Path $Site 'Build') $n) -Force }
[IO.File]::WriteAllText($indexFile, [regex]::Replace($html, $pattern, "var BUILD_VER = `"$new`";"), $utf8)
[IO.File]::WriteAllText($versionFile, "$new`n", $utf8)

Step 'Commit and push'
RepoGit add Build index.html version.txt | Out-Null
RepoGit commit -m "$Message ($new)" | Out-Null
RepoGit push origin main | Out-Null

if ($SkipLiveCheck) { Write-Host "Pushed $new (live check skipped)." -ForegroundColor Green; return }
Step 'Waiting for GitHub Pages'
$end = (Get-Date).AddSeconds($LiveTimeoutSec)
while ((Get-Date) -lt $end) {
    try {
        $live = "$((Invoke-WebRequest "$LiveUrl/version.txt?t=$((Get-Date).Ticks)" -UseBasicParsing -TimeoutSec 15).Content)".Trim()
        if ($live -eq $new) { Write-Host "LIVE: $new  $LiveUrl/" -ForegroundColor Green; return }
    } catch { }
    Start-Sleep 10
}
throw "Pushed $new, but the live site had not updated after $LiveTimeoutSec seconds. Check the Actions tab on GitHub."
