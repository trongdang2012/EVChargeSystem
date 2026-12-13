using EVCharge.Reservation.Data;

namespace EVCharge.Reservation.Services;

/// <summary>Tác vụ nền định kỳ kiểm tra và tự động hủy các phiếu đặt chỗ đã quá giờ hẹn.</summary>
public sealed class ReservationExpiryWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ReservationExpiryWorker> _logger;

    public ReservationExpiryWorker(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<ReservationExpiryWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSec = Math.Max(5, _config.GetValue<int?>("Reservation:ExpiryCheckSeconds") ?? 30);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSec));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ReservationDbContext>();
                var integration = scope.ServiceProvider.GetRequiredService<ReservationIntegrationService>();
                await integration.ExpireOverdueAsync(db, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi kiểm tra hủy đặt chỗ quá hạn.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
