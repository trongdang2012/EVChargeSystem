# Chạy Gateway + Auth + 2 dịch vụ của Khải (Reservation :5105, Session :5106) + Report + Notification
$projects = @(
  "src/Gateway/EVCharge.Gateway"
  ,"src/Services/Auth"
  ,"src/Services/Reservation"
  ,"src/Services/Session"
  ,"src/Services/Report"
  ,"src/Services/Notification"
)
foreach ($p in $projects) {
  Start-Process powershell -ArgumentList "-NoExit","-Command","dotnet run --project $p"
}
Write-Host "Đã mở Gateway + Auth + 2 dịch vụ của Khải (Reservation :5105, Session :5106) + Report + Notification."
