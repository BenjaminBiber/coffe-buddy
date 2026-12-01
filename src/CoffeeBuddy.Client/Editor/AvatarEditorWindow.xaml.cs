using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace CoffeeBuddy.Client.Editor;

/// <summary>
/// Avatar-Editor im Pixel-Stil des Konfigurators. Logik im <see cref="AvatarEditorViewModel"/>;
/// hier nur Zwischenablage, Speichern/Abbrechen, kurze Hinweise und das Blinzeln der Vorschau.
/// </summary>
public partial class AvatarEditorWindow : Window
{
    private readonly AvatarEditorViewModel _viewModel;
    private readonly AvatarProfile _profile;
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _blinkTimer;
    private DateTime _blinkUntil = DateTime.MinValue;

    public AvatarEditorWindow(AvatarEditorViewModel viewModel, AvatarProfile profile)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _profile = profile;
        DataContext = viewModel;
        GreetingCard.Visibility = viewModel.Greeting is null ? Visibility.Collapsed : Visibility.Visible;
        viewModel.UnlockRequested += OnUnlockRequested;

        _statusTimer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Normal, (_, _) => ShowStatus(""), Dispatcher);
        _statusTimer.Stop();
        // Blinzeln wie im Konfigurator: ab und zu für 150 ms, frühestens 2,6 s nach dem letzten Mal.
        _blinkTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Background, (_, _) => Blink(), Dispatcher);
        Closed += (_, _) => { _statusTimer.Stop(); _blinkTimer.Stop(); };
        Loaded += (_, _) => { _blinkTimer.Start(); NameBox.Focus(); NameBox.SelectAll(); };
    }

    private void Blink()
    {
        var now = DateTime.UtcNow;
        if (now > _blinkUntil.AddMilliseconds(2600) && Random.Shared.NextDouble() < 0.036) _blinkUntil = now.AddMilliseconds(150);
        var blink = now < _blinkUntil;
        if (Preview.Blink != blink) Preview.Blink = blink;
    }

    private void ShowStatus(string text)
    {
        StatusText.Text = text;
        _statusTimer.Stop();
        if (text.Length > 0) _statusTimer.Start();
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_viewModel.CopyRecipe());
            ShowStatus("Rezept kopiert");
        }
        catch (COMException)
        {
            ShowStatus("Zwischenablage belegt – bitte noch mal");
        }
    }

    private void OnPasteClick(object sender, RoutedEventArgs e)
    {
        string text;
        try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (COMException) { text = ""; }
        ShowStatus(_viewModel.PasteRecipe(text) ? "Rezept übernommen" : "Kein Rezept in der Zwischenablage");
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        SaveButton.IsEnabled = false;
        var online = await _profile.SaveAsync(_viewModel.Recipe);
        if (!online)
            MessageBox.Show(this, "Dein Avatar ist lokal gespeichert. Der Server ist gerade nicht erreichbar – " +
                "der Avatar wird beim nächsten Verbinden übertragen.", "Coffee Buddy");
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnUnlockRequested(OptionTile tile)
    {
        var dialog = new UnlockCodeDialog(tile.Label, tile.Price ?? "", _profile.RedeemAsync) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.UnlockedItem is not { } item) return;
        _viewModel.Unlock(tile.Key, item);
        ShowStatus($"{tile.Label} freigeschaltet");
    }
}
