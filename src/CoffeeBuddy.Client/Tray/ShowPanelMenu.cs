using System.Windows;
using CoffeeBuddy.Client.Requests;

namespace CoffeeBuddy.Client.Tray;

/// <summary>„Antworten anzeigen“ öffnet das Live-Panel wieder, solange eine eigene Anfrage aktiv ist.</summary>
public sealed class ShowPanelMenu(OutgoingRequestStore outgoing, ResponsePanelController panel) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.ResponsePanel;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes() =>
        outgoing.Active.Count == 0 ? [] : [new MenuNode("Antworten anzeigen") { Click = panel.Show }];
}
