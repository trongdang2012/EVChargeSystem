# Chạy Gateway + Auth + 3 dịch vụ của Phi (Tariff, Billing, Payment) + Report + Notification để kiểm thử luồng tính phí & thanh toán
$projects = @(
  "src/Gateway/EVCharge.Gateway"
  ,"src/Services/Auth"
  ,"src/Services/Tariff"
  ,"src/Services/Billing"
  ,"src/Services/Payment"
  ,"src/Services/Report"
  ,"src/Services/Notification"
)
foreach ($p in $projects) {
  Start-Process powershell -ArgumentList "-NoExit","-Command","dotnet run --project $p"
}
Write-Host "Đã mở Gateway + Auth + 3 dịch vụ của Phi (Tariff :5107, Billing :5108, Payment :5109) + Report + Notification."
