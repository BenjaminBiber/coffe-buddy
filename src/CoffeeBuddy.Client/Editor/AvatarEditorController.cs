using System.Windows;
using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Editor;

/// <summary>Öffnet den Editor (höchstens ein Fenster, nicht modal) mit dem gespeicherten Rezept.</summary>
public sealed class AvatarEditorController(AvatarProfile profile, ILogger<AvatarEditorController> logger) : IAvatarEditorOpener
{
    private AvatarEditorWindow? _window;

    public void Open(string? greeting = null) => Application.Current?.Dispatcher.BeginInvoke(() => Show(greeting));

    private async Task LoadUnlocksAsync(AvatarEditorViewModel viewModel)
    {
        var unlocked = await profile.GetUnlocksAsync();
        if (unlocked.Count > 0) viewModel.SetUnlocked(unlocked);   // läuft auf dem UI-Thread weiter
    }

    private void Show(string? greeting)
    {
        if (_window is not null)
        {
            _window.Activate();
            return;
        }
        var viewModel = new AvatarEditorViewModel(profile.Current(), greeting: greeting);
        _window = new AvatarEditorWindow(viewModel, profile);
        _window.Closed += (_, _) => _window = null;
        _ = LoadUnlocksAsync(viewModel);
        _window.Show();
        _window.Activate();
        logger.LogInformation("Avatar-Editor geöffnet{Onboarding}", greeting is null ? "" : " (erster Start)");
    }
}

/// <summary>Tray-Eintrag „Avatar bearbeiten …“.</summary>
public sealed class EditAvatarMenu(IAvatarEditorOpener opener) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.EditAvatar;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes() => [new MenuNode("Avatar bearbeiten …") { Click = () => opener.Open() }];
}

public static class AvatarEditorServiceCollectionExtensions
{
    /// <summary>Avatar-Editor: Profil, Fenster, Onboarding beim ersten Start und Tray-Eintrag.</summary>
    public static IServiceCollection AddAvatarEditor(this IServiceCollection services) => services
        .AddSingleton<AvatarProfile>()
        .AddSingleton<AvatarEditorController>()
        .AddSingleton<IAvatarEditorOpener>(sp => sp.GetRequiredService<AvatarEditorController>())
        .AddSingleton<AvatarOnboarding>()
        .AddSingleton<ITrayMenuContributor, EditAvatarMenu>();

    /// <summary>Onboarding vor dem Verbindungsaufbau anmelden, damit es die erste Buddy-Liste sieht.</summary>
    public static void StartAvatarEditor(this IServiceProvider services) => services.GetRequiredService<AvatarOnboarding>();
}
