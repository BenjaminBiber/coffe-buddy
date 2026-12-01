using System.Windows;
using System.Windows.Controls;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Messages;

/// <summary>Nachricht verfassen: Empfänger ankreuzen, Emotion wählen, optional kurzer Text.</summary>
public sealed class MessageComposeWindow : Window
{
    private readonly MessageSender _sender;
    private readonly Dictionary<string, CheckBox> _recipients = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Emotion, RadioButton> _emotions = [];
    private readonly TextBox _text = new()
    {
        MaxLength = BuddyMessage.MaxTextLength, Width = 300, Height = 60, Margin = new Thickness(0, 4, 0, 2),
        TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };
    private readonly TextBlock _counter = new() { HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.6 };
    private readonly TextBlock _error = new() { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 };
    private readonly Button _send = new() { Content = "Senden", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };

    private readonly TextBlock _replyTo = new()
    {
        FontStyle = FontStyles.Italic, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, MaxWidth = 300,
        Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed,
    };

    private readonly GifPicker _gif;

    public MessageComposeWindow(MessageSender sender, IReadOnlyList<BuddyInfo> buddies, IEnumerable<string> preselected, Emotion emotion,
        Func<string, Task<IReadOnlyList<GifInfo>>> searchGifs)
    {
        _sender = sender;
        _gif = new GifPicker(searchGifs);
        Title = "Nachricht schicken";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(_replyTo);

        panel.Children.Add(new TextBlock { Text = "An:", FontWeight = FontWeights.Bold });
        var people = new WrapPanel { MaxWidth = 300, Margin = new Thickness(0, 4, 0, 10) };
        if (buddies.Count == 0) people.Children.Add(new TextBlock { Text = "Niemand sonst online", Opacity = 0.6 });
        foreach (var buddy in buddies)
        {
            var box = new CheckBox { Content = buddy.DisplayName, ToolTip = buddy.UserId, Margin = new Thickness(0, 0, 12, 4) };
            box.Checked += (_, _) => Validate();
            box.Unchecked += (_, _) => Validate();
            _recipients[buddy.UserId] = box;
            people.Children.Add(box);
        }
        panel.Children.Add(people);

        panel.Children.Add(new TextBlock { Text = "Gefühl:", FontWeight = FontWeights.Bold });
        var feelings = new WrapPanel { MaxWidth = 300, Margin = new Thickness(0, 4, 0, 10) };
        foreach (var e in MessageTexts.All)
        {
            var radio = new RadioButton { Content = MessageTexts.Label(e), GroupName = "emotion", Margin = new Thickness(0, 0, 12, 4) };
            _emotions[e] = radio;
            feelings.Children.Add(radio);
        }
        panel.Children.Add(feelings);

        panel.Children.Add(new TextBlock { Text = "Text (optional):", FontWeight = FontWeights.Bold });
        _text.TextChanged += (_, _) => UpdateCounter();
        panel.Children.Add(_text);
        panel.Children.Add(_counter);
        panel.Children.Add(_gif);
        panel.Children.Add(_error);

        var cancel = new Button { Content = "Abbrechen", IsCancel = true, MinWidth = 80 };
        _send.Click += async (_, _) => await SendAsync();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        buttons.Children.Add(_send);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);

        Content = panel;
        Preset(preselected, emotion);
        UpdateCounter();
        Loaded += (_, _) => _text.Focus();
    }

    /// <summary>Empfänger dazu ankreuzen und Emotion setzen (auch bei schon offenem Fenster).</summary>
    public void Preset(IEnumerable<string> preselected, Emotion emotion)
    {
        foreach (var id in preselected)
            if (_recipients.TryGetValue(id, out var box)) box.IsChecked = true;
        _emotions[emotion].IsChecked = true;
        Validate();
    }

    /// <summary>Zeigt, worauf geantwortet wird („Antwort auf: Bob: Kaffee?“).</summary>
    public void SetReplyTo(string quote)
    {
        Title = "Antworten";
        _replyTo.Text = $"Antwort auf: {quote}";
        _replyTo.Visibility = Visibility.Visible;
    }

    private IReadOnlyList<string> Selected => _recipients.Where(r => r.Value.IsChecked == true).Select(r => r.Key).ToList();

    private Emotion SelectedEmotion => _emotions.First(e => e.Value.IsChecked == true).Key;

    private void Validate() => _send.IsEnabled = Selected.Count > 0;

    private void UpdateCounter() => _counter.Text = $"{_text.Text.Length}/{BuddyMessage.MaxTextLength}";

    private async Task SendAsync()
    {
        if (Selected.Count == 0) return;
        _send.IsEnabled = false;
        _error.Text = "";
        try
        {
            await _sender.SendAsync(Selected, SelectedEmotion, _text.Text, _gif.SelectedId);
            Close();
        }
        catch (Exception ex)
        {
            _error.Text = RequestTexts.Error(ex);
            Validate();
        }
    }
}
