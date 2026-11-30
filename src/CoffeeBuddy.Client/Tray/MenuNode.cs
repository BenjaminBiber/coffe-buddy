using System.Windows;
using System.Windows.Controls;

namespace CoffeeBuddy.Client.Tray;

/// <summary>
/// UI-freie Beschreibung eines Menüeintrags, damit der Menüaufbau ohne WPF testbar ist.
/// <see cref="ToWpf"/> macht daraus MenuItem bzw. Separator.
/// </summary>
public sealed record MenuNode(string Header)
{
    public static MenuNode Separator { get; } = new("—") { IsSeparator = true, IsEnabled = false };

    public bool IsSeparator { get; init; }
    public bool IsEnabled { get; init; } = true;
    public string? ToolTip { get; init; }
    public Action? Click { get; init; }
    public IReadOnlyList<MenuNode> Children { get; init; } = [];

    /// <summary>Kind mit dem Titel (Tests).</summary>
    public MenuNode Child(string header) => Children.First(c => c.Header == header);

    public static MenuNode Info(string text) => new(text) { IsEnabled = false };

    public FrameworkElement ToWpf()
    {
        if (IsSeparator) return new Separator();
        var item = new MenuItem { Header = Header, IsEnabled = IsEnabled, ToolTip = ToolTip };
        if (Click is { } click) item.Click += (_, _) => click();
        foreach (var child in Children) item.Items.Add(child.ToWpf());
        return item;
    }
}
