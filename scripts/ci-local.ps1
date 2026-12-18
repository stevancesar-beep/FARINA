# Ejecuta en tu PC los mismos pasos que el pipeline de GitHub Actions
# y muestra los números que pide la Ficha de indicadores.
# Uso (desde la carpeta del proyecto):  powershell -ExecutionPolicy Bypass -File scripts\ci-local.ps1
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
Remove-Item -Recurse -Force TestResults, coveragereport -ErrorAction SilentlyContinue

$reloj = [Diagnostics.Stopwatch]::StartNew()
dotnet restore PizzeriaSistema.slnx
dotnet build PizzeriaSistema.slnx --no-restore --configuration Release
$resultadoBuild = $LASTEXITCODE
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
$umbral = 80
$resumen = Get-Content coveragereport/Summary.txt -Raw
$linea = [double](([regex]::Match($resumen, 'Line coverage:\s*([\d.,]+)')).Groups[1].Value -replace ',', '.')
$rama = [double](([regex]::Match($resumen, 'Branch coverage:\s*([\d.,]+)')).Groups[1].Value -replace ',', '.')
$cumpleUmbral = ($linea -ge $umbral) -and ($rama -ge $umbral)
Write-Host ("Umbral {0}%: líneas {1}% · ramas {2}% -> {3}" -f $umbral, $linea, $rama, $(if ($cumpleUmbral) { "CUMPLE" } else { "NO CUMPLE" })) -ForegroundColor Cyan
Write-Host ("Duración total: {0:N1} s" -f $reloj.Elapsed.TotalSeconds) -ForegroundColor Cyan
Write-Host ("Resultado: {0}" -f $(if ($resultadoBuild -eq 0 -and $resultadoPruebas -eq 0 -and $cumpleUmbral) { "VERDE" } else { "ROJO" })) -ForegroundColor Cyan
Write-Host "Reporte HTML: coveragereport\index.html"
