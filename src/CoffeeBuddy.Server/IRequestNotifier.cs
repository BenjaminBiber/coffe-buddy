using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;

namespace CoffeeBuddy.Server;

/// <summary>Erreicht alle Verbindungen eines Nutzers; in Tests ohne SignalR ersetzbar.</summary>
public interface IRequestNotifier
{
    IBuddyClient User(string userId);
}

public class HubRequestNotifier(IHubContext<BuddyHub, IBuddyClient> hub) : IRequestNotifier
{
    public IBuddyClient User(string userId) => hub.Clients.Group(BuddyHub.UserGroup(userId));
}
