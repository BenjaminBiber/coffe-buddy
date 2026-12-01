using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Rooms;

/// <summary>Ein gemerkter Raum in der Liste.</summary>
public sealed class RoomItem(SavedRoom room, bool isCurrent)
{
    public SavedRoom Room { get; } = room;
    public string Name => Room.Name;
    public string ServerUrl => Room.ServerUrl;
    public string Code => Room.Code;
    public bool IsCurrent { get; } = isCurrent;
    /// <summary>Offener Bereich „Alle“: kein Code zum Kopieren, nicht verlassbar.</summary>
    public bool IsLobby => Room.IsLobby;
    public bool CanSwitch => !IsCurrent;
    public bool CanCopy => !IsLobby;
    public bool CanLeave => !IsLobby;
    public string LeaveLabel => IsCurrent ? "Verlassen" : "Entfernen";
}

/// <summary>
/// Raum-Verwaltung: der offene Bereich „Alle“ und gemerkte Räume (wechseln, Code kopieren, verlassen) sowie ein Formular
/// zum Beitreten oder Erstellen. Beim ersten Start (<see cref="IsSetup"/>) fragt das Fenster nur nach dem Server
/// (<see cref="ConnectAsync"/>) und endet mit dem offenen Bereich.
/// Ohne WPF-Abhängigkeiten außer <see cref="ICommand"/>; Rückfragen, Zwischenablage und Neustart kommen von außen.
/// </summary>
public sealed class RoomsViewModel : INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private readonly CommandLine _cli;
    private readonly RoomApi _api;
    private string _serverUrl;
    private bool _creating;
    private string _code = "", _name = "", _createKey = "", _error = "", _setupCode = "";
    private bool _busy, _needsCode;
    private SavedRoom? _added;
    private bool _addedCreated;

    public RoomsViewModel(AppSettings settings, CommandLine cli, RoomApi api, bool isSetup)
    {
        _settings = settings;
        _cli = cli;
        _api = api;
        IsSetup = isSetup;
        _serverUrl = settings.ServerUrl;

        SwitchCommand = new RelayCommand(p => { if (p is RoomItem item) SwitchTo(item.Room); });
        CopyCodeCommand = new RelayCommand(p => { if (p is RoomItem item) CopyCode(item.Room); });
        LeaveCommand = new RelayCommand(p => { if (p is RoomItem item) Leave(item); });
        SubmitCommand = new RelayCommand(_ => _ = SubmitAsync());
        ConnectCommand = new RelayCommand(_ => _ = ConnectAsync());
        CopyAddedCodeCommand = new RelayCommand(_ => { if (_added is { } room) CopyCode(room); });
        UseAddedCommand = new RelayCommand(_ => { if (_added is { } room) SwitchTo(room); });
        Reload();
    }

    /// <summary>Erster Start: noch kein Raum, das Fenster ist modal und endet mit <see cref="Finished"/>.</summary>
    public bool IsSetup { get; }
    public bool IsManage => !IsSetup;

    public ObservableCollection<RoomItem> Rooms { get; } = [];
    public bool HasRooms => Rooms.Count > 0;

    /// <summary>Fragt nach (Text) und liefert true bei „Ja“. Standard: immer ja (Tests).</summary>
    public Func<string, bool> Confirm { get; init; } = _ => true;
    /// <summary>Legt Text in die Zwischenablage.</summary>
    public Action<string> SetClipboard { get; init; } = _ => { };
    /// <summary>Startet die App neu (nach einem Wechsel).</summary>
    public Action Restart { get; init; } = () => { };

    /// <summary>Beim ersten Start: ein Raum ist gewählt, das Fenster kann schließen.</summary>
    public event Action<SavedRoom>? Finished;

    public string ServerUrl { get => _serverUrl; set => Set(ref _serverUrl, value); }
    /// <summary>Erster Start: Raum-Code, nur nötig, wenn der Server keinen offenen Bereich hat (<see cref="NeedsCode"/>).</summary>
    public string SetupCode { get => _setupCode; set => Set(ref _setupCode, value); }
    /// <summary>Erster Start: der Server lässt ohne Code niemanden hinein, also das Code-Feld zeigen.</summary>
    public bool NeedsCode { get => _needsCode; private set => Set(ref _needsCode, value); }
    public string Code { get => _code; set => Set(ref _code, value); }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string CreateKey { get => _createKey; set => Set(ref _createKey, value); }
    public string Error { get => _error; private set => Set(ref _error, value); }
    public string Status { get; private set; } = "";

    public bool IsJoining
    {
        get => !_creating;
        set { if (value) SetMode(false); }
    }

    public bool IsCreating
    {
        get => _creating;
        set { if (value) SetMode(true); }
    }

    public string SubmitLabel => _creating ? "Erstellen" : "Beitreten";

    public bool IsBusy
    {
        get => _busy;
        private set { Set(ref _busy, value); OnPropertyChanged(nameof(IsIdle)); }
    }

    public bool IsIdle => !_busy;

    /// <summary>Gerade beigetretener oder erstellter Raum (Hinweis-Karte).</summary>
    public SavedRoom? Added
    {
        get => _added;
        private set
        {
            Set(ref _added, value);
            OnPropertyChanged(nameof(HasAdded));
            OnPropertyChanged(nameof(AddedTitle));
            OnPropertyChanged(nameof(AddedText));
            OnPropertyChanged(nameof(AddedCanSwitch));
        }
    }

    public bool HasAdded => _added is not null;
    public bool AddedWasCreated => _addedCreated;
    public string UseAddedLabel => IsSetup ? "Los geht's" : "Jetzt wechseln";
    public bool AddedCanSwitch => _added is not null && !_added.SameAs(_settings.ServerUrl, _settings.RoomCode);
    public string AddedTitle => _added is null ? "" : _addedCreated ? $"Raum „{_added.Name}“ erstellt" : $"Raum „{_added.Name}“ hinzugefügt";
    public string AddedText => _added is null ? "" : _addedCreated
        ? "Gib deinem Team die Server-Adresse und diesen Code. Wer beides hat, kann beitreten. Du findest den Code jederzeit hier wieder."
        : "Der Raum steht jetzt in deiner Liste.";

    public ICommand SwitchCommand { get; }
    public ICommand CopyCodeCommand { get; }
    public ICommand LeaveCommand { get; }
    public ICommand SubmitCommand { get; }
    public ICommand CopyAddedCodeCommand { get; }
    public ICommand UseAddedCommand { get; }
    public ICommand ConnectCommand { get; }

    /// <summary>Erster Start: Server prüfen und in den offenen Bereich „Alle“ gehen (oder mit Code in einen Raum).</summary>
    public async Task ConnectAsync()
    {
        if (IsBusy) return;
        Error = "";
        IsBusy = true;
        try
        {
            var room = NeedsCode && SetupCode.Trim().Length > 0
                ? await _api.JoinAsync(ServerUrl, SetupCode)
                : await _api.ConnectAsync(ServerUrl);
            _settings.UseRoom(room);
            Save();
            Finished?.Invoke(room);
        }
        catch (RoomApiException ex)
        {
            if (ex.CodeRequired) NeedsCode = true;
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Beitreten bzw. Erstellen. Im Setup endet das Fenster beim Beitreten sofort, beim Erstellen nach „Los geht's“.</summary>
    public async Task SubmitAsync()
    {
        if (IsBusy) return;
        Error = "";
        IsBusy = true;
        try
        {
            var creating = _creating;
            var room = creating
                ? await _api.CreateAsync(ServerUrl, Name, CreateKey)
                : await _api.JoinAsync(ServerUrl, Code);
            _settings.Remember(room);
            Save();
            _addedCreated = creating;
            OnPropertyChanged(nameof(AddedWasCreated));
            Added = room;
            Code = "";
            Name = "";
            Reload();
            if (IsSetup && !creating) Finished?.Invoke(room);
        }
        catch (RoomApiException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Raum aktiv machen. Im Setup endet damit das Fenster, sonst startet die App neu.</summary>
    public void SwitchTo(SavedRoom room)
    {
        _settings.UseRoom(room);
        Save();
        if (IsSetup) Finished?.Invoke(room);
        else Restart();
    }

    private void Leave(RoomItem item)
    {
        if (item.IsLobby) return;
        var question = item.IsCurrent
            ? $"Raum „{item.Name}“ verlassen?\n\nCoffee Buddy startet danach neu, du bist dann wieder bei „{RoomRoutes.LobbyName}“. Mit dem Code kannst du später wieder beitreten."
            : $"Raum „{item.Name}“ aus der Liste entfernen?\n\nMit dem Code kannst du später wieder beitreten.";
        if (!Confirm(question)) return;

        _settings.Forget(item.Room);
        if (_added?.SameAs(item.ServerUrl, item.Code) == true) Added = null;
        if (item.IsCurrent)
        {
            // Forget hat den Raum-Code geleert: weiter geht's im offenen Bereich desselben Servers.
            Save();
            Restart();
            return;
        }
        Save();
        Reload();
    }

    private void CopyCode(SavedRoom room)
    {
        SetClipboard(room.Code);
        Status = $"Code von „{room.Name}“ kopiert.";
        OnPropertyChanged(nameof(Status));
    }

    private void SetMode(bool creating)
    {
        if (_creating == creating) return;
        _creating = creating;
        Error = "";
        OnPropertyChanged(nameof(IsJoining));
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(SubmitLabel));
    }

    private void Reload()
    {
        Rooms.Clear();
        var hasCurrent = !IsSetup && _settings.IsConfigured;
        if (hasCurrent)
            Rooms.Add(new RoomItem(SavedRoom.Lobby(_settings.ServerUrl), _settings.IsLobby));
        foreach (var room in _settings.Rooms)
            Rooms.Add(new RoomItem(room, hasCurrent && room.SameAs(_settings.ServerUrl, _settings.RoomCode)));
        OnPropertyChanged(nameof(HasRooms));
        OnPropertyChanged(nameof(AddedCanSwitch));
    }

    private void Save() => _settings.Save(_cli.DataDir);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        OnPropertyChanged(name);
    }
}
