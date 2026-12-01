using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Editor;

/// <summary>Fragt nach dem Freischalt-Code für eine Premium-Option und löst ihn über den Server ein.</summary>
public sealed class UnlockCodeDialog : Window
{
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x3A, 0x2A, 0x2E));
    private static readonly Brush Paper = new SolidColorBrush(Color.FromRgb(0xFF, 0xF7, 0xE6));

    private readonly Func<string, Task<RedeemResult?>> _redeem;
    private readonly TextBox _code;
    private readonly TextBlock _status;
    private readonly Button _ok;

    /// <summary>Freigeschaltete Option nach erfolgreichem Einlösen, sonst null.</summary>
    public string? UnlockedItem { get; private set; }

    public UnlockCodeDialog(string label, string price, Func<string, Task<RedeemResult?>> redeem)
    {
        _redeem = redeem;
        Title = "Coffee Buddy – Premium freischalten";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Paper;
        FontFamily = new FontFamily("Consolas");

        _code = new TextBox { Width = 260, FontSize = 16, Padding = new Thickness(6, 4, 6, 4), BorderBrush = Ink, BorderThickness = new Thickness(3),
            CharacterCasing = CharacterCasing.Upper, MaxLength = 24, ToolTip = "XXXX-XXXX-XXXX-XXXX" };
        _status = new TextBlock { Margin = new Thickness(0, 8, 0, 0), Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 };
        _ok = Button("Freischalten", isDefault: true);
        _ok.Click += async (_, _) => await RedeemAsync();
        var cancel = Button("Abbrechen", isDefault: false);
        cancel.IsCancel = true;

        Content = new StackPanel
        {
            Margin = new Thickness(18),
            Children =
            {
                new TextBlock { Text = $"🔒 {label}", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Ink },
                new TextBlock
                {
                    Text = $"Premium-Outfit für {price}. Den Freischalt-Code bekommst du nach dem Kauf beim Betreiber deines " +
                           "Coffee-Buddy-Servers; er schaltet das Outfit dauerhaft für dich frei.",
                    TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Margin = new Thickness(0, 6, 0, 12), Foreground = Ink,
                },
                _code,
                _status,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0),
                    Children = { _ok, cancel } },
            },
        };
        Loaded += (_, _) => _code.Focus();
    }

    private static Button Button(string text, bool isDefault) => new()
    {
        Content = text, IsDefault = isDefault, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0),
        Background = isDefault ? new SolidColorBrush(Color.FromRgb(0x4C, 0x9A, 0x5C)) : Paper, Foreground = isDefault ? Brushes.White : Ink,
        BorderBrush = Ink, BorderThickness = new Thickness(3), FontWeight = FontWeights.Bold, Cursor = System.Windows.Input.Cursors.Hand,
    };

    private async Task RedeemAsync()
    {
        if (string.IsNullOrWhiteSpace(_code.Text)) { _status.Text = "Bitte den Code eingeben."; return; }
        _ok.IsEnabled = false;
        _status.Text = "";
        var result = await _redeem(_code.Text);
        _ok.IsEnabled = true;
        _status.Text = Message(result);
        if (result is { Status: RedeemStatus.Ok, Item: { } item })
        {
            UnlockedItem = item;
            DialogResult = true;
        }
    }

    /// <summary>Hinweis zum Ergebnis; leer bei Erfolg.</summary>
    public static string Message(RedeemResult? result) => result?.Status switch
    {
        null => "Der Server ist gerade nicht erreichbar – bitte später noch mal.",
        RedeemStatus.Ok => "",
        RedeemStatus.Used => "Dieser Code wurde schon von jemand anderem eingelöst.",
        _ => "Der Code ist ungültig. Bitte prüfen (Format XXXX-XXXX-XXXX-XXXX).",
    };
}
