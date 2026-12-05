# Автотест лаби 6: дві копії збірки на одному ПК (хост + клієнт) без шолома й без GUI.
# Запуск з кореня репозиторію:  powershell -ExecutionPolicy Bypass -File lab6\run-autotest.ps1
# Потрібна збірка Builds\Lab6\Lab6.exe (меню Lab6 -> Build Windows або Lab6Build.BuildWindows).
param(
    [int]$Port = 7790,
    [int]$HostSeconds = 34,
    [int]$ClientSeconds = 28,
    [switch]$Graphics   # без -nographics (відкриються два вікна)
)

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root "Builds\Lab6\Lab6.exe"
$logs = Join-Path $root "Logs"
$out = Join-Path $PSScriptRoot "autotest"
New-Item -ItemType Directory -Force $logs, $out | Out-Null
if (-not (Test-Path $exe)) { throw "Немає збірки: $exe" }

$common = @("-batchmode")
if (-not $Graphics) { $common += "-nographics" }

$hostLog = Join-Path $logs "lab6-host.log"
$clientLog = Join-Path $logs "lab6-client.log"

$hostArgs = $common + @("-host", "-port", $Port, "-room", "Цех-1", "-name", "Хост-ПК", "-autotest", "-duration", $HostSeconds, "-logFile", "`"$hostLog`"")
$clientArgs = $common + @("-client", "127.0.0.1", "-port", $Port, "-room", "Цех-1", "-name", "Гравець-2", "-autotest", "-duration", $ClientSeconds, "-logFile", "`"$clientLog`"")

Write-Host "Старт хоста..."
$hostProc = Start-Process -FilePath $exe -ArgumentList $hostArgs -PassThru
Start-Sleep -Seconds 4
Write-Host "Старт клієнта..."
$clientProc = Start-Process -FilePath $exe -ArgumentList $clientArgs -PassThru

$timeout = $HostSeconds + 60
if (-not $hostProc.WaitForExit($timeout * 1000)) { $hostProc.Kill(); Write-Warning "Хост не завершився вчасно" }
if (-not $clientProc.WaitForExit(30000)) { $clientProc.Kill(); Write-Warning "Клієнт не завершився вчасно" }

# Лише рядки [Lab6] — у теку lab6\autotest (для звіту).
Select-String -Path $hostLog -Pattern "\[Lab6\]" -Encoding UTF8 | ForEach-Object { $_.Line } | Set-Content (Join-Path $out "host.log") -Encoding UTF8
Select-String -Path $clientLog -Pattern "\[Lab6\]" -Encoding UTF8 | ForEach-Object { $_.Line } | Set-Content (Join-Path $out "client.log") -Encoding UTF8

$hostResult = Select-String -Path $hostLog -Pattern "AUTOTEST RESULT" -Encoding UTF8 | Select-Object -Last 1
$clientResult = Select-String -Path $clientLog -Pattern "AUTOTEST RESULT" -Encoding UTF8 | Select-Object -Last 1
Write-Host ""
Write-Host "HOST:   $($hostResult.Line)"
Write-Host "CLIENT: $($clientResult.Line)"
Write-Host "Exit codes: host=$($hostProc.ExitCode) client=$($clientProc.ExitCode)"

if ($hostResult.Line -match "PASS" -and $clientResult.Line -match "PASS") {
    Write-Host "РЕЗУЛЬТАТ: синхронізація працює (PASS)" -ForegroundColor Green
    exit 0
}
Write-Host "РЕЗУЛЬТАТ: FAIL — див. $hostLog і $clientLog" -ForegroundColor Red
exit 1
