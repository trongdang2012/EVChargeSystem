# Chạy Gateway + tất cả dịch vụ, mỗi cái một cửa sổ PowerShell. Chạy từ thư mục gốc repo.
$projects = @(
  "src/Gateway/EVCharge.Gateway"
  ,"src/Services/Auth"
  ,"src/Services/User"
  ,"src/Services/Station"
  ,"src/Services/Device"
  ,"src/Services/Reservation"
  ,"src/Services/Session"
  ,"src/Services/Tariff"
  ,"src/Services/Billing"
  ,"src/Services/Payment"
  ,"src/Services/Report"
  ,"src/Services/Notification"
  ,"src/Web/EVCharge.Web"
)
foreach ($p in $projects) {
  Start-Process powershell -ArgumentList "-NoExit","-Command","dotnet run --project $p"
}
