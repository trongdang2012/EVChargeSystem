#!/usr/bin/env bash
# Chạy Gateway + tất cả dịch vụ nền (Ctrl+C để dừng hết). Chạy từ thư mục gốc repo.
set -e
trap 'kill 0' EXIT
dotnet run --project src/Gateway/EVCharge.Gateway &
dotnet run --project src/Services/Auth &
dotnet run --project src/Services/User &
dotnet run --project src/Services/Station &
dotnet run --project src/Services/Device &
dotnet run --project src/Services/Reservation &
dotnet run --project src/Services/Session &
dotnet run --project src/Services/Tariff &
dotnet run --project src/Services/Billing &
dotnet run --project src/Services/Payment &
dotnet run --project src/Services/Report &
dotnet run --project src/Services/Notification &
dotnet run --project src/Web/EVCharge.Web &
wait
