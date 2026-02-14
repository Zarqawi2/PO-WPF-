param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Version = "1.0.0",
    [string]$PostgresInstallerPath = "",
    [string]$WixVersion = "5.0.2"
)

$ErrorActionPreference = "Stop"

function Invoke-External {
    param(
        [Parameter(Mandatory = $true)]
        [string]$FilePath,
        [Parameter(Mandatory = $false)]
        [string[]]$Arguments
    )

    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed: $FilePath $($Arguments -join ' ')"
    }
}

$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$publishDir = Join-Path $root "artifacts\publish"
$installerDir = Join-Path $root "artifacts\installer"
$appIconPath = Join-Path $root "POManager.Wpf\Assets\app.ico"

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
if (Test-Path $installerDir) { Remove-Item $installerDir -Recurse -Force }

New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
New-Item -ItemType Directory -Path $installerDir -Force | Out-Null

Write-Host "Publishing WPF app..."
Invoke-External -FilePath "dotnet" -Arguments @(
    "publish",
    "$root\POManager.Wpf\POManager.Wpf.csproj",
    "-c", $Configuration,
    "-r", $Runtime,
    "--self-contained", "true",
    "/p:PublishReadyToRun=true",
    "/p:PublishSingleFile=false",
    "-o", "$publishDir"
)

Write-Host "Ensuring WiX tool..."
if (-not (Get-Command wix -ErrorAction SilentlyContinue)) {
    Invoke-External -FilePath "dotnet" -Arguments @("tool", "install", "--global", "wix", "--version", $WixVersion)
}

Write-Host "Adding WiX UI extension..."
Invoke-External -FilePath "wix" -Arguments @("extension", "add", "-g", "WixToolset.UI.wixext/$WixVersion")

Write-Host "Building MSI..."
Invoke-External -FilePath "wix" -Arguments @(
    "build",
    "$root\installer\wix\Product.wxs",
    "-ext", "WixToolset.UI.wixext",
    "-d", "PublishDir=$publishDir",
    "-d", "IconPath=$appIconPath",
    "-d", "AppVersion=$Version",
    "-o", "$installerDir\POManager-$Version.msi"
)

if ($PostgresInstallerPath -and (Test-Path $PostgresInstallerPath)) {
    Invoke-External -FilePath "wix" -Arguments @("extension", "add", "-g", "WixToolset.Bal.wixext/$WixVersion")
    $balExtensionDll = Join-Path $env:USERPROFILE ".wix\extensions\WixToolset.Bal.wixext\$WixVersion\wixext5\WixToolset.BootstrapperApplications.wixext.dll"
    $balExtensionArg = if (Test-Path $balExtensionDll) { $balExtensionDll } else { "WixToolset.Bal.wixext" }

    Write-Host "Building bootstrapper EXE..."
    Invoke-External -FilePath "wix" -Arguments @(
        "build",
        "$root\installer\wix\Bundle.wxs",
        "-ext", $balExtensionArg,
        "-d", "MsiPath=$installerDir\POManager-$Version.msi",
        "-d", "PostgresInstallerPath=$PostgresInstallerPath",
        "-d", "AppVersion=$Version",
        "-o", "$installerDir\POManager-$Version-Setup.exe"
    )
}

Write-Host "Installer output generated at $installerDir"
