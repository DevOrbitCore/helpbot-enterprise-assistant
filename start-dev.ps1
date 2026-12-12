$ErrorActionPreference = "Stop"

# ==========================================
# PATHS
# ==========================================

$Root = $PSScriptRoot

$ErpBackend = Join-Path $Root "campusdesk-demo\backend"
$HelpBot = Join-Path $Root "helpbot-service"
$Frontend = Join-Path $Root "campusdesk-demo"

$Marker = Join-Path $Root ".dev-setup-complete"

$Processes = @()

# ==========================================
# COMMAND EXECUTION
# ==========================================

function Invoke-Cmd {
    param(
        [string]$Directory,
        [string]$Command
    )

    Write-Host "`n> $Command" -ForegroundColor Gray

    Push-Location $Directory

    try {
        & cmd.exe /d /c $Command

        if ($LASTEXITCODE -ne 0) {
            throw "Command failed: $Command (Exit code: $LASTEXITCODE)"
        }
    }
    finally {
        Pop-Location
    }
}

# ==========================================
# FIRST-TIME SETUP
# ==========================================

function Initialize-Project {

    Write-Host "`nFIRST-TIME PROJECT SETUP" -ForegroundColor Cyan

    if (!(Get-Command python -ErrorAction SilentlyContinue)) {
        throw "Python is not installed or not available in PATH."
    }

    if (!(Get-Command npm -ErrorAction SilentlyContinue)) {
        throw "Node.js / npm is not installed or not available in PATH."
    }

    # ERP BACKEND
    Write-Host "`n[1/3] ERP Backend" -ForegroundColor Yellow

    if (!(Test-Path "$ErpBackend\.venv\Scripts\python.exe")) {
        Invoke-Cmd $ErpBackend "python -m venv .venv"
    }

    if (!(Test-Path "$ErpBackend\.env")) {
        Invoke-Cmd $ErpBackend "copy .env.example .env"
    }

    Invoke-Cmd $ErpBackend ".venv\Scripts\python.exe -m pip install -r requirements.txt"

    # Seed only if database does not exist
    $Database = Join-Path $ErpBackend "data\campusdesk_erp.db"

    if (!(Test-Path $Database)) {
        Invoke-Cmd $ErpBackend ".venv\Scripts\python.exe scripts\seed_erp.py"
    }
    else {
        Write-Host "Existing ERP database found. Skipping seed." -ForegroundColor Green
    }

    # HELPBOT BACKEND
    Write-Host "`n[2/3] HelpBot AI Service" -ForegroundColor Yellow

    if (!(Test-Path "$HelpBot\.venv\Scripts\python.exe")) {
        Invoke-Cmd $HelpBot "python -m venv .venv"
    }

    if (!(Test-Path "$HelpBot\.env")) {
        Invoke-Cmd $HelpBot "copy .env.example .env"
    }

    Invoke-Cmd $HelpBot ".venv\Scripts\python.exe -m pip install -r requirements.txt"

    # FRONTEND
    Write-Host "`n[3/3] CampusDesk Frontend" -ForegroundColor Yellow

    if (!(Test-Path "$Frontend\.env.local")) {
        Invoke-Cmd $Frontend "copy .env.example .env.local"
    }

    if (Test-Path "$Frontend\package-lock.json") {
        Invoke-Cmd $Frontend "npm ci --legacy-peer-deps"
    }
    else {
        Invoke-Cmd $Frontend "npm install --legacy-peer-deps"
    }

    # Marker only after successful setup
    Set-Content -Path $Marker -Value "Setup completed"

    Write-Host "`nInitial setup completed!" -ForegroundColor Green
}

# ==========================================
# VALIDATE SETUP
# ==========================================

function Test-ProjectSetup {

    $RequiredPaths = @(
        "$ErpBackend\.venv\Scripts\python.exe",
        "$HelpBot\.venv\Scripts\python.exe",
        "$ErpBackend\.env",
        "$HelpBot\.env",
        "$Frontend\.env.local",
        "$Frontend\node_modules",
        "$Frontend\package.json"
    )

    foreach ($Path in $RequiredPaths) {
        if (!(Test-Path $Path)) {
            throw "Required file or directory missing: $Path"
        }
    }
}

# ==========================================
# START SERVICES
# ==========================================

function Start-Service {
    param(
        [string]$Name,
        [string]$Directory,
        [string]$Command
    )

    Write-Host "Starting $Name..." -ForegroundColor Cyan

    $Process = Start-Process `
        -FilePath "cmd.exe" `
        -ArgumentList "/d", "/c", $Command `
        -WorkingDirectory $Directory `
        -NoNewWindow `
        -PassThru

    $script:Processes += $Process
}

function Start-AllServices {

    Start-Service `
        -Name "CampusDesk ERP Backend" `
        -Directory $ErpBackend `
        -Command ".venv\Scripts\python.exe scripts\run_erp.py"

    Start-Service `
        -Name "HelpBot AI Service" `
        -Directory $HelpBot `
        -Command ".venv\Scripts\python.exe scripts\run_dev.py"

    Start-Service `
        -Name "CampusDesk Frontend" `
        -Directory $Frontend `
        -Command "npm run dev"

    Write-Host "`nAll services launched." -ForegroundColor Green

    Write-Host "ERP Backend : http://127.0.0.1:8100"
    Write-Host "HelpBot API : http://127.0.0.1:8200"
    Write-Host "Frontend    : http://127.0.0.1:5173"

    Write-Host "`nPress Ctrl+C to stop services." -ForegroundColor Yellow

    while ($true) {
        Start-Sleep -Seconds 2
    }
}

# ==========================================
# MAIN
# ==========================================

try {

    $NeedsSetup = (
        !(Test-Path $Marker) -or
        !(Test-Path "$ErpBackend\.venv\Scripts\python.exe") -or
        !(Test-Path "$HelpBot\.venv\Scripts\python.exe") -or
        !(Test-Path "$Frontend\node_modules") -or
        !(Test-Path "$Frontend\.env.local") -or
        !(Test-Path "$ErpBackend\.env") -or
        !(Test-Path "$HelpBot\.env")
    )

    if ($NeedsSetup) {
        Initialize-Project
    }
    else {
        Write-Host "`nExisting setup detected. Skipping installation and seeding." -ForegroundColor Green
    }

    Test-ProjectSetup

    Start-AllServices

}
catch {
    Write-Host "`nSTARTUP ERROR: $_" -ForegroundColor Red
}
finally {

    Write-Host "`nStopping launched service processes..." -ForegroundColor Yellow

    foreach ($Process in $Processes) {
        if (!$Process.HasExited) {
            & taskkill.exe /PID $Process.Id /T /F 2>$null | Out-Null
        }
    }

    Write-Host "Launcher stopped." -ForegroundColor Green
}