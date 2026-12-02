param([switch]$Browser)
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed (exit $LASTEXITCODE)." }
}
New-Item -ItemType Directory -Force ".tools" | Out-Null
$sdkVersion = (Get-Content global.json -Raw | ConvertFrom-Json).sdk.version
$localDotnet = Join-Path (Get-Location) ".tools/dotnet"
if (Test-Path (Join-Path $localDotnet "dotnet.exe")) {
    $env:DOTNET_ROOT = $localDotnet
    $env:PATH = "$localDotnet;$env:PATH"
}
$usableSdk = $false
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    & dotnet --version
    $usableSdk = $LASTEXITCODE -eq 0
}
if (-not $usableSdk) {
    Invoke-WebRequest "https://dot.net/v1/dotnet-install.ps1" -OutFile ".tools/dotnet-install.ps1"
    & ".tools/dotnet-install.ps1" -Version $sdkVersion -InstallDir $localDotnet
    if (-not $?) { throw "SDK installation failed." }
    $env:DOTNET_ROOT = $localDotnet
    $env:PATH = "$localDotnet;$env:PATH"
}
Invoke-Checked "dotnet" @("--info")
Invoke-Checked "dotnet" @("tool", "restore")
Get-ChildItem src,tests,examples,tools -Filter *.csproj -Recurse | ForEach-Object {
    Invoke-Checked "dotnet" @("restore", $_.FullName)
}
Invoke-Checked "dotnet" @("run", "--project", "tools/BenchForge.Checks/BenchForge.Checks.csproj", "-c", "Release", "--", "requirements")
Invoke-Checked "dotnet" @("run", "--project", "tools/BenchForge.Checks/BenchForge.Checks.csproj", "-c", "Release", "--", "strictdoc", "--output", "build/requirements/index.html")
Invoke-Checked "dotnet" @("run", "--project", "tools/BenchForge.Checks/BenchForge.Checks.csproj", "-c", "Release", "--", "scoreboard")
if ($Browser) {
    Invoke-Checked "dotnet" @("run", "--project", "tools/BenchForge.BrowserSetup", "--", "install", "chromium")
}
Write-Host "Zero-Python setup complete. Run dotnet commands in this session, or use .tools/dotnet/dotnet.exe."
