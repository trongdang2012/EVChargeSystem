# Chạy Gateway + 4 dịch vụ của Trọng + Giao diện Web Blazor (chế độ Standalone Demo)
$projects = @(
  "src/Gateway/EVCharge.Gateway"
  ,"src/Services/Auth"
  ,"src/Services/User"
  ,"src/Services/Report"
  ,"src/Services/Notification"
  ,"src/Web/EVCharge.Web"
)
foreach ($p in $projects) {
  Start-Process powershell -ArgumentList "-NoExit","-Command","dotnet run --project $p"
}
Write-Host "Đã mở các dịch vụ của Trọng. Truy cập Web tại: http://localhost:5200"
