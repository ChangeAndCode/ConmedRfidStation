param(
    [switch]$SkipSeedExport,
    [switch]$SkipInstallerCompile
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$stagingApp = Join-Path $PSScriptRoot "staging\app"
$seedData = Join-Path $stagingApp "seed-data"
$outputDir = Join-Path $PSScriptRoot "output"
$desktopProject = Join-Path $root "conmedRfidDesktop\conmedRfidDesktop.csproj"
$seedProject = Join-Path $root "tools\ProductionSeedTool\ProductionSeedTool.csproj"

Write-Host "== CONMED RFID installer build ==" -ForegroundColor Cyan

if (Test-Path $stagingApp) {
    Remove-Item $stagingApp -Recurse -Force
}
New-Item -ItemType Directory -Path $seedData -Force | Out-Null

Write-Host "Publicando aplicacion desktop (self-contained)..." -ForegroundColor Yellow
dotnet publish $desktopProject `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -o $stagingApp

Write-Host "Publicando herramienta de seed..." -ForegroundColor Yellow
dotnet publish $seedProject `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -o $stagingApp

if (-not $SkipSeedExport) {
    Write-Host "Exportando seed de catalogo desde MongoDB local..." -ForegroundColor Yellow
    try {
        dotnet run --project $seedProject --configuration Release -- export $seedData
        if ($LASTEXITCODE -ne 0) {
            throw "Export devolvio codigo $LASTEXITCODE"
        }
    }
    catch {
        Write-Warning "No se pudo exportar seed desde MongoDB local: $($_.Exception.Message)"
        $existingJson = Get-ChildItem -Path $seedData -Filter "*.json" -ErrorAction SilentlyContinue
        if (-not $existingJson) {
            Write-Warning "No hay archivos seed-data. Ejecute en su PC de desarrollo:"
            Write-Warning "  cd conmedRfidBackend && npm run seed:legacy"
            Write-Warning "  dotnet run --project tools/ProductionSeedTool -- export installer/staging/app/seed-data"
        }
    }
}

$partConfigSeed = Join-Path $seedData "partconfigs.json"
function Test-ProductionSeedCatalog {
    param([string]$DirectoryPath)

    $catalogFile = Join-Path $DirectoryPath "partconfigs.json"
    if (-not (Test-Path $catalogFile)) {
        return $false
    }

    try {
        $documents = Get-Content $catalogFile -Raw | ConvertFrom-Json
        return ($null -ne $documents) -and ($documents.Count -gt 0)
    }
    catch {
        return $false
    }
}

if (-not (Test-ProductionSeedCatalog $seedData)) {
    $goldenSeed = Join-Path $PSScriptRoot "seed-data-golden"
    if (Test-ProductionSeedCatalog $goldenSeed) {
        Write-Warning "El export de MongoDB no produjo catalogo valido. Usando seed-data-golden del repositorio."
        Copy-Item (Join-Path $goldenSeed "*.json") $seedData -Force
    }
    else {
        throw "Seed de catalogo invalido o vacio ($partConfigSeed). Ejecute seed:legacy en MongoDB con datos y vuelva a correr build.ps1."
    }
}

if (-not (Test-ProductionSeedCatalog $seedData)) {
    throw "Seed de catalogo invalido o vacio ($partConfigSeed). Ejecute seed:legacy y vuelva a correr build.ps1."
}

if (-not $SkipInstallerCompile) {
    $isccCandidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1

    if ($null -eq $iscc) {
        Write-Warning "Inno Setup 6 no esta instalado. Staging listo en: $stagingApp"
        Write-Warning "Instale Inno Setup 6 y ejecute: ISCC.exe installer\ConMedRfid.iss"
    }
    else {
        Write-Host "Compilando instalador con Inno Setup..." -ForegroundColor Yellow
        & $iscc (Join-Path $PSScriptRoot "ConMedRfid.iss")
        if ($LASTEXITCODE -ne 0) {
            throw "ISCC fallo con codigo $LASTEXITCODE"
        }
        Write-Host "Instalador generado en: $outputDir\CONMED-RFID-Setup.exe" -ForegroundColor Green
    }
}

Write-Host "Listo." -ForegroundColor Green
