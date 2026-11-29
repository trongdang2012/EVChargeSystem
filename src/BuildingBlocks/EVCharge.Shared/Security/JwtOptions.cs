namespace EVCharge.Shared.Security;

public class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "evcharge-auth";
    public string Audience { get; set; } = "evcharge-clients";

    // CHỈ DÙNG KHI PHÁT TRIỂN. Khi triển khai: lấy từ biến môi trường / user-secrets.
    // TODO(Trọng): báo cáo ghi RS256 — chuyển sang cặp khóa RSA (Auth ký bằng private key,
    // các service khác chỉ giữ public key) sau khi bộ khung chạy ổn.
    public string Key { get; set; } = "DEV_ONLY_replace_with_a_long_random_secret_at_least_32_chars";

    public int AccessMinutes { get; set; } = 30;
    public int RefreshDays { get; set; } = 7;
}
