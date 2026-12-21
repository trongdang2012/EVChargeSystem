# Chạy Gateway + Auth/User/Report/Notification + Station/Device của Chí + Giao diện Web Blazor
$projects = @(
  @{ Path = "src/Gateway/EVCharge.Gateway"; Extra = "" },
  @{ Path = "src/Services/Auth"; Extra = "" },
  @{ Path = "src/Services/User"; Extra = "" },
  @{ Path = "src/Services/Station"; Extra = "" },
  @{ Path = "src/Services/Device"; Extra = "" },
  @{ Path = "src/Services/Report"; Extra = "" },
  @{ Path = "src/Services/Notification"; Extra = "" },
  @{ Path = "src/Web/EVCharge.Web"; Extra = "--urls http://0.0.0.0:5200" }
)
foreach ($p in $projects) {
  $cmd = if ($p.Extra) { "dotnet run --project $($p.Path) $($p.Extra)" } else { "dotnet run --project $($p.Path)" }
  Start-Process powershell -ArgumentList "-NoExit","-Command",$cmd
}
Write-Host "Đã mở các dịch vụ của Chí kèm Web. Mở trình duyệt: http://localhost:5200/stations"
