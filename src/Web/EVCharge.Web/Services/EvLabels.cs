using MudBlazor;

namespace EVCharge.Web.Services;

public static class EvLabels
{
    public static string EventType(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "XAC_THUC_EMAIL" => "Xác thực email",
        "XAC_THUC_SDT" => "Xác thực SĐT",
        "XAC_THUC_OTP" => "Xác thực OTP",
        "KHOI_PHUC_MAT_KHAU" => "Khôi phục mật khẩu",
        "DOI_MAT_KHAU" => "Đổi mật khẩu",
        "DANG_KY" => "Đăng ký tài khoản",
        "DANG_NHAP" => "Đăng nhập",
        "BAT_DAU_SAC" => "Bắt đầu sạc",
        "KET_THUC_SAC" => "Kết thúc sạc",
        "PHIEN_SAC" => "Phiên sạc",
        "DAT_CHO" => "Đặt chỗ sạc",
        "HUY_DAT_CHO" => "Hủy đặt chỗ",
        "THANH_TOAN" => "Thanh toán",
        "HOA_DON" => "Hóa đơn",
        "HOAN_TIEN" => "Hoàn tiền",
        "CANH_BAO_LOI" => "Cảnh báo lỗi",
        "CANH_BAO_THIET_BI" => "Cảnh báo thiết bị",
        "BAO_TRI" => "Bảo trì",
        "KHOI_PHUC_THIET_BI" => "Khôi phục thiết bị",
        "THONG_BAO" => "Thông báo",
        "HE_THONG" => "Hệ thống",
        "" => "Không rõ",
        _ => Humanize(code!)
    };

    public static string Status(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        // Trạng thái trụ / trạm
        "TRONG" => "Trống",
        "AVAILABLE" => "Sẵn sàng",
        "SAN_SANG" => "Sẵn sàng",
        "DANG_SAC" => "Đang sạc",
        "CHARGING" => "Đang sạc",
        "DA_DAT" => "Đã đặt",
        "RESERVED" => "Đã đặt",
        "BAO_TRI" => "Bảo trì",
        "MAINTENANCE" => "Bảo trì",
        "LOI" => "Lỗi",
        "FAULTED" => "Lỗi thiết bị",
        "NGOAI_TUYEN" => "Ngoại tuyến",
        "OFFLINE" => "Ngoại tuyến",
        "UNAVAILABLE" => "Tạm ngưng",
        "HOAT_DONG" => "Hoạt động",
        "NGUNG_HOAT_DONG" => "Ngừng hoạt động",
        "BI_KHOA" => "Bị khóa",

        // Trạng thái giao dịch / phiên sạc / hóa đơn
        "THANH_CONG" => "Thành công",
        "HOAN_TAT" => "Hoàn tất",
        "HOAN_THANH" => "Hoàn thành",
        "DA_THANH_TOAN" => "Đã thanh toán",
        "CHO_THANH_TOAN" => "Chờ thanh toán",
        "CHUA_THANH_TOAN" => "Chưa thanh toán",
        "THAT_BAI" => "Thất bại",
        "LOI_THANH_TOAN" => "Thanh toán lỗi",
        "DANG_XU_LY" => "Đang xử lý",

        // Trạng thái đặt chỗ
        "CHO_CHECK_IN" => "Chờ nhận chỗ",
        "DA_CHECK_IN" => "Đã nhận chỗ",
        "DA_XAC_NHAN" => "Đã xác nhận",
        "DA_SU_DUNG" => "Đã sử dụng",
        "DA_HUY" => "Đã hủy",
        "HUY" => "Đã hủy",
        "QUA_HAN" => "Quá hạn",

        // Trạng thái đơn giá / thông báo
        "HIEU_LUC" => "Hiệu lực",
        "HET_HIEU_LUC" => "Hết hiệu lực",
        "TAM_NGUNG" => "Tạm ngừng",
        "DA_GUI" => "Đã gửi",
        "CHO_GUI" => "Chờ gửi",
        "DA_DOC" => "Đã đọc",
        "CHUA_DOC" => "Chưa đọc",

        "" => "Không rõ",
        _ => Humanize(code!)
    };

    public static Color StatusColor(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "TRONG" or "AVAILABLE" or "SAN_SANG" or "HOAT_DONG" or "THANH_CONG" or "HOAN_TAT" or "HOAN_THANH"
            or "DA_THANH_TOAN" or "HIEU_LUC" or "DA_GUI" or "DA_CHECK_IN" or "DA_XAC_NHAN" or "DA_SU_DUNG" => Color.Success,
        "DANG_SAC" or "CHARGING" or "DA_DAT" or "RESERVED" or "CHO_CHECK_IN" or "CHO_THANH_TOAN"
            or "DANG_XU_LY" or "CHO_GUI" or "BAO_TRI" or "MAINTENANCE" or "TAM_NGUNG" => Color.Warning,
        "LOI" or "FAULTED" or "THAT_BAI" or "LOI_THANH_TOAN" or "BI_KHOA" or "DA_HUY" or "HUY"
            or "QUA_HAN" or "NGOAI_TUYEN" or "OFFLINE" => Color.Error,
        _ => Color.Default
    };

    public static Color EventColor(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "THANH_TOAN" or "HOA_DON" => Color.Success,
        "PHIEN_SAC" or "BAT_DAU_SAC" or "KET_THUC_SAC" => Color.Info,
        "CANH_BAO_LOI" or "CANH_BAO_THIET_BI" => Color.Error,
        "XAC_THUC_EMAIL" or "XAC_THUC_SDT" or "XAC_THUC_OTP" or "KHOI_PHUC_MAT_KHAU" => Color.Warning,
        _ => Color.Secondary
    };

    private static string Humanize(string raw)
    {
        var cleaned = raw.Replace('_', ' ').Trim().ToLowerInvariant();
        return cleaned.Length == 0 ? raw : char.ToUpperInvariant(cleaned[0]) + cleaned[1..];
    }
}
