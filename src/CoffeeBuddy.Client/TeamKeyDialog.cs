using System.Windows;
using System.Windows.Controls;

namespace CoffeeBuddy.Client;

/// <summary>Fragt beim Start nach dem Team-Schlüssel, wenn keiner gespeichert ist.</summary>
public sealed class TeamKeyDialog : Window
{
    private readonly TextBox _input = new() { MinWidth = 260, Margin = new Thickness(0, 6, 0, 10) };

    public TeamKeyDialog()
    {
        Title = "Coffee Buddy";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var ok = new Button { Content = "Speichern", IsDefault = true, MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Click += (_, _) => { if (TeamKey.Length > 0) DialogResult = true; };

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Team-Schlüssel eingeben:" });
        panel.Children.Add(_input);
        panel.Children.Add(ok);
        Content = panel;
        Loaded += (_, _) => _input.Focus();
    }

    public string TeamKey => _input.Text.Trim();
}
