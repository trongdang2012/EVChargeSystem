namespace EVCharge.Tariff;

public record CreateTariffRequest(
    long? MaTram,
    string TenDonGia,
    string? LoaiTru,
    string? KhungGio,
    string? GioBatDau,
    string? GioKetThuc,
    decimal DonGiaKwh,
    decimal? PhiThoiGianMoiPhut,
    decimal? PhiDichVu,
    DateTime? ApDungTu,
    DateTime? ApDungDen,
    string? MoTa
);

public record UpdateTariffRequest(
    long? MaTram,
    string TenDonGia,
    string? LoaiTru,
    string? KhungGio,
    string? GioBatDau,
    string? GioKetThuc,
    decimal DonGiaKwh,
    decimal? PhiThoiGianMoiPhut,
    decimal? PhiDichVu,
    DateTime? ApDungTu,
    DateTime? ApDungDen,
    string? MoTa
);

public record UpdateTariffStatusRequest(string TrangThai);

public record TariffDto(
    long MaDonGia,
    long? MaTram,
    string TenDonGia,
    string LoaiTru,
    string KhungGio,
    string? GioBatDau,
    string? GioKetThuc,
    decimal DonGiaKwh,
    decimal PhiThoiGianMoiPhut,
    decimal PhiDichVu,
    DateTime ApDungTu,
    DateTime? ApDungDen,
    string TrangThai,
    string? MoTa,
    DateTime NgayTao,
    DateTime NgayCapNhat
);
