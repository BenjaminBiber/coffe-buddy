using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Messages;

/// <summary>Sichtbare Texte rund um Nachrichten mit Emotion.</summary>
public static class MessageTexts
{
    /// <summary>Reihenfolge im Dialog.</summary>
    public static IReadOnlyList<Emotion> All { get; } = [Emotion.Happy, Emotion.Wave, Emotion.Sad, Emotion.Dance, Emotion.Backflip, Emotion.Karate];

    public static string Label(Emotion emotion) => emotion switch
    {
        Emotion.Happy => "Freude",
        Emotion.Sad => "Traurig",
        Emotion.Backflip => "Salto",
        Emotion.Karate => "Karate",
        Emotion.Dance => "Tanzen",
        Emotion.Spin => "Wirbelsturm",
        _ => "Winken",
    };

    /// <summary>Easter Egg: bei diesem Text (Groß-/Kleinschreibung, Satzzeichen und Leerzeichen egal) wirbelt der Avatar statt der gewählten Emotion.</summary>
    public const string SpinPhrase = "jump up whip back kick around and spin";

    public static bool IsSpinPhrase(string? text) =>
        text != null && string.Join(' ', new string(text.ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)) == SpinPhrase;

    /// <summary>Was der Avatar beim Empfänger spielt.</summary>
    public static Emotion EffectiveEmotion(BuddyMessage message) => IsSpinPhrase(message.Text) ? Emotion.Spin : message.Emotion;

    /// <summary>Vorbelegte Emotion einer Antwort: dieselbe wie die der Nachricht, außer sie steht nicht im Dialog (Easter Egg).</summary>
    public static Emotion ReplyEmotion(Emotion received) => All.Contains(received) ? received : Emotion.Happy;

    /// <summary>Blase ohne eigenen Text: „Bob freut sich!“</summary>
    public static string Default(string name, Emotion emotion) => emotion switch
    {
        Emotion.Happy => $"{name} freut sich!",
        Emotion.Sad => $"{name} ist traurig …",
        Emotion.Backflip => $"{name} schlägt einen Salto!",
        Emotion.Karate => $"{name} zeigt dir Karate. Hai-ya!",
        Emotion.Dance => $"{name} tanzt für dich!",
        Emotion.Spin => $"{name} wirbelt herum!",
        _ => $"{name} winkt dir zu!",
    };

    /// <summary>Sprechblase beim Empfänger: „Bob: Danke für den Kaffee!“ bzw. der Standardtext.</summary>
    public static string Bubble(BuddyMessage message) =>
        string.IsNullOrWhiteSpace(message.Text)
            ? Default(message.FromDisplayName, message.Emotion)
            : $"{message.FromDisplayName}: {message.Text}";

    /// <summary>Rückmeldung an den Absender nach dem Senden.</summary>
    public static (string Title, string Text) Sent(IReadOnlyList<string> reachedNames, IReadOnlyList<string> notReachedNames) =>
        notReachedNames.Count == 0
            ? ("Nachricht verschickt", $"An {Join(reachedNames)}")
            : reachedNames.Count == 0
                ? ("Nachricht nicht zugestellt", $"{Join(notReachedNames)} {(notReachedNames.Count == 1 ? "ist" : "sind")} gerade nicht erreichbar")
                : ("Nachricht verschickt", $"An {Join(reachedNames)}; nicht erreichbar: {Join(notReachedNames)}");

    private static string Join(IReadOnlyList<string> names) =>
        names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " und " + names[^1];
}
