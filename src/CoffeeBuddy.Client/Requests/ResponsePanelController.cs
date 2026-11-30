using System.Windows;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Öffnet das Panel nach dem Verschicken und bei jeder neuen Antwort; hält es bei Änderungen aktuell.</summary>
public sealed class ResponsePanelController
{
    private readonly ResponsePanelViewModel _viewModel;
    private ResponsePanelWindow? _window;

    public ResponsePanelController(OutgoingRequestStore store, ResponsePanelViewModel viewModel)
    {
        _viewModel = viewModel;
        store.Sent += _ => OnUi(Show);
        store.ResponseArrived += (_, _) => OnUi(Show);
        store.Changed += () => OnUi(() => _window?.Refresh());
    }

    /// <summary>Zeigt das Panel, falls es aktive Anfragen gibt. UI-Thread.</summary>
    public void Show()
    {
        _viewModel.Refresh();
        if (!_viewModel.HasActive) return;
        if (_window is not null) return;
        _window = new ResponsePanelWindow(_viewModel);
        _window.Closed += (_, _) => _window = null;
        _window.Show();
    }

    private static void OnUi(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);
}
