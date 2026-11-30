using System.Security.Cryptography;
using System.Text;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Options;

namespace CoffeeBuddy.Server;

/// <summary>Lässt Anfragen unter <see cref="HubRoutes.Buddy"/> nur mit gültigem Team-Schlüssel (Header oder Query <c>key</c>) durch.</summary>
public class TeamKeyMiddleware(RequestDelegate next, IOptions<CoffeeBuddyOptions> options)
{
    private readonly byte[] _expected = Encoding.UTF8.GetBytes(options.Value.TeamKey);

    public Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments(HubRoutes.Buddy))
            return next(context);

        string? key = context.Request.Headers[HubRoutes.TeamKeyHeader];
        if (string.IsNullOrEmpty(key))
            key = context.Request.Query["key"];

        if (key is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), _expected))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
