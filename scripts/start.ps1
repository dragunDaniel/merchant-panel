# Starts the panel. payment-orchestrator has to be running, from a folder next to this one.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$envFile = Join-Path $root '.env'
$orchestratorEnvFile = Join-Path (Split-Path $root) 'payment-orchestrator/.env'

if (-not (Test-Path $orchestratorEnvFile)) {
    throw "Could not find $orchestratorEnvFile. Clone payment-orchestrator next to this folder and run its scripts/start.ps1 first."
}
$orchestrator = Get-Content $orchestratorEnvFile -Raw | ConvertFrom-StringData
if (-not $orchestrator.PANEL_JWT_KEY) {
    throw 'This payment-orchestrator is too old for the panel. Update it and run its scripts/start.ps1 first.'
}

function New-Password {
    $bytes = New-Object byte[] 12
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    # The prefix covers the character types that the panel requires in a password.
    'Aa1_' + -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

if (-not (Test-Path $envFile)) {
    @("ADMIN_PASSWORD=$(New-Password)", "OPERATOR_PASSWORD=$(New-Password)") | Set-Content $envFile -Encoding ascii
}
$settings = Get-Content $envFile -Raw | ConvertFrom-StringData

# The panel shares the SQL Server of payment-orchestrator, in a database of its own.
$env:ConnectionStrings__Panel = "Server=127.0.0.1,14333;Database=MerchantPanel;User Id=sa;Password=$($orchestrator.MSSQL_SA_PASSWORD);TrustServerCertificate=True"
$env:PanelJwtKey = $orchestrator.PANEL_JWT_KEY
$env:AdminPassword = $settings.ADMIN_PASSWORD
$env:OperatorPassword = $settings.OPERATOR_PASSWORD
$env:ASPNETCORE_ENVIRONMENT = 'Development'
try {
    Write-Host 'Panel: http://localhost:5200. The users are admin and operator, and their passwords are in the .env file.'
    dotnet run --project (Join-Path $root 'src/MerchantPanel') --no-launch-profile --urls http://localhost:5200
}
finally {
    Remove-Item Env:ConnectionStrings__Panel, Env:PanelJwtKey, Env:AdminPassword, Env:OperatorPassword, Env:ASPNETCORE_ENVIRONMENT
}
