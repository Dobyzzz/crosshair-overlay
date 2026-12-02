$ErrorActionPreference = "Stop"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root = $PSScriptRoot
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null

# 1) generate the app icon (all sizes) from Logo.cs
$tool = Join-Path $env:TEMP "CrosshairOverlay-iconbuilder.exe"
& $csc /nologo /target:exe /out:"$tool" /r:System.Drawing.dll "$root\Logo.cs" "$root\IconBuilder.cs"
if ($LASTEXITCODE) { throw "icon builder failed" }
& $tool "$root\CrosshairOverlay.ico" "$root\logo_preview.png" | Out-Null

$common = @("$root\AppInfo.cs", "$root\CrosshairOverlay.cs", "$root\Logo.cs", "$root\Controls.cs", "$root\Grid.cs")

# 2) the app
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:"$root\CrosshairOverlay.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/win32icon:$root\CrosshairOverlay.ico" `
    "/resource:$root\CrosshairOverlay.ico,app.ico" `
    "/resource:$root\presets.tsv,presets.tsv" `
    /r:System.Web.Extensions.dll `
    $common "$root\Updater.cs" "$root\MainForm.cs"
if ($LASTEXITCODE) { throw "app build failed" }

# 3) the installer, with the app embedded inside it
& $csc /nologo /nowarn:649 /target:winexe /optimize+ /codepage:65001 /out:"$dist\CrosshairOverlay-Setup.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/win32icon:$root\CrosshairOverlay.ico" `
    "/resource:$root\CrosshairOverlay.ico,app.ico" `
    "/resource:$root\CrosshairOverlay.exe,payload.exe" `
    $common "$root\Setup.cs"
if ($LASTEXITCODE) { throw "installer build failed" }

Write-Host "Built: $root\CrosshairOverlay.exe"
Write-Host "Built: $dist\CrosshairOverlay-Setup.exe"
