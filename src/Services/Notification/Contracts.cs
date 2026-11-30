namespace EVCharge.Notification;

public record PushEventRequest(string LoaiSuKien, long MaNguoiNhan, long? MaThamChieu, Dictionary<string, string>? ThamSo);
public record SendNotificationRequest(string KenhGui);
public record SendAlertRequest(long MaTruSac, string MoTaLoi);
public record AuthStaffAccount(long MaTaiKhoan, string Email, string VaiTro);
