using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Eine Zeile im Panel: Person und ihr Stand; bei Später mit „passt“.</summary>
public sealed record PanelRow(Guid RequestId, string UserId, string Name, string Status, bool CanConfirm);

/// <summary>Eine eigene Anfrage im Panel.</summary>
public sealed class PanelRequest(Guid id) : INotifyPropertyChanged
{
    public Guid Id { get; } = id;

    public string Title { get; private set => Set(ref field, value); } = "";
    /// <summary>„noch 4:12“ bzw. „abgelaufen“.</summary>
    public string Countdown { get; private set => Set(ref field, value); } = "";
    public bool CanWithdraw { get; private set => Set(ref field, value); }
    public IReadOnlyList<PanelRow> Rows { get; private set => Set(ref field, value); } = [];
    /// <summary>Hinweis, solange es keine Zeilen gibt.</summary>
    public string? EmptyText { get; private set => Set(ref field, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Update(string title, string countdown, bool canWithdraw, IReadOnlyList<PanelRow> rows, string? emptyText)
    {
        Title = title;
        Countdown = countdown;
        CanWithdraw = canWithdraw;
        // Nur bei echter Änderung ersetzen, sonst gehen Klicks verloren, die gerade laufen.
        if (!Rows.SequenceEqual(rows)) Rows = rows;
        EmptyText = emptyText;
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>
/// Live-Panel des Absenders: je aktive eigene Anfrage Titel, Restzeit, Status je Person, „passt“ und „Zurückziehen“.
/// <see cref="Refresh"/> auf dem UI-Thread aufrufen (bei Änderungen im Store und jede Sekunde für den Countdown).
/// </summary>
public sealed class ResponsePanelViewModel : INotifyPropertyChanged
{
    private readonly OutgoingRequestStore _store;
    private readonly RequestTypeCatalog _types;
    private readonly BuddyDirectory _directory;
    private readonly UserActions _actions;
    private readonly TimeProvider _time;

    public ResponsePanelViewModel(OutgoingRequestStore store, RequestTypeCatalog types, BuddyDirectory directory,
        UserActions actions, TimeProvider time)
    {
        _store = store;
        _types = types;
        _directory = directory;
        _actions = actions;
        _time = time;
        ConfirmLaterCommand = new RelayCommand(p =>
        {
            if (p is PanelRow { CanConfirm: true } row)
                _ = _actions.RunAsync("„passt“ nicht verschickt", () => _store.AcceptLaterAsync(row.RequestId, row.UserId));
        });
        WithdrawCommand = new RelayCommand(p =>
        {
            if (p is PanelRequest request)
                _ = _actions.RunAsync("Zurückziehen fehlgeschlagen", () => _store.WithdrawAsync(request.Id));
        });
        Refresh();
    }

    public ObservableCollection<PanelRequest> Requests { get; } = [];

    public bool HasActive { get; private set { if (field == value) return; field = value; OnPropertyChanged(); } }

    /// <summary>Parameter: <see cref="PanelRow"/>.</summary>
    public ICommand ConfirmLaterCommand { get; }

    /// <summary>Parameter: <see cref="PanelRequest"/>.</summary>
    public ICommand WithdrawCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Refresh()
    {
        var now = _time.GetUtcNow();
        var active = _store.Active;

        for (var i = Requests.Count - 1; i >= 0; i--)
            if (active.All(r => r.Id != Requests[i].Id)) Requests.RemoveAt(i);

        foreach (var request in active)
        {
            var vm = Requests.FirstOrDefault(r => r.Id == request.Id);
            if (vm is null) Requests.Add(vm = new PanelRequest(request.Id));

            var label = _types.LabelOf(request.TypeId, _directory.MyAvatar);
            var to = request.Targets is { Length: > 0 } targets ? string.Join(", ", targets.Select(_directory.NameOf)) : "alle";
            var running = now < request.ExpiresAt;
            var rows = request.Recipients
                .Select(r => new PanelRow(request.Id, r.UserId, _directory.NameOf(r.UserId), StatusText(r), r.CanConfirm(now)))
                .ToList();
            vm.Update(
                $"{label} an {to}",
                running ? $"noch {RequestTexts.Remaining(request.ExpiresAt - now)}" : "abgelaufen",
                running,
                rows,
                rows.Count > 0 ? null : running ? "Noch keine Rückmeldung" : "Niemand erreicht");
        }

        HasActive = Requests.Count > 0;
    }

    public string StatusText(OutgoingRecipient recipient) => recipient.Phase switch
    {
        RecipientPhase.Delivered => "Zugestellt",
        RecipientPhase.Buffered => "Im Meeting",
        RecipientPhase.Away => "Nicht da",
        RecipientPhase.Accepted => "Angenommen",
        RecipientPhase.Declined => "Abgelehnt",
        RecipientPhase.Later => $"Später ({recipient.LaterMinutes} Min.)",
        RecipientPhase.Confirmed when recipient.LaterAt is { } at => $"Verabredet um {RequestTexts.ClockTime(at, _time)}",
        RecipientPhase.Confirmed => "Verabredet",
        _ => "Abgelaufen",
    };

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}
