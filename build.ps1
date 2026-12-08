# build.ps1 - Compila AulaSocdSwitcher.exe (standalone, zero dependencias externas no Windows 10/11)
param(
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
if (-not $OutDir) { $OutDir = Join-Path $PSScriptRoot "dist" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$outExe = Join-Path $OutDir "AulaSocdSwitcher.exe"
$srcDir = Join-Path $PSScriptRoot "src"
$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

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

if ($dotnetOk) {
    Write-Host "Compilando com dotnet SDK (net48)..." -ForegroundColor Cyan
    & $dotnet.Source build (Join-Path $srcDir "AulaSocdSwitcher.csproj") -c Release -o $OutDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet build (exit $LASTEXITCODE)" }
} else {
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $csc)) {
        throw "Nem dotnet SDK nem csc.exe (.NET Framework 4.x) encontrados."
    }
    Write-Host "Compilando com csc.exe (.NET Framework 4.x)..." -ForegroundColor Cyan
    $args = @(
        "/nologo",
        "/target:winexe",
        "/optimize+",
        "/platform:anycpu",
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

$fi = Get-Item $outExe
$hash = (Get-FileHash -Path $outExe -Algorithm SHA256).Hash
Write-Host ("OK! Gerado: {0} ({1:N1} KB)" -f $fi.FullName, ($fi.Length / 1KB)) -ForegroundColor Green
Write-Host ("SHA256: {0}" -f $hash) -ForegroundColor Gray
