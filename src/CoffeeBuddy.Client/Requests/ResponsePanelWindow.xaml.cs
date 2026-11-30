using System.Windows;
using System.Windows.Threading;

namespace CoffeeBuddy.Client.Requests;

/// <summary>
/// Dünnes Fenster für <see cref="ResponsePanelViewModel"/>: unten rechts über dem Tray, ohne Fokus zu stehlen.
/// Aktualisiert den Countdown jede Sekunde und schließt sich, sobald keine Anfrage mehr aktiv ist.
/// </summary>
public partial class ResponsePanelWindow : Window
{
    private readonly ResponsePanelViewModel _viewModel;
    private readonly DispatcherTimer _timer;

    public ResponsePanelWindow(ResponsePanelViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, (_, _) => Refresh(), Dispatcher);
        SizeChanged += (_, _) => PlaceAboveTray();
        Closed += (_, _) => _timer.Stop();
    }

    public void Refresh()
    {
        _viewModel.Refresh();
        if (!_viewModel.HasActive) Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        PlaceAboveTray();
        _timer.Start();
    }

    private void PlaceAboveTray()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 8;
        Top = area.Bottom - ActualHeight - 8;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
