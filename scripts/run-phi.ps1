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

Write-Host "Đang build các dịch vụ trước khi chạy (tránh lỗi khóa file EVCharge.Shared.dll)..."
dotnet build EVCharge.slnx
if ($LASTEXITCODE -ne 0) {
  Write-Error "Build thất bại, vui lòng kiểm tra lỗi phía trên."
  exit $LASTEXITCODE
}

foreach ($p in $projects) {
  Start-Process powershell -ArgumentList "-NoExit","-Command","dotnet run --no-build --project $p"
}
Write-Host "Đã mở Gateway + Auth + 3 dịch vụ của Phi (Tariff :5107, Billing :5108, Payment :5109) + Report + Notification."
