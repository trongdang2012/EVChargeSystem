# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT_PATH
WORKDIR /src

COPY Directory.Build.props EVCharge.slnx ./
COPY src/BuildingBlocks/EVCharge.Shared/EVCharge.Shared.csproj src/BuildingBlocks/EVCharge.Shared/
COPY src/Gateway/EVCharge.Gateway/EVCharge.Gateway.csproj src/Gateway/EVCharge.Gateway/
COPY src/Web/EVCharge.Web/EVCharge.Web.csproj src/Web/EVCharge.Web/
COPY src/Services/Auth/EVCharge.Auth.csproj src/Services/Auth/
COPY src/Services/User/EVCharge.User.csproj src/Services/User/
COPY src/Services/Station/EVCharge.Station.csproj src/Services/Station/
COPY src/Services/Device/EVCharge.Device.csproj src/Services/Device/
COPY src/Services/Reservation/EVCharge.Reservation.csproj src/Services/Reservation/
COPY src/Services/Session/EVCharge.Session.csproj src/Services/Session/
COPY src/Services/Tariff/EVCharge.Tariff.csproj src/Services/Tariff/
COPY src/Services/Billing/EVCharge.Billing.csproj src/Services/Billing/
COPY src/Services/Payment/EVCharge.Payment.csproj src/Services/Payment/
COPY src/Services/Report/EVCharge.Report.csproj src/Services/Report/
COPY src/Services/Notification/EVCharge.Notification.csproj src/Services/Notification/

RUN dotnet restore EVCharge.slnx

COPY src/ src/
RUN dotnet publish "${PROJECT_PATH}" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG ASSEMBLY_NAME
ENV ASSEMBLY_NAME=${ASSEMBLY_NAME}
ENV ASPNETCORE_ENVIRONMENT=Production
WORKDIR /app

RUN mkdir -p /app/data
COPY --from=build /app/publish .

ENTRYPOINT ["sh", "-c", "exec dotnet \"${ASSEMBLY_NAME}.dll\""]
