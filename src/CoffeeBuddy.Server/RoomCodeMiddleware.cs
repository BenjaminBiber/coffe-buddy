using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Lässt Anfragen unter <see cref="HubRoutes.Buddy"/> nur mit gültigem Raum-Code (Header oder Query <c>key</c>) durch;
/// ohne Code geht es in den offenen Bereich, sofern der Server einen hat.</summary>
public class RoomCodeMiddleware(RequestDelegate next, RoomStore rooms)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments(HubRoutes.Buddy))
            return next(context);

        if (rooms.Find(context.Request) is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
