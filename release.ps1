# Publish a new version so every installed copy sees the "Update" button.
# Before running: raise the version in AppInfo.cs (Version + the three assembly versions).
# Needs the GitHub CLI (gh), signed in once with:  gh auth login
param([string]$Notes = "")
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$info = Get-Content "$root\AppInfo.cs" -Raw
$version = [regex]::Match($info, 'const string Version = "([^"]+)"').Groups[1].Value
$repo = [regex]::Match($info, 'const string UpdateRepo = "([^"]*)"').Groups[1].Value
if (-not $repo) { throw "Set UpdateRepo in AppInfo.cs first (for example ""yourname/crosshair-overlay"")." }

& "$root\build.ps1"
$setup = "$root\dist\CrosshairOverlay-Setup.exe"
if (-not $Notes) { $Notes = "Crosshair Overlay $version" }

Write-Host "Publishing v$version to $repo ..."
gh release create "v$version" "$setup" --repo $repo --title "v$version" --notes $Notes
if ($LASTEXITCODE) { throw "gh release create failed" }
Write-Host "Done. Installed apps will show 'Update to $version' the next time they check."
