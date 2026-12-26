using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace EVCharge.Web.Services;

public record ApiResult<T>(bool Success, int StatusCode, T? Data, string? ErrorMessage)
{
    public static ApiResult<T> Ok(int code, T? data) => new(true, code, data, null);
    public static ApiResult<T> Fail(int code, string msg) => new(false, code, default, msg);
}

public record LoginResponse(string AccessToken, string RefreshToken, DateTime HetHanLuc, string VaiTro);
public record RegisterResponse(long MaTaiKhoan, string VaiTro);
public record SendVerifyOtpResponseDto(bool DaGuiMa, string Kenh, string? Dich, bool SentViaSmtp, string? DevOtp);
public record SecurityStatusDto(long MaTaiKhoan, string Email, string? SoDienThoai, bool DaXacThucEmail, bool DaXacThucSdt, int SoPhienDangHoatDong, int SoLanDangNhapSai, DateTime? KhoaDenLuc);
public record UserProfileDto(long MaTaiKhoan, string HoTen, string? SoDienThoai, string Email, string? DiaChi, DateOnly? NgaySinh, DateTime NgayCapNhat);
public record VehicleDto(long MaPhuongTien, string BienSo, string HangXe, string? DongXe, decimal? DungLuongPin, int MaLoaiDauSac, DateTime NgayTao);
public record ConnectorTypeDto(int MaLoaiDauSac, string TenLoai, string? MoTa);
public record UserListItemDto(long MaTaiKhoan, string HoTen, string Email, string? SoDienThoai, string VaiTro, string TrangThai);
public record PagedResult<T>(List<T> Items, int Page, int PageSize, int Total);
public record NotificationItemDto(long MaThongBao, string LoaiSuKien, string TieuDe, string NoiDung, long? MaThamChieu, bool DaDoc, DateTime ThoiGianTao);
public record HistoryItemDto(long MaBanGhi, string LoaiSuKien, long MaThamChieu, long MaTaiKhoan, long MaTram, string? KhuVuc, long? MaTruSac, decimal? SoTien, decimal? DienNangKwh, string TrangThai, DateTime? ThoiGianBatDau, DateTime? ThoiGianKetThuc, DateTime ThoiDiemGhiNhan);
public record RevenueDetailDto(string Ngay, decimal DoanhThu, int SoGiaoDich);
public record RevenueReportDto(string TuNgay, string DenNgay, decimal TongDoanhThu, int SoGiaoDich, List<RevenueDetailDto> ChiTiet);
public record UsageDetailDto(string Ngay, int SoLuotDatCho, int SoPhienSac, decimal TongDienNangKwh, int TongPhutSuDung);
public record UsageReportDto(string TuNgay, string DenNgay, int SoLuotDatCho, int SoPhienSac, int TongPhutSuDung, decimal TongDienNangKwh, List<UsageDetailDto> ChiTiet);
public record CustomerSpendingItemDto(string Khoa, string Nhan, decimal TongTien, int SoGiaoDich, int SoPhienSac, decimal DienNangKwh);
public record CustomerSpendingReportDto(string CheDo, string TuNgay, string DenNgay, decimal TongTienDaSac, int SoGiaoDich, int SoPhienSac, decimal TongDienNangKwh, List<CustomerSpendingItemDto> ChiTiet);
public record ServiceHealthItemDto(string Key, string Name, int Port, string Owner, bool Online, long LatencyMs);
public record ServiceHealthMatrixDto(DateTime CheckedAtUtc, int Total, int OnlineCount, List<ServiceHealthItemDto> Services);
public record TariffItemDto(long MaDonGia, long? MaTram, string TenDonGia, string LoaiTru, string KhungGio, string? GioBatDau, string? GioKetThuc, decimal DonGiaKwh, decimal PhiThoiGianMoiPhut, decimal PhiDichVu, string TrangThai, string? MoTa);
public record BillingBreakdownDto(long MaBanGhiTinhPhi, long MaDonGia, string TenDonGia, string KhungGio, string LoaiTru, decimal DonGiaKwh, decimal PhiThoiGianMoiPhut, decimal TienDien, decimal TienThoiGian, decimal PhiDichVu, decimal TongChiPhi);
public record InvoiceItemDto(long MaHoaDon, string SoHoaDon, long MaPhienSac, long MaTaiKhoan, long MaTram, decimal DienNangKwh, int SoPhutSac, int SoPhutChiemTruQuaHan, decimal TongTien, string TrangThaiThanhToan, BillingBreakdownDto? ChiTietTinhPhi);
public record PaymentMethodDto(long MaPhuongThuc, string TenPhuongThuc, string? NhaCungCap, string TrangThai, string? MaCode = null, string? LoaiPhuongThuc = null);
public record PaymentTransactionDto(long MaGiaoDich, string MaThamChieuNoiBo, long MaHoaDon, string SoHoaDon, decimal SoTien, string TrangThai, string? MaThamChieuCong, string? NhaCungCapCong, string? MaNganHang, string? CheckoutUrl, string? GhiChuKetQua, DateTime? ThoiGianGiaoDich);
public record CreateVnPayUrlResultDto(PaymentTransactionDto GiaoDich, string PaymentUrl, bool SoTienKhoaCung);
public record VnPayCallbackResultDto(bool IsValidSignature, bool IsSuccess, bool DaXuLyTruocDo, string? ResponseCode, string? TransactionId, string Message, PaymentTransactionDto? GiaoDich, bool DaCapNhatHoaDon, bool DaDongBoBaoCao, bool DaGuiThongBao);
public record StationSummaryDto(long MaTram, string TenTram, string DiaChi, string KhuVuc, double? ViDo, double? KinhDo, string TrangThai, int TongSoTru, int SoTruTrong, List<int>? LoaiDauSacHoTro);
public record PortDto(long MaCongSac, string TenCong, int MaLoaiDauSac, string TrangThai);
public record ChargerDetailDto(long MaTruSac, long MaTram, string TenTru, string MaQr, decimal CongSuatKw, string TrangThai, List<PortDto>? CongSacs);
public record StationDetailDto(long MaTram, string TenTram, string DiaChi, string KhuVuc, double? ViDo, double? KinhDo, string TrangThai, List<ChargerDetailDto> TruSacs);
public record DeviceItemDto(long MaTruSac, long MaTram, string TenTru, string TrangThai, string? MaLoi, string? MoTaLoi, decimal? DienApV, decimal? DongDienA, decimal? CongSuatKw, decimal? NhietDoC, DateTime? LanCuoiNhanTin);
public record DeviceStatsDto(int TongSoTru, int DangTrong, int DaDat, int DangSac, int DangLoi, int BaoTri, int MatKetNoi);
public record DeviceListResponseDto(List<DeviceItemDto> Items, DeviceStatsDto ThongKe);
public record ReservationItemDto(long MaDatCho, string MaCode, long MaTaiKhoan, long? MaPhuongTien, long MaTram, string? TenTram, string? KhuVuc, long MaTruSac, string? TenTru, string? LoaiDauSac, DateTime ThoiGianBatDau, DateTime ThoiGianKetThucDuKien, DateTime HanCheckIn, string TrangThai, long? MaPhienSac, string? GhiChu);
public record ChargingSessionItemDto(long MaPhienSac, long MaTaiKhoan, long MaTram, string? TenTram, long MaTruSac, string? MaQrTru, decimal CongSuatTucThoiKw, int? PhanTramPinBanDau, int? PhanTramPinHienTai, decimal DienNangTichLuy, decimal? DienNangKwh, int? SoPhutSac, string TrangThai, DateTime ThoiGianBatDau, DateTime? ThoiGianKetThuc);

public class EvChargeApiClient
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly IHttpClientFactory _httpFactory;
    private readonly AuthSessionState _auth;

    public EvChargeApiClient(IHttpClientFactory httpFactory, AuthSessionState auth)
    {
        _httpFactory = httpFactory;
        _auth = auth;
    }

    public Task<bool> CheckGatewayHealthAsync() => CheckHealthRawAsync("/health");

    private async Task<bool> CheckHealthRawAsync(string path)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            var resp = await client.GetAsync(path);
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body = null, bool auth = true, bool retryRefresh = true)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            using var msg = new HttpRequestMessage(method, path);
            if (auth && !string.IsNullOrWhiteSpace(_auth.AccessToken))
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _auth.AccessToken);
            if (body is not null)
                msg.Content = JsonContent.Create(body);

            var resp = await client.SendAsync(msg);
            if (resp.StatusCode == HttpStatusCode.Unauthorized && auth && retryRefresh && !string.IsNullOrWhiteSpace(_auth.RefreshToken))
            {
                if (await TryRefreshTokenAsync())
                    return await SendAsync<T>(method, path, body, auth, retryRefresh: false);
            }

            var raw = await resp.Content.ReadAsStringAsync();
            if (resp.IsSuccessStatusCode)
            {
                if (typeof(T) == typeof(bool) && string.IsNullOrWhiteSpace(raw))
                    return ApiResult<T>.Ok((int)resp.StatusCode, (T)(object)true);
                if (string.IsNullOrWhiteSpace(raw))
                    return ApiResult<T>.Ok((int)resp.StatusCode, default);
                var data = JsonSerializer.Deserialize<T>(raw, JsonOpts);
                return ApiResult<T>.Ok((int)resp.StatusCode, data);
            }

            return ApiResult<T>.Fail((int)resp.StatusCode, ExtractProblemMessage(raw, (int)resp.StatusCode));
        }
        catch (Exception ex)
        {
            return ApiResult<T>.Fail(503, $"Không kết nối được tới API Gateway: {ex.Message}");
        }
    }

    private async Task<bool> TryRefreshTokenAsync()
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            var resp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = _auth.RefreshToken });
            if (!resp.IsSuccessStatusCode) return false;
            var res = await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts);
            if (res is null) return false;
            await _auth.SetSessionAsync(res.AccessToken, res.RefreshToken, res.VaiTro);
            return true;
        }
        catch { return false; }
    }

    private static string ExtractProblemMessage(string raw, int code)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                var title = doc.RootElement.TryGetProperty("title", out var t) ? t.GetString() : null;
                var detail = doc.RootElement.TryGetProperty("detail", out var d) ? d.GetString() : null;
                if (!string.IsNullOrWhiteSpace(detail)) return detail!;
                if (!string.IsNullOrWhiteSpace(title)) return title!;
            }
            catch { }
        }
        return code switch
        {
            400 => "Dữ liệu không hợp lệ.",
            401 => "Phiên đăng nhập hết hạn hoặc thông tin xác thực không đúng.",
            403 => "Không đủ quyền thực hiện thao tác này.",
            404 => "Không tìm thấy dữ liệu.",
            409 => "Dữ liệu bị trùng hoặc xung đột trạng thái.",
            _ => $"Lỗi hệ thống (HTTP {code})."
        };
    }

    // ---------------- AUTH ----------------
    public async Task<ApiResult<LoginResponse>> LoginAsync(string tenDangNhap, string matKhau)
    {
        var res = await SendAsync<LoginResponse>(HttpMethod.Post, "/api/v1/auth/login", new { tenDangNhap, matKhau }, auth: false, retryRefresh: false);
        if (res.Success && res.Data is not null)
        {
            await _auth.SetSessionAsync(res.Data.AccessToken, res.Data.RefreshToken, res.Data.VaiTro, null, tenDangNhap);
            if (_auth.MaTaiKhoan.HasValue)
            {
                var prof = await GetProfileAsync(_auth.MaTaiKhoan.Value);
                if (prof.Success && prof.Data is not null)
                    await _auth.UpdateDisplayInfoAsync(prof.Data.HoTen, prof.Data.Email);
            }
            await RefreshUnreadCountAsync();
        }
        return res;
    }

    public Task<ApiResult<RegisterResponse>> RegisterAsync(string hoTen, string email, string? soDienThoai, string matKhau) =>
        SendAsync<RegisterResponse>(HttpMethod.Post, "/api/v1/auth/register", new { hoTen, email, soDienThoai, matKhau }, auth: false, retryRefresh: false);

    public async Task LogoutAsync()
    {
        if (!string.IsNullOrWhiteSpace(_auth.RefreshToken))
            await SendAsync<bool>(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = _auth.RefreshToken }, auth: true, retryRefresh: false);
        await _auth.ClearAsync();
    }

    public Task<ApiResult<bool>> ChangePasswordAsync(string matKhauCu, string matKhauMoi) =>
        SendAsync<bool>(HttpMethod.Put, "/api/v1/auth/password", new { matKhauCu, matKhauMoi });

    public Task<ApiResult<JsonElement>> ResetPasswordStep1Async(string tenDangNhap) =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/auth/password/reset", new { tenDangNhap }, auth: false);

    public Task<ApiResult<bool>> ResetPasswordStep2Async(string tenDangNhap, string maXacNhan, string matKhauMoi) =>
        SendAsync<bool>(HttpMethod.Post, "/api/v1/auth/password/reset", new { tenDangNhap, maXacNhan, matKhauMoi }, auth: false);

    public Task<ApiResult<SendVerifyOtpResponseDto>> SendVerificationOtpAsync(string tenDangNhap, string kenh) =>
        SendAsync<SendVerifyOtpResponseDto>(HttpMethod.Post, "/api/v1/auth/verify/send", new { tenDangNhap, kenh }, auth: false);

    public Task<ApiResult<JsonElement>> ConfirmVerificationOtpAsync(string tenDangNhap, string kenh, string maOtp) =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/auth/verify/confirm", new { tenDangNhap, kenh, maOtp }, auth: false);

    public Task<ApiResult<SecurityStatusDto>> GetSecurityStatusAsync() =>
        SendAsync<SecurityStatusDto>(HttpMethod.Get, "/api/v1/auth/security-status");

    public Task<ApiResult<JsonElement>> RevokeAllSessionsAsync() =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/auth/sessions/revoke-all");

    public Task<ApiResult<bool>> AssignRoleAsync(long maTaiKhoan, string vaiTro) =>
        SendAsync<bool>(HttpMethod.Put, $"/api/v1/auth/accounts/{maTaiKhoan}/role", new { vaiTro });

    // ---------------- USER & VEHICLE ----------------
    public Task<ApiResult<UserProfileDto>> GetProfileAsync(long maTaiKhoan) =>
        SendAsync<UserProfileDto>(HttpMethod.Get, $"/api/v1/users/{maTaiKhoan}/profile");

    public async Task<ApiResult<UserProfileDto>> UpdateProfileAsync(long maTaiKhoan, string hoTen, string? soDienThoai, string? diaChi, DateOnly? ngaySinh)
    {
        var res = await SendAsync<UserProfileDto>(HttpMethod.Put, $"/api/v1/users/{maTaiKhoan}/profile", new { hoTen, soDienThoai, diaChi, ngaySinh });
        if (res.Success && res.Data is not null && _auth.MaTaiKhoan == maTaiKhoan)
            await _auth.UpdateDisplayInfoAsync(res.Data.HoTen, res.Data.Email);
        return res;
    }

    public Task<ApiResult<PagedResult<UserListItemDto>>> ListUsersAsync(string? keyword, string? vaiTro, string? trangThai, int page = 1, int pageSize = 20)
    {
        var qs = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(keyword)) qs += $"&keyword={Uri.EscapeDataString(keyword)}";
        if (!string.IsNullOrWhiteSpace(vaiTro)) qs += $"&vaiTro={Uri.EscapeDataString(vaiTro)}";
        if (!string.IsNullOrWhiteSpace(trangThai)) qs += $"&trangThai={Uri.EscapeDataString(trangThai)}";
        return SendAsync<PagedResult<UserListItemDto>>(HttpMethod.Get, $"/api/v1/users?{qs}");
    }

    public Task<ApiResult<bool>> SetUserStatusAsync(long maTaiKhoan, string trangThai) =>
        SendAsync<bool>(HttpMethod.Patch, $"/api/v1/users/{maTaiKhoan}/status", new { trangThai });

    public Task<ApiResult<List<VehicleDto>>> ListVehiclesAsync(long maTaiKhoan) =>
        SendAsync<List<VehicleDto>>(HttpMethod.Get, $"/api/v1/users/{maTaiKhoan}/vehicles");

    public Task<ApiResult<VehicleDto>> AddVehicleAsync(long maTaiKhoan, string bienSo, string hangXe, string? dongXe, decimal? dungLuongPin, int maLoaiDauSac) =>
        SendAsync<VehicleDto>(HttpMethod.Post, $"/api/v1/users/{maTaiKhoan}/vehicles", new { bienSo, hangXe, dongXe, dungLuongPin, maLoaiDauSac });

    public Task<ApiResult<VehicleDto>> UpdateVehicleAsync(long maPhuongTien, string bienSo, string hangXe, string? dongXe, decimal? dungLuongPin, int maLoaiDauSac) =>
        SendAsync<VehicleDto>(HttpMethod.Put, $"/api/v1/vehicles/{maPhuongTien}", new { bienSo, hangXe, dongXe, dungLuongPin, maLoaiDauSac });

    public Task<ApiResult<bool>> DeleteVehicleAsync(long maPhuongTien) =>
        SendAsync<bool>(HttpMethod.Delete, $"/api/v1/vehicles/{maPhuongTien}");

    public async Task<List<ConnectorTypeDto>> GetConnectorTypesWithFallbackAsync()
    {
        var res = await SendAsync<List<ConnectorTypeDto>>(HttpMethod.Get, "/api/v1/devices/connector-types");
        if (res.Success && res.Data is { Count: > 0 })
            return res.Data;
        return
        [
            new(1, "CCS2", "Sạc nhanh DC chuẩn châu Âu / Phổ biến"),
            new(2, "CHAdeMO", "Sạc nhanh DC chuẩn Nhật Bản"),
            new(3, "Type 2", "Sạc AC phổ thông"),
            new(4, "GB/T", "Chuẩn sạc Trung Quốc"),
        ];
    }

    // ---------------- REPORT ----------------
    public Task<ApiResult<JsonElement>> RecordReportEventAsync(object payload) =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/reports/events", payload);

    public Task<ApiResult<PagedResult<HistoryItemDto>>> GetHistoryAsync(long? maTaiKhoan = null, string? loai = null, DateOnly? tuNgay = null, DateOnly? denNgay = null, int page = 1, int pageSize = 20)
    {
        var qs = $"page={page}&pageSize={pageSize}";
        if (maTaiKhoan.HasValue) qs += $"&maTaiKhoan={maTaiKhoan.Value}";
        if (!string.IsNullOrWhiteSpace(loai)) qs += $"&loai={Uri.EscapeDataString(loai)}";
        if (tuNgay.HasValue) qs += $"&tuNgay={tuNgay.Value:yyyy-MM-dd}";
        if (denNgay.HasValue) qs += $"&denNgay={denNgay.Value:yyyy-MM-dd}";
        return SendAsync<PagedResult<HistoryItemDto>>(HttpMethod.Get, $"/api/v1/reports/history?{qs}");
    }

    public Task<ApiResult<RevenueReportDto>> GetRevenueReportAsync(DateOnly? tuNgay, DateOnly? denNgay, long? maTram = null, string? khuVuc = null)
    {
        var list = new List<string>();
        if (tuNgay.HasValue) list.Add($"tuNgay={tuNgay.Value:yyyy-MM-dd}");
        if (denNgay.HasValue) list.Add($"denNgay={denNgay.Value:yyyy-MM-dd}");
        if (maTram.HasValue) list.Add($"maTram={maTram.Value}");
        if (!string.IsNullOrWhiteSpace(khuVuc)) list.Add($"khuVuc={Uri.EscapeDataString(khuVuc)}");
        var qs = list.Count > 0 ? "?" + string.Join("&", list) : "";
        return SendAsync<RevenueReportDto>(HttpMethod.Get, $"/api/v1/reports/revenue{qs}");
    }

    public Task<ApiResult<UsageReportDto>> GetUsageReportAsync(DateOnly? tuNgay, DateOnly? denNgay, long? maTram = null, long? maTruSac = null)
    {
        var list = new List<string>();
        if (tuNgay.HasValue) list.Add($"tuNgay={tuNgay.Value:yyyy-MM-dd}");
        if (denNgay.HasValue) list.Add($"denNgay={denNgay.Value:yyyy-MM-dd}");
        if (maTram.HasValue) list.Add($"maTram={maTram.Value}");
        if (maTruSac.HasValue) list.Add($"maTruSac={maTruSac.Value}");
        var qs = list.Count > 0 ? "?" + string.Join("&", list) : "";
        return SendAsync<UsageReportDto>(HttpMethod.Get, $"/api/v1/reports/usage{qs}");
    }

    public Task<ApiResult<CustomerSpendingReportDto>> GetMySpendingAsync(string cheDo = "NGAY", DateOnly? tuNgay = null, DateOnly? denNgay = null, int? soNgay = null)
    {
        var list = new List<string> { $"cheDo={Uri.EscapeDataString(cheDo)}" };
        if (tuNgay.HasValue) list.Add($"tuNgay={tuNgay.Value:yyyy-MM-dd}");
        if (denNgay.HasValue) list.Add($"denNgay={denNgay.Value:yyyy-MM-dd}");
        if (soNgay.HasValue) list.Add($"soNgay={soNgay.Value}");
        return SendAsync<CustomerSpendingReportDto>(HttpMethod.Get, $"/api/v1/reports/my-spending?{string.Join("&", list)}");
    }

    // ---------------- NOTIFICATION ----------------
    public Task<ApiResult<PagedResult<NotificationItemDto>>> ListNotificationsAsync(bool chiChuaDoc = false, string? loaiSuKien = null, int page = 1, int pageSize = 20)
    {
        var qs = $"page={page}&pageSize={pageSize}";
        if (chiChuaDoc) qs += "&chiChuaDoc=true";
        if (!string.IsNullOrWhiteSpace(loaiSuKien)) qs += $"&loaiSuKien={Uri.EscapeDataString(loaiSuKien)}";
        return SendAsync<PagedResult<NotificationItemDto>>(HttpMethod.Get, $"/api/v1/notifications?{qs}");
    }

    public async Task<ApiResult<bool>> MarkNotificationReadAsync(long maThongBao)
    {
        var res = await SendAsync<bool>(HttpMethod.Patch, $"/api/v1/notifications/{maThongBao}/read");
        if (res.Success) await RefreshUnreadCountAsync();
        return res;
    }

    public Task<ApiResult<JsonElement>> PushNotificationEventAsync(string loaiSuKien, long maNguoiNhan, long? maThamChieu, Dictionary<string, string>? thamSo) =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/notifications/events", new { loaiSuKien, maNguoiNhan, maThamChieu, thamSo });

    public Task<ApiResult<JsonElement>> SendAlertAsync(long maTruSac, string moTaLoi) =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/notifications/alerts", new { maTruSac, moTaLoi });

    public async Task RefreshUnreadCountAsync()
    {
        if (!_auth.IsAuthenticated) return;
        var res = await ListNotificationsAsync(chiChuaDoc: true, page: 1, pageSize: 1);
        if (res.Success && res.Data is not null)
            _auth.SetUnreadCount(res.Data.Total);
    }

    // ---------------- GATEWAY HEALTH & PHI SERVICES (TARIFF / BILLING / PAYMENT) ----------------
    public Task<ApiResult<ServiceHealthMatrixDto>> GetServiceHealthMatrixAsync() =>
        SendAsync<ServiceHealthMatrixDto>(HttpMethod.Get, "/health/services", auth: false, retryRefresh: false);

    public Task<ApiResult<PagedResult<TariffItemDto>>> GetTariffsAsync(int page = 1, int pageSize = 50) =>
        SendAsync<PagedResult<TariffItemDto>>(HttpMethod.Get, $"/api/v1/tariffs?page={page}&pageSize={pageSize}");

    public Task<ApiResult<TariffItemDto>> CreateTariffAsync(object payload) =>
        SendAsync<TariffItemDto>(HttpMethod.Post, "/api/v1/tariffs", payload);

    public Task<ApiResult<InvoiceItemDto>> FinalizeSessionInvoiceAsync(long maPhienSac, object payload) =>
        SendAsync<InvoiceItemDto>(HttpMethod.Post, $"/api/v1/billing/sessions/{maPhienSac}/finalize", payload);

    public Task<ApiResult<PagedResult<InvoiceItemDto>>> GetInvoicesAsync(int page = 1, int pageSize = 20) =>
        SendAsync<PagedResult<InvoiceItemDto>>(HttpMethod.Get, $"/api/v1/billing/invoices?page={page}&pageSize={pageSize}");

    public Task<ApiResult<InvoiceItemDto>> GetInvoiceByIdAsync(long maHoaDon) =>
        SendAsync<InvoiceItemDto>(HttpMethod.Get, $"/api/v1/billing/invoices/{maHoaDon}");

    public Task<ApiResult<List<PaymentMethodDto>>> GetPaymentMethodsAsync() =>
        SendAsync<List<PaymentMethodDto>>(HttpMethod.Get, "/api/v1/payments/methods");

    public Task<ApiResult<JsonElement>> PayInvoiceAsync(long maHoaDon, long maPhuongThuc, string? ghiChu = null, string giaLapKetQua = "THANH_CONG") =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/payments/pay", new { maHoaDon, maPhuongThuc, ghiChu, giaLapKetQua });

    public Task<ApiResult<CreateVnPayUrlResultDto>> CreateVnPayUrlAsync(long maHoaDon, string returnUrl, string? ghiChu = null) =>
        SendAsync<CreateVnPayUrlResultDto>(HttpMethod.Post, "/api/v1/payments/vnpay/create-url", new { maHoaDon, returnUrl, ghiChu });

    public Task<ApiResult<VnPayCallbackResultDto>> ProcessVnPayCallbackAsync(string rawQueryString) =>
        SendAsync<VnPayCallbackResultDto>(HttpMethod.Get, $"/api/v1/payments/vnpay/callback{rawQueryString}", auth: false, retryRefresh: false);

    // ---------------- STATION / DEVICE / RESERVATION / SESSION ----------------
    public Task<ApiResult<PagedResult<StationSummaryDto>>> GetStationsAsync(string? keyword = null, string? khuVuc = null, int? maLoaiDauSac = null, bool? chiConTrong = null, int page = 1, int pageSize = 50)
    {
        var qs = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(keyword)) qs += $"&keyword={Uri.EscapeDataString(keyword)}";
        if (!string.IsNullOrWhiteSpace(khuVuc)) qs += $"&khuVuc={Uri.EscapeDataString(khuVuc)}";
        if (maLoaiDauSac.HasValue) qs += $"&maLoaiDauSac={maLoaiDauSac.Value}";
        if (chiConTrong == true) qs += "&chiConTrong=true";
        return SendAsync<PagedResult<StationSummaryDto>>(HttpMethod.Get, $"/api/v1/stations?{qs}", auth: false);
    }

    public Task<ApiResult<StationDetailDto>> GetStationDetailAsync(long maTram) =>
        SendAsync<StationDetailDto>(HttpMethod.Get, $"/api/v1/stations/{maTram}", auth: false);

    public Task<ApiResult<StationSummaryDto>> CreateStationAsync(object payload) =>
        SendAsync<StationSummaryDto>(HttpMethod.Post, "/api/v1/stations", payload);

    public Task<ApiResult<DeviceListResponseDto>> GetDevicesAsync(long? maTram = null, string? trangThai = null, bool? chiDangLoi = null)
    {
        var list = new List<string>();
        if (maTram.HasValue) list.Add($"maTram={maTram.Value}");
        if (!string.IsNullOrWhiteSpace(trangThai)) list.Add($"trangThai={Uri.EscapeDataString(trangThai)}");
        if (chiDangLoi == true) list.Add("chiDangLoi=true");
        var qs = list.Count > 0 ? "?" + string.Join("&", list) : "";
        return SendAsync<DeviceListResponseDto>(HttpMethod.Get, $"/api/v1/devices{qs}", auth: false);
    }

    public Task<ApiResult<JsonElement>> CheckOfflineDevicesAsync() =>
        SendAsync<JsonElement>(HttpMethod.Post, "/api/v1/devices/check-offline");

    public Task<ApiResult<PagedResult<ReservationItemDto>>> GetReservationsAsync(int page = 1, int pageSize = 30) =>
        SendAsync<PagedResult<ReservationItemDto>>(HttpMethod.Get, $"/api/v1/reservations?page={page}&pageSize={pageSize}");

    public Task<ApiResult<ReservationItemDto>> CreateReservationAsync(object payload) =>
        SendAsync<ReservationItemDto>(HttpMethod.Post, "/api/v1/reservations", payload);

    public Task<ApiResult<ReservationItemDto>> CancelReservationAsync(long maDatCho, string? lyDo = null) =>
        SendAsync<ReservationItemDto>(HttpMethod.Patch, $"/api/v1/reservations/{maDatCho}/cancel", new { lyDo });

    public Task<ApiResult<PagedResult<ChargingSessionItemDto>>> GetChargingSessionsAsync(int page = 1, int pageSize = 30) =>
        SendAsync<PagedResult<ChargingSessionItemDto>>(HttpMethod.Get, $"/api/v1/charging-sessions?page={page}&pageSize={pageSize}");

    // ---------------- OPTIONAL FULL-SOA (DEVICE / SESSION) ----------------
    public Task<ApiResult<bool>> TryUpdateDeviceStatusAsync(long maTruSac, string trangThai, string? lyDo = null) =>
        SendAsync<bool>(HttpMethod.Patch, $"/api/v1/devices/{maTruSac}/status", new { trangThai, nguonCapNhat = "NHAN_VIEN", lyDo });
}
