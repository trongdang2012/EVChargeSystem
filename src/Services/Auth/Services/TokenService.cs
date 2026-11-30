using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EVCharge.Shared.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EVCharge.Auth.Services;

public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _o = options.Value;
    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    public (string Token, DateTime ExpiresUtc) CreateAccessToken(long maTaiKhoan, string vaiTro)
    {
        var expires = DateTime.UtcNow.AddMinutes(_o.AccessMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            Expires = expires,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", maTaiKhoan.ToString()),
                new Claim("role", vaiTro)
            }),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.Key)),
                SecurityAlgorithms.HmacSha256)
        };
        return (_handler.CreateToken(descriptor), expires);
    }

    public async Task<(bool Valid, long? MaTaiKhoan, string? VaiTro)> ValidateAccessTokenAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return (false, null, null);

        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _o.Issuer,
            ValidateAudience = true,
            ValidAudience = _o.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        });

        if (!result.IsValid)
            return (false, null, null);

        var sub = result.Claims.TryGetValue("sub", out var subVal) ? subVal?.ToString() : null;
        var role = result.Claims.TryGetValue("role", out var roleVal) ? roleVal?.ToString() : null;

        return long.TryParse(sub, out var id) ? (true, id, role) : (false, null, null);
    }

    public static string NewRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public static string NewOtpCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
}
