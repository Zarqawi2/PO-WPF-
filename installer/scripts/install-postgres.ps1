param(
    [string]$BundledInstallerPath = "",
    [string]$AdminPassword = "postgres"
)

$ErrorActionPreference = "Stop"

function Start-PostgresServiceIfAvailable {
    $service = Get-Service | Where-Object { $_.Name -like 'postgresql*' } | Select-Object -First 1
    if ($null -ne $service) {
        if ($service.Status -ne 'Running') {
            Start-Service -Name $service.Name
        }

        return $true
    }

    return $false
}

if (Start-PostgresServiceIfAvailable) {
    Write-Host "PostgreSQL service is already available."
    exit 0
}

if ($BundledInstallerPath -and (Test-Path $BundledInstallerPath)) {
    Write-Host "Running bundled PostgreSQL installer..."
    $args = "--mode unattended --unattendedmodeui none --superpassword `"$AdminPassword`" --servicepassword `"$AdminPassword`""
    $process = Start-Process -FilePath $BundledInstallerPath -ArgumentList $args -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        exit $process.ExitCode
    }
}
elseif (Get-Command winget -ErrorAction SilentlyContinue) {
    Write-Host "Installing PostgreSQL through winget..."
    winget install --id PostgreSQL.PostgreSQL.16 -e --silent --accept-package-agreements --accept-source-agreements
}
else {
    Write-Error "No bundled installer and winget is unavailable."
}

Start-Sleep -Seconds 2
if (Start-PostgresServiceIfAvailable) {
    Write-Host "PostgreSQL service started successfully."
    exit 0
}

Write-Error "PostgreSQL service not found after setup."
