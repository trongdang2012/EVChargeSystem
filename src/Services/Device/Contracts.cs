namespace EVCharge.Device;

public record UpsertConnectorTypeRequest(string TenLoai, string? MoTa);

public record UpdateDeviceStatusRequest(
    string TrangThai,
    string? NguonCapNhat,
    string? LyDo,
    string? MaLoi);

public record IoTStatusRequest(
    string MaTrangThaiPhanCung,
    string? MaLoi,
    string? MoTaLoi,
    decimal? DienApV,
    decimal? DongDienA,
    decimal? CongSuatKw,
    decimal? NhietDoC,
    DateTime? ThoiGianNhanTin);

public record HeartbeatRequest(
    decimal? DienApV,
    decimal? DongDienA,
    decimal? CongSuatKw,
    decimal? NhietDoC);

public record RegisterDeviceRequest(
    long MaTruSac,
    long MaTram,
    string TenTru,
    string? TrangThai);

public record StationChargerSummary(
    long MaTruSac,
    long MaTram,
    string? TenTru,
    string? TrangThai,
    string? MaQr = null,
    decimal? CongSuatKw = null);
