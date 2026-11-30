using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Messages;

/// <summary>Öffnet den Nachrichten-Dialog; höchstens einer, ist er offen, werden Person und Emotion nur übernommen. UI-Thread.</summary>
public sealed class MessageComposer(IBuddyConnection connection, BuddyDirectory directory, MessageSender sender)
{
    private MessageComposeWindow? _window;

    public void Compose(string[] preselected, Emotion emotion)
    {
        if (_window is { } open)
        {
            open.Preset(preselected, emotion);
            open.Activate();
            return;
        }
        var online = directory.Buddies
            .Where(b => b.Online && !string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(b => b.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        _window = new MessageComposeWindow(sender, online, preselected, emotion);
        _window.Closed += (_, _) => _window = null;
        _window.Show();
        _window.Activate();
    }
}
