using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;

namespace EVCharge.Web.Services;

public class AuthSessionState
{
    private const string StorageKey = "evcharge_session_v1";
    private readonly IJSRuntime _js;
    private bool _initialized;

    public AuthSessionState(IJSRuntime js) => _js = js;

    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public long? MaTaiKhoan { get; private set; }
    public string? VaiTro { get; private set; }
    public string? HoTen { get; private set; }
    public string? Email { get; private set; }
    public int UnreadNotifications { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken) && MaTaiKhoan.HasValue;
    public bool IsAdmin => VaiTro == "QUAN_TRI";
    public bool IsStaffOrAdmin => VaiTro is "QUAN_TRI" or "NHAN_VIEN";

    public event Action? OnChange;

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        try
        {
            var raw = await _js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var saved = JsonSerializer.Deserialize<SavedSession>(raw);
                if (saved is not null && !string.IsNullOrWhiteSpace(saved.AccessToken))
                {
                    AccessToken = saved.AccessToken;
                    RefreshToken = saved.RefreshToken;
                    HoTen = saved.HoTen;
                    Email = saved.Email;
                    ParseJwtClaims(saved.AccessToken);
                    OnChange?.Invoke();
                }
            }
        }
        catch { /* ignore JS errors */ }
    }

    public async Task SetSessionAsync(string accessToken, string refreshToken, string? vaiTro = null, string? hoTen = null, string? email = null)
    {
        AccessToken = accessToken;
        RefreshToken = refreshToken;
        ParseJwtClaims(accessToken);
        if (!string.IsNullOrWhiteSpace(vaiTro)) VaiTro = vaiTro;
        if (!string.IsNullOrWhiteSpace(hoTen)) HoTen = hoTen;
        if (!string.IsNullOrWhiteSpace(email)) Email = email;
        await SaveToStorageAsync();
        OnChange?.Invoke();
    }

    public async Task UpdateDisplayInfoAsync(string? hoTen, string? email)
    {
        if (!string.IsNullOrWhiteSpace(hoTen)) HoTen = hoTen;
        if (!string.IsNullOrWhiteSpace(email)) Email = email;
        await SaveToStorageAsync();
        OnChange?.Invoke();
    }

    public void SetUnreadCount(int count)
    {
        if (UnreadNotifications != count)
        {
            UnreadNotifications = count;
            OnChange?.Invoke();
        }
    }

    public async Task ClearAsync()
    {
        AccessToken = null;
        RefreshToken = null;
        MaTaiKhoan = null;
        VaiTro = null;
        HoTen = null;
        Email = null;
        UnreadNotifications = 0;
        try { await _js.InvokeVoidAsync("localStorage.removeItem", StorageKey); } catch { }
        OnChange?.Invoke();
    }

    private void ParseJwtClaims(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return;
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            switch (payload.Length % 4)
            {
                case 2: payload += "=="; break;
                case 3: payload += "="; break;
            }
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("sub", out var subEl) && long.TryParse(subEl.GetString(), out var uid))
                MaTaiKhoan = uid;
            if (doc.RootElement.TryGetProperty("role", out var roleEl))
                VaiTro = roleEl.GetString();
        }
        catch { }
    }

    private async Task SaveToStorageAsync()
    {
        try
        {
            var data = JsonSerializer.Serialize(new SavedSession(AccessToken!, RefreshToken ?? "", HoTen, Email));
            await _js.InvokeVoidAsync("localStorage.setItem", StorageKey, data);
        }
        catch { }
    }

    private record SavedSession(string AccessToken, string RefreshToken, string? HoTen, string? Email);
}
