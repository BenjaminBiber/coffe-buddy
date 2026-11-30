using Microsoft.AspNetCore.SignalR.Client;

namespace CoffeeBuddy.Client;

/// <summary>Wartezeiten 0, 2, 5, 10, 30 s, danach unbegrenzt alle 30 s.</summary>
public sealed class ReconnectPolicy : IRetryPolicy
{
    private static readonly TimeSpan[] Delays =
        [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    public static TimeSpan DelayFor(long previousRetryCount) =>
        Delays[(int)Math.Clamp(previousRetryCount, 0, Delays.Length - 1)];

    public TimeSpan? NextRetryDelay(RetryContext retryContext) => DelayFor(retryContext.PreviousRetryCount);
}
