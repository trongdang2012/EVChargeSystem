using System.Security.Claims;
using System.Text;
using EVCharge.Shared.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

namespace EVCharge.Shared;

/// <summary>Cấu hình chung cho mọi dịch vụ: JWT, ProblemDetails, OpenAPI + Scalar, /health.</summary>
public static class ServiceDefaults
{
    public static WebApplicationBuilder AddEvChargeDefaults(this WebApplicationBuilder builder)
    {
        var jwtSection = builder.Configuration.GetSection(JwtOptions.Section);
        builder.Services.Configure<JwtOptions>(jwtSection);
        var jwt = jwtSection.Get<JwtOptions>() ?? new JwtOptions();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false; // giữ nguyên tên claim: "sub", "role"
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });
        builder.Services.AddAuthorization();
        builder.Services.AddProblemDetails();   // lỗi trả về theo chuẩn ProblemDetails
        builder.Services.AddOpenApi();
        return builder;
    }

    public static WebApplication UseEvChargeDefaults(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();               // /openapi/v1.json
            app.MapScalarApiReference();    // /scalar
        }

        app.MapGet("/health", () => Results.Ok(new { status = "ok", service = app.Environment.ApplicationName }))
           .AllowAnonymous();
        return app;
    }

    /// <summary>maTaiKhoan của người gọi (claim "sub" trong JWT).</summary>
    public static long? GetAccountId(this ClaimsPrincipal user)
        => long.TryParse(user.FindFirst("sub")?.Value, out var id) ? id : null;
}
