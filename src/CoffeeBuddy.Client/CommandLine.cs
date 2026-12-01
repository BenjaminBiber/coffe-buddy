namespace CoffeeBuddy.Client;

/// <summary>Kommandozeile: <c>--user &lt;id&gt; --data &lt;ordner&gt; --server &lt;url&gt; --gallery</c> (Fake-User zum Testen);
/// <c>--restart</c> setzt der Client selbst beim Neustart nach einem Raum-Wechsel.</summary>
public sealed record CommandLine(string UserId, string DataDir, string? ServerUrl, bool Gallery, bool Restarted = false)
{
    public static string DefaultDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CoffeeBuddy");

    public static CommandLine Parse(IReadOnlyList<string> args) => Parse(args, Environment.UserName, DefaultDataDir);

    public static CommandLine Parse(IReadOnlyList<string> args, string defaultUser, string defaultDataDir)
    {
        string user = defaultUser, data = defaultDataDir;
        string? server = null;
        bool gallery = false, restarted = false;

        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--user": user = Value(args, ref i); break;
                case "--data": data = Value(args, ref i); break;
                case "--server": server = Value(args, ref i).TrimEnd('/'); break;
                case "--gallery": gallery = true; break;
                case AppRestart.Flag: restarted = true; break;
                default: throw new ArgumentException($"Unbekanntes Argument „{args[i]}“.");
            }
        }

        if (string.IsNullOrWhiteSpace(user)) throw new ArgumentException("--user darf nicht leer sein.");
        return new CommandLine(user.Trim().ToLowerInvariant(), Path.GetFullPath(data), server, gallery, restarted);
    }

    private static string Value(IReadOnlyList<string> args, ref int i)
    {
        if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"{args[i]} braucht einen Wert.");
        return args[++i];
    }
}
