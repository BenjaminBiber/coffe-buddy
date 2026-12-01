using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CoffeeBuddy.Avatar;
using CoffeeBuddy.Shared;
using H.NotifyIcon;
using Microsoft.Extensions.Hosting;

namespace CoffeeBuddy.Client.Tray;

/// <summary>Tray-Icon (Avatar mit Kaffeetasse aus dem Rig), Tooltip mit Verbindungszustand, Menü aus allen <see cref="ITrayMenuContributor"/>.</summary>
public sealed class TrayIconService(
    IEnumerable<ITrayMenuContributor> contributors,
    RoomConnections connection,
    BuddyDirectory directory,
    CommandLine cli,
    AppSettings settings,
    TrayNotifier notifier) : IHostedService
{
    private TaskbarIcon? _icon;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Application.Current.Dispatcher.Invoke(Create);
        connection.StatusChanged += _ => UpdateTooltip();
        connection.RoomsChanged += UpdateTooltip;
        directory.Changed += _ => UpdateTooltip();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Entfernt das Icon; auf dem UI-Thread aufrufen (App.OnExit).</summary>
    public void Close()
    {
        notifier.Icon = null;
        _icon?.Dispose();
        _icon = null;
    }

    private void Create()
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => Fill(menu);
        _icon = new TaskbarIcon
        {
            // Eigene Id pro Nutzer, sonst kollidieren mehrere Fake-User derselben Exe.
            Id = new Guid(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes("CoffeeBuddy-" + cli.UserId))),
            Icon = CreateIcon(),
            ContextMenu = menu,
            ToolTipText = TooltipText(),
        };
        Fill(menu);
        _icon.ForceCreate(enablesEfficiencyMode: false);
        notifier.Icon = _icon;
    }

    private void Fill(ContextMenu menu)
    {
        menu.Items.Clear();
        MenuItem? settingsMenu = null;
        int? lastSection = null;
        foreach (var contributor in contributors.Select(c => (c, Order: c.Order)).OrderBy(x => x.Order))
        {
            var items = contributor.c.CreateItems().ToList();
            if (items.Count == 0) continue;

            if (TrayMenuOrder.IsSetting(contributor.Order))
            {
                if (settingsMenu is null)
                {
                    settingsMenu = new MenuItem { Header = "Einstellungen" };
                    AddSection(menu, settingsMenu, TrayMenuOrder.Section(contributor.Order), ref lastSection);
                }
                foreach (var item in items) settingsMenu.Items.Add(item);
                continue;
            }

            var section = TrayMenuOrder.Section(contributor.Order);
            foreach (var item in items) AddSection(menu, item, section, ref lastSection);
        }
    }

    /// <summary>Hängt an und setzt eine Trennlinie, wenn ein neuer Abschnitt beginnt.</summary>
    private static void AddSection(ContextMenu menu, FrameworkElement item, int section, ref int? lastSection)
    {
        if (lastSection is { } last && last != section) menu.Items.Add(new Separator());
        lastSection = section;
        menu.Items.Add(item);
    }

    private void UpdateTooltip() =>
        Application.Current?.Dispatcher.BeginInvoke(() => { if (_icon is not null) _icon.ToolTipText = TooltipText(); });

    private string TooltipText()
    {
        var state = connection.Status switch
        {
            ConnectionStatus.Connected => $"verbunden, {directory.Buddies.Count(b => b.Online)} online",
            ConnectionStatus.Connecting => "verbinde …",
            _ => "getrennt",
        };
        var text = $"Coffee Buddy ({cli.UserId}, {settings.ActiveRoomNames}) – {state}";
        // Windows schneidet Tray-Tooltips nach 127 Zeichen ab; bei vielen Räumen lieber sauber kürzen.
        return text.Length <= 127 ? text : text[..126] + "…";
    }

    /// <summary>Default-Avatar mit Kaffeetasse als Icon (ICO mit PNG-Eintrag; H.NotifyIcon kann gerenderte Bitmaps nicht direkt).</summary>
    private static System.Drawing.Icon CreateIcon()
    {
        var bitmap = AvatarFrameCache.Render(new AvatarRecipe(), "idle", 0, itemOverride: "coffee");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);

        using var ico = new MemoryStream();
        using (var w = new BinaryWriter(ico, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)1);           // Header: Typ Icon, 1 Bild
            w.Write((byte)(bitmap.PixelWidth >= 256 ? 0 : bitmap.PixelWidth));
            w.Write((byte)(bitmap.PixelHeight >= 256 ? 0 : bitmap.PixelHeight));
            w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
            w.Write((int)png.Length); w.Write(22);                              // Größe, Offset hinter dem Verzeichnis
            w.Write(png.ToArray());
        }
        ico.Position = 0;
        return new System.Drawing.Icon(ico);
    }
}
