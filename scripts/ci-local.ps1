# Ejecuta en tu PC los mismos pasos que el pipeline de GitHub Actions
# y muestra los números que pide la Ficha de indicadores.
# Uso (desde la carpeta del proyecto):  powershell -ExecutionPolicy Bypass -File scripts\ci-local.ps1
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
Remove-Item -Recurse -Force TestResults, coveragereport -ErrorAction SilentlyContinue

$reloj = [Diagnostics.Stopwatch]::StartNew()
dotnet restore PizzeriaSistema.slnx
dotnet build PizzeriaSistema.slnx --no-restore --configuration Release
dotnet test PizzeriaSistema.slnx --no-build --configuration Release --collect:"XPlat Code Coverage" --results-directory ./TestResults
$resultadoPruebas = $LASTEXITCODE

if (-not (Get-Command reportgenerator -ErrorAction SilentlyContinue)) {
    dotnet tool install -g dotnet-reportgenerator-globaltool
    $env:PATH += ";$env:USERPROFILE\.dotnet\tools"
}
reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:"coveragereport" -reporttypes:"Html;TextSummary"
$reloj.Stop()

Write-Host ""
Write-Host "===== Summary.txt =====" -ForegroundColor Cyan
Get-Content coveragereport/Summary.txt
Write-Host ""
Write-Host ("Duración total: {0:N1} s" -f $reloj.Elapsed.TotalSeconds) -ForegroundColor Cyan
Write-Host ("Resultado: {0}" -f $(if ($resultadoPruebas -eq 0) { "VERDE" } else { "ROJO" })) -ForegroundColor Cyan
Write-Host "Reporte HTML: coveragereport\index.html"
