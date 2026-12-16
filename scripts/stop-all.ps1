$procs = Get-Process | Where-Object { $_.ProcessName -like 'EVCharge.*' }
if ($procs) {
    $count = ($procs | Measure-Object).Count
    $procs | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Write-Host "Da tat sach $count tien trinh EVCharge!" -ForegroundColor Green
} else {
    Write-Host "Khong co tien trinh EVCharge nao dang chay." -ForegroundColor Yellow
}
