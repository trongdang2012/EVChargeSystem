namespace EVCharge.Station;

public record CreateStationRequest(
    string TenTram,
    string DiaChi,
    string KhuVuc,
    double? ViDo,
    double? KinhDo,
    string? TrangThai);

public record UpdateStationRequest(
    string TenTram,
    string DiaChi,
    string KhuVuc,
    double? ViDo,
    double? KinhDo,
    string TrangThai);

public record CreatePortRequest(
    string TenCong,
    int MaLoaiDauSac,
    string? TrangThai);

public record CreateChargerRequest(
    string TenTru,
    string MaQr,
    decimal CongSuatKw,
    string? TrangThai,
    List<CreatePortRequest>? CongSacs);

public record UpdateChargerRequest(
    string TenTru,
    string MaQr,
    decimal CongSuatKw,
    string TrangThai);

public record UpdateStatusRequest(string TrangThai);
