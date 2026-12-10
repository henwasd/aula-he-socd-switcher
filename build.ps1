# build.ps1 - Compila AulaSocdSwitcher.exe (portatil) e AulaSocdSwitcher-Setup.exe (instalador Windows)
param(
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
if (-not $OutDir) { $OutDir = Join-Path $PSScriptRoot "dist" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$outExe = Join-Path $OutDir "AulaSocdSwitcher.exe"
$setupExe = Join-Path $OutDir "AulaSocdSwitcher-Setup.exe"
$srcDir = Join-Path $PSScriptRoot "src"
$installerSrc = Join-Path (Join-Path $PSScriptRoot "installer") "SetupProgram.cs"
$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" -Recurse | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } | ForEach-Object { $_.FullName }

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnetOk = $false
if ($dotnet) {
    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $null = & $dotnet.Source --version 2>$null
        if ($LASTEXITCODE -eq 0) { $dotnetOk = $true }
    } catch {}
    $ErrorActionPreference = $prev
}

# 1. Compila AulaSocdSwitcher.exe
if ($dotnetOk) {
    Write-Host "Compilando AulaSocdSwitcher.exe com dotnet SDK (net48)..." -ForegroundColor Cyan
    & $dotnet.Source build (Join-Path $srcDir "AulaSocdSwitcher.csproj") -c Release -o $OutDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet build (exit $LASTEXITCODE)" }
} else {
    if (-not (Test-Path $csc)) {
        throw "Nem dotnet SDK nem csc.exe (.NET Framework 4.x) encontrados."
    }
    Write-Host "Compilando AulaSocdSwitcher.exe com csc.exe (.NET Framework 4.x)..." -ForegroundColor Cyan
    $args = @(
        "/nologo",
        "/target:winexe",
        "/optimize+",
        "/platform:anycpu",
        "/codepage:65001",
        "/out:$outExe",
        "/r:System.dll",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.Web.Extensions.dll"
    ) + $sources
    & $csc @args
    if ($LASTEXITCODE -ne 0) { throw "Falha no csc.exe (exit $LASTEXITCODE)" }
}

if (-not (Test-Path $outExe)) {
    throw "Executavel nao foi gerado em $outExe"
}

# 2. Compila o instalador AulaSocdSwitcher-Setup.exe com o app embutido
if (Test-Path $installerSrc) {
    if (-not (Test-Path $csc)) {
        throw "csc.exe (.NET Framework 4.x) necessario para compilar o instalador."
    }
    Write-Host "Compilando instalador AulaSocdSwitcher-Setup.exe..." -ForegroundColor Cyan
    $setupArgs = @(
        "/nologo",
        "/target:winexe",
        "/optimize+",
        "/platform:anycpu",
        "/codepage:65001",
        "/out:$setupExe",
        "/resource:$outExe,AulaSocdSwitcher.exe",
        "/r:System.dll",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll",
        $installerSrc
    )
    & $csc @setupArgs
    if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar instalador (exit $LASTEXITCODE)" }
}

foreach ($f in @($outExe, $setupExe)) {
    if (Test-Path $f) {
        $fi = Get-Item $f
        $hash = (Get-FileHash -Path $f -Algorithm SHA256).Hash
        Write-Host ("OK! {0} ({1:N1} KB)  SHA256={2}" -f $fi.Name, ($fi.Length / 1KB), $hash) -ForegroundColor Green
    }
}
