using System.Security.Cryptography;
using System.Text;

namespace ProjectV.Core.Api;

/// <summary>Every path except /health needs the token, also paths that do not exist.</summary>
public static class Token
{
    public const string PublicPath = "/health";
    public const int MinimumLength = 32;

    public static void UseToken(this IApplicationBuilder app, string token)
    {
        var expected = Hash($"Bearer {token}");
        app.Use(async (context, next) =>
        {
            if (context.Request.Path == PublicPath ||
                CryptographicOperations.FixedTimeEquals(Hash(context.Request.Headers.Authorization.ToString()), expected))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        });
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
