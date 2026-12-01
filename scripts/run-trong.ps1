# Chạy Gateway + 4 dịch vụ của Trọng + Giao diện Web Blazor (hỗ trợ demo nhiều máy qua mạng LAN)
$projects = @(
  @{ Path = "src/Gateway/EVCharge.Gateway"; Extra = "" },
  @{ Path = "src/Services/Auth"; Extra = "" },
  @{ Path = "src/Services/User"; Extra = "" },
  @{ Path = "src/Services/Report"; Extra = "" },
  @{ Path = "src/Services/Notification"; Extra = "" },
  @{ Path = "src/Web/EVCharge.Web"; Extra = "--urls http://0.0.0.0:5200" }
)
foreach ($p in $projects) {
  $cmd = if ($p.Extra) { "dotnet run --project $($p.Path) $($p.Extra)" } else { "dotnet run --project $($p.Path)" }
  Start-Process powershell -ArgumentList "-NoExit","-Command",$cmd
}
Write-Host "Đã mở các dịch vụ của Trọng. Mở trên máy này: http://localhost:5200 (hoặc http://<IP-LAN>:5200 trên máy khác)."
