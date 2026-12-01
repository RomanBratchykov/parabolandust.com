using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Platform.ServiceDefaults.Authentication;

namespace Platform.Aggregator.Tests;

internal static class TestAuthContext
{
    private const string Issuer = "parabolandust-auth";
    private const string Audience = "parabolandust-api";
    private const string Secret = "lab9-test-signing-key-at-least-32-bytes-long";

    public static void Configure(HostApplicationBuilder builder)
    {
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "IdentityJwt",
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience,
            ["Jwt:SecretKey"] = Secret
        });
        builder.Services.AddPlatformAuthentication(builder.Configuration, builder.Environment);
    }

    public static void AttachCaller(IServiceProvider services)
    {
        var token = CreateToken();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Authorization = $"Bearer {token}";
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
    }

    private static string CreateToken()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim("sub", "test-user-1"),
                new Claim("unique_name", "test-admin"),
                new Claim("role", "Admin")
            ],
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
