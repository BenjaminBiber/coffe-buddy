using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;

namespace CoffeeBuddy.Server;

/// <summary>Erreicht alle Verbindungen eines Nutzers; in Tests ohne SignalR ersetzbar.</summary>
public interface IRequestNotifier
{
    IBuddyClient User(string userId);
}

/// <summary>Erreicht einen Nutzer innerhalb eines Raums.</summary>
public class HubRequestNotifier(IHubContext<BuddyHub, IBuddyClient> hub, string roomId) : IRequestNotifier
{
    public IBuddyClient User(string userId) => hub.Clients.Group(Room.UserGroup(roomId, userId));
}
