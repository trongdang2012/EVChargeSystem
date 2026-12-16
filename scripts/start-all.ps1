$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host "1. Dang don cac tien trinh EVCharge cu (neu co)..." -ForegroundColor Yellow
Get-Process | Where-Object { $_.ProcessName -like 'EVCharge.*' } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:HTTP_PROXY = ""
$env:HTTPS_PROXY = ""
$env:http_proxy = ""
$env:https_proxy = ""
$env:NO_PROXY = "localhost,127.0.0.1"

Write-Host "2. Dang build nhanh toan bo 14 project (--no-restore)..." -ForegroundColor Cyan
dotnet build EVCharge.slnx --no-restore --verbosity quiet
if ($LASTEXITCODE -ne 0) {
    Write-Host "   Thu restore tu NuGet cache cuc bo..." -ForegroundColor Yellow
    dotnet restore EVCharge.slnx --source "$env:USERPROFILE\.nuget\packages" --verbosity quiet
    dotnet build EVCharge.slnx --no-restore --verbosity quiet
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Build that bai! Vui long kiem tra loi o tren." -ForegroundColor Red
        exit 1
    }
}

$items = @(
  @{ Name = "Gateway";      Exe = "src/Gateway/EVCharge.Gateway/bin/Debug/net10.0/EVCharge.Gateway.exe";        Dir = "src/Gateway/EVCharge.Gateway";    Url = "http://localhost:5100" },
  @{ Name = "Auth";         Exe = "src/Services/Auth/bin/Debug/net10.0/EVCharge.Auth.exe";                      Dir = "src/Services/Auth";               Url = "http://localhost:5101" },
  @{ Name = "User";         Exe = "src/Services/User/bin/Debug/net10.0/EVCharge.User.exe";                      Dir = "src/Services/User";               Url = "http://localhost:5102" },
  @{ Name = "Station";      Exe = "src/Services/Station/bin/Debug/net10.0/EVCharge.Station.exe";                Dir = "src/Services/Station";            Url = "http://localhost:5103" },
  @{ Name = "Device";       Exe = "src/Services/Device/bin/Debug/net10.0/EVCharge.Device.exe";                  Dir = "src/Services/Device";             Url = "http://localhost:5104" },
  @{ Name = "Reservation";  Exe = "src/Services/Reservation/bin/Debug/net10.0/EVCharge.Reservation.exe";        Dir = "src/Services/Reservation";        Url = "http://localhost:5105" },
  @{ Name = "Session";      Exe = "src/Services/Session/bin/Debug/net10.0/EVCharge.Session.exe";                Dir = "src/Services/Session";            Url = "http://localhost:5106" },
  @{ Name = "Tariff";       Exe = "src/Services/Tariff/bin/Debug/net10.0/EVCharge.Tariff.exe";                  Dir = "src/Services/Tariff";             Url = "http://localhost:5107" },
  @{ Name = "Billing";      Exe = "src/Services/Billing/bin/Debug/net10.0/EVCharge.Billing.exe";                Dir = "src/Services/Billing";            Url = "http://localhost:5108" },
  @{ Name = "Payment";      Exe = "src/Services/Payment/bin/Debug/net10.0/EVCharge.Payment.exe";                Dir = "src/Services/Payment";            Url = "http://localhost:5109" },
  @{ Name = "Report";       Exe = "src/Services/Report/bin/Debug/net10.0/EVCharge.Report.exe";                  Dir = "src/Services/Report";             Url = "http://localhost:5110" },
  @{ Name = "Notification"; Exe = "src/Services/Notification/bin/Debug/net10.0/EVCharge.Notification.exe";      Dir = "src/Services/Notification";       Url = "http://localhost:5111" },
  @{ Name = "Web";          Exe = "src/Web/EVCharge.Web/bin/Debug/net10.0/EVCharge.Web.exe";                    Dir = "src/Web/EVCharge.Web";            Url = "http://0.0.0.0:5200" }
)

Write-Host "3. Dang khoi chay 13 dich vu chay nen..." -ForegroundColor Cyan
foreach ($it in $items) {
    Start-Process -FilePath (Join-Path $root $it.Exe) `
        -ArgumentList "--urls", $it.Url `
        -WorkingDirectory (Join-Path $root $it.Dir) `
        -WindowStyle Hidden | Out-Null
}

for ($i = 0; $i -lt 20; $i++) {
    Start-Sleep -Milliseconds 500
    $running = (Get-Process | Where-Object { $_.ProcessName -like 'EVCharge.*' } | Measure-Object).Count
    if ($running -ge 13) { break }
}

Write-Host ""
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "  DA BAT THANH CONG ($running/13 tien trinh EVCharge)!" -ForegroundColor Green
Write-Host "  Mo Web tai:  http://localhost:5200" -ForegroundColor White
Write-Host "  API Gateway: http://localhost:5100" -ForegroundColor Gray
Write-Host "  Khi muon tat het: chay scripts\stop-all.bat" -ForegroundColor Yellow
Write-Host "==========================================================" -ForegroundColor Green
