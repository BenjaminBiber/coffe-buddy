using System.Text.Json;
using CoffeeBuddy.Client.Editor;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tests;

public class AvatarEditorViewModelTests
{
    private static AvatarEditorViewModel Create(AvatarRecipe? recipe = null, int seed = 1) =>
        new(recipe ?? new AvatarRecipe { Name = "Alice" }, new Random(seed));

    [Fact]
    public void Sections_FollowConfiguratorOrder_WithAllCatalogOptions()
    {
        var vm = Create();

        Assert.Equal(["Haut", "Haare", "Bart", "Brille", "Kopfbedeckung", "Hals", "Extras im Gesicht", "Oberteil", "Hose & Schuhe", "Strümpfe & Schuhe", "Getränke"],
            vm.Sections.Select(s => s.Title));
        Assert.Equal(AvatarCatalog.Hairstyles.Select(o => o.Label), vm.Section("hair").Tiles.Select(t => t.Label));
        Assert.Equal(AvatarCatalog.Hats.Select(o => o.Id), vm.Section("hat").Tiles.Select(t => t.Id));
        Assert.Equal(AvatarCatalog.PantsStyles.Select(o => o.Id), vm.Section("pants").Tiles.Select(t => t.Id));
        Assert.Equal(AvatarCatalog.Legwear.Select(o => o.Id), vm.Section("legs").Tiles.Select(t => t.Id));
        Assert.Empty(vm.Sections[0].Tiles);
        Assert.Equal(["Farbe", "Akzentfarbe"], vm.Section("top").ColorRows.Select(r => r.Label));
        Assert.Equal(AvatarCatalog.Swatches.Shoes, vm.Section("pants").ColorRows[1].Swatches.Select(s => s.Hex));
        Assert.Equal(RigCatalogIds(), vm.Animations.Select(a => a.Id));
        Assert.Equal(AvatarCatalog.Drinks.Select(o => o.Id), vm.Section("drink").Tiles.Select(t => t.Id));
        Assert.Equal(AvatarCatalog.Items.Except(AvatarCatalog.Drinks).Select(i => i.Id), vm.Items.Select(i => i.Id));
        Assert.Contains(vm.Items, i => i.Id == "syringe");
        Assert.DoesNotContain(vm.Items, i => i.Id == "wine");
    }

    private static IEnumerable<string> RigCatalogIds() => Avatar.Rig.RigCatalog.Anims.Select(a => a.Id);

    [Fact]
    public void SelectTile_ChangesRecipe_AndMarksTile()
    {
        var vm = Create();
        var tile = vm.Section("hat").Tiles.Single(t => t.Id == "crown");

        vm.SelectTileCommand.Execute(tile);

        Assert.Equal("crown", vm.Recipe.Hat);
        Assert.True(tile.IsSelected);
        Assert.Single(vm.Section("hat").Tiles, t => t.IsSelected);
    }

    [Fact]
    public void TilePreview_ShowsOptionOnCurrentRecipe_HeadTilesWithoutItem()
    {
        var vm = Create(new AvatarRecipe { Name = "Alice", Top = "hoodie", Item = "water" });

        var beanie = vm.Section("hat").Tiles.Single(t => t.Id == "beanie");
        var shirt = vm.Section("top").Tiles.Single(t => t.Id == "shirt");

        Assert.Equal("beanie", beanie.PreviewRecipe.Hat);
        Assert.Equal("hoodie", beanie.PreviewRecipe.Top);
        Assert.Equal("none", beanie.PreviewRecipe.Item);
        Assert.Equal(TileCrop.Head, beanie.Crop);
        Assert.Equal("shirt", shirt.PreviewRecipe.Top);
        Assert.Equal("water", shirt.PreviewRecipe.Item);
        Assert.Equal(TileCrop.Body, shirt.Crop);

        vm.SetColor("top", "#123456");
        Assert.Equal("#123456", shirt.PreviewRecipe.Colors.Top);
    }

    [Fact]
    public void TilePreview_IgnoresName_SoTypingDoesNotRerenderTiles()
    {
        var vm = Create();
        var before = vm.Section("hair").Tiles[0].PreviewRecipe;

        vm.Name = "Zoe";

        Assert.Same(before, vm.Section("hair").Tiles[0].PreviewRecipe);
        Assert.Equal("Zoe", vm.Recipe.Name);
        Assert.Equal("Zoe will Kaffee!", vm.Bubble);
    }

    [Fact]
    public void Swatch_SetsColor_ForAllRowsOfTheMaterial()
    {
        var vm = Create();
        var row = vm.Section("hat").ColorRows.Single();
        var swatch = row.Swatches.Single(s => s.Hex == "#4c9a5c");

        vm.SelectSwatchCommand.Execute(swatch);

        Assert.Equal("#4c9a5c", vm.Recipe.Colors.Accent);
        foreach (var accent in vm.Sections.SelectMany(s => s.ColorRows).Where(r => r.Material == "accent"))
        {
            Assert.Equal("#4c9a5c", accent.Hex);
            Assert.True(accent.Swatches.Single(s => s.Hex == "#4c9a5c").IsSelected);
        }
    }

    [Theory]
    [InlineData("#A1B2C3", "#a1b2c3")]
    [InlineData("a1b2c3", "#a1b2c3")]
    [InlineData(" #00ff00 ", "#00ff00")]
    public void HexInput_ValidValue_ColorsLive(string input, string expected)
    {
        var vm = Create();
        var row = vm.Section("hair").ColorRows.Single();

        row.Hex = input;

        Assert.Equal(expected, vm.Recipe.Colors.Hair);
        Assert.True(row.IsHexValid);
        Assert.Equal(expected, row.Current);
        Assert.All(row.Swatches, s => Assert.False(s.IsSelected));
    }

    [Theory]
    [InlineData("#12")]
    [InlineData("#gggggg")]
    [InlineData("")]
    public void HexInput_Invalid_KeepsColorAndText(string input)
    {
        var vm = Create();
        var row = vm.Section("hair").ColorRows.Single();

        row.Hex = input;

        Assert.Equal(new AvatarRecipe().Colors.Hair, vm.Recipe.Colors.Hair);
        Assert.False(row.IsHexValid);
        Assert.Equal(input, row.Hex);
    }

    [Fact]
    public void PremiumTile_IsLockedWithPrice_AndAsksForCodeInsteadOfSelecting()
    {
        var vm = Create();
        var maid = vm.Section("top").Tiles.Single(t => t.Id == "maid");
        OptionTile? asked = null;
        vm.UnlockRequested += t => asked = t;

        Assert.True(maid.IsLocked);
        Assert.Equal("9,99 €", maid.Price);
        Assert.All(vm.Section("top").Tiles.Where(t => t.Id != "maid"), t => Assert.False(t.IsLocked));

        vm.SelectTileCommand.Execute(maid);

        Assert.Same(maid, asked);
        Assert.Equal("sweater", vm.Recipe.Top);
    }

    [Fact]
    public void Unlock_SelectsTheOutfit_AndSetUnlockedOpensTheTile()
    {
        var vm = Create();
        vm.Unlock("top", "maid");

        Assert.Equal("maid", vm.Recipe.Top);
        Assert.False(vm.Section("top").Tiles.Single(t => t.Id == "maid").IsLocked);

        var other = Create();
        other.SetUnlocked(["maid"]);
        var asked = false;
        other.UnlockRequested += _ => asked = true;
        other.SelectTileCommand.Execute(other.Section("top").Tiles.Single(t => t.Id == "maid"));
        Assert.False(asked);
        Assert.Equal("maid", other.Recipe.Top);
    }

    [Fact]
    public void LockedOutfit_NeverComesFromRandomOrPaste()
    {
        var vm = Create(seed: 3);
        for (var i = 0; i < 300; i++)
        {
            vm.Randomize();
            Assert.NotEqual("maid", vm.Recipe.Top);
        }

        Assert.True(vm.PasteRecipe("""{ "top": "maid", "hat": "crown" }"""));
        Assert.Equal("sweater", vm.Recipe.Top);
        Assert.Equal("crown", vm.Recipe.Hat);

        vm.SetUnlocked(["maid"]);
        Assert.True(vm.PasteRecipe("""{ "top": "maid" }"""));
        Assert.Equal("maid", vm.Recipe.Top);
    }

    [Fact]
    public void Randomize_IsDeterministicPerSeed_KeepsNameAndItem_AndStaysValid()
    {
        var start = new AvatarRecipe { Name = "Alice", Item = "lunch" };
        var a = Create(start, seed: 42);
        var b = Create(start, seed: 42);

        a.Randomize();
        b.Randomize();

        Assert.Equal(Json(a.Recipe), Json(b.Recipe));
        Assert.Equal("Alice", a.Recipe.Name);
        Assert.Equal("lunch", a.Recipe.Item);
        Assert.Equal(Json(a.Recipe), Json(a.Recipe.Sanitize()));
    }

    [Fact]
    public void Randomize_CoversOptions_AndUsesOnlyFirstNineHairColors()
    {
        var vm = Create(seed: 7);
        var hairs = new HashSet<string>();
        var hairColors = new HashSet<string>();
        var beards = new HashSet<string>();
        var pants = new HashSet<string>();
        for (int i = 0; i < 500; i++)
        {
            vm.Randomize();
            hairs.Add(vm.Recipe.Hair);
            hairColors.Add(vm.Recipe.Colors.Hair);
            beards.Add(vm.Recipe.Beard);
            pants.Add(vm.Recipe.Pants);
            Assert.Contains(vm.Recipe.Colors.Top, AvatarCatalog.Swatches.Top);
        }

        Assert.Equal(AvatarCatalog.Hairstyles.Count, hairs.Count);
        Assert.Subset(AvatarCatalog.Swatches.Hair.Take(9).ToHashSet(), hairColors);
        Assert.Contains("none", beards);
        Assert.True(beards.Count > 2);
        Assert.Equal(AvatarCatalog.PantsStyles.Select(o => o.Id).Order(), pants.Order());
    }

    [Fact]
    public void Reset_RestoresDefault_ButKeepsName()
    {
        var vm = Create();
        vm.Randomize();
        vm.Name = "Zoe";

        vm.ResetCommand.Execute(null);

        Assert.Equal(Json(new AvatarRecipe { Name = "Zoe" }), Json(vm.Recipe));
        Assert.Equal("Zoe", vm.Name);
    }

    [Fact]
    public void CopyRecipe_IsConfiguratorJson()
    {
        var vm = Create(new AvatarRecipe { Name = "Alice", Hat = "crown" });

        var json = vm.CopyRecipe();

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(["name", "hair", "beard", "glasses", "hat", "neck", "extra", "top", "pants", "legs", "item", "drink", "colors"],
            doc.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["skin", "hair", "top", "pants", "shoes", "accent"],
            doc.RootElement.GetProperty("colors").EnumerateObject().Select(p => p.Name));
        Assert.Equal("crown", doc.RootElement.GetProperty("hat").GetString());
        Assert.Contains("\n  \"name\": \"Alice\"", json.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void PasteRecipe_FromConfigurator_IsApplied()
    {
        var vm = Create();
        const string fromBrowser = """
            {
              "name": "Ben",
              "hair": "afro",
              "beard": "full",
              "glasses": "sun",
              "hat": "none",
              "neck": "scarf",
              "extra": "none",
              "top": "hoodie",
              "pants": "shorts",
              "item": "water",
              "colors": { "skin": "#84523a", "hair": "#2e2a33", "top": "#C8504A", "pants": "#2e2c36", "shoes": "#ece8e4", "accent": "#e9b949" }
            }
            """;

        Assert.True(vm.PasteRecipe(fromBrowser));

        Assert.Equal("afro", vm.Recipe.Hair);
        Assert.Equal("full", vm.Recipe.Beard);
        Assert.Equal("shorts", vm.Recipe.Pants);
        Assert.Equal("#c8504a", vm.Recipe.Colors.Top);
        Assert.Equal("Ben", vm.Name);
        Assert.True(vm.Section("hair").Tiles.Single(t => t.Id == "afro").IsSelected);
    }

    [Fact]
    public void PasteRecipe_RoundTripsCopy()
    {
        var source = Create(seed: 3);
        source.Randomize();
        var target = Create(new AvatarRecipe { Name = "Other" });

        Assert.True(target.PasteRecipe(source.CopyRecipe()));

        Assert.Equal(Json(source.Recipe), Json(target.Recipe));
    }

    [Fact]
    public void PasteRecipe_SanitizesUnknownValues_AndKeepsNameIfMissing()
    {
        var vm = Create();

        Assert.True(vm.PasteRecipe("""{ "hair": "dreadlocks", "hat": "crown", "colors": { "skin": "red", "top": "#010203" } }"""));

        Assert.Equal("Alice", vm.Recipe.Name);
        Assert.Equal("messy", vm.Recipe.Hair);
        Assert.Equal("crown", vm.Recipe.Hat);
        Assert.Equal(new AvatarColors().Skin, vm.Recipe.Colors.Skin);
        Assert.Equal("#010203", vm.Recipe.Colors.Top);
    }

    [Theory]
    [InlineData("")]
    [InlineData("kein json")]
    [InlineData("[1,2]")]
    [InlineData("\"text\"")]
    public void PasteRecipe_Garbage_ChangesNothing(string text)
    {
        var vm = Create(new AvatarRecipe { Name = "Alice", Hat = "crown" });
        var before = Json(vm.Recipe);

        Assert.False(vm.PasteRecipe(text));

        Assert.Equal(before, Json(vm.Recipe));
    }

    [Fact]
    public void AnimationItemAndBackground_AreSelectable()
    {
        var vm = Create();

        vm.SelectAnimationCommand.Execute(vm.Animations.Single(a => a.Id == "wave"));
        vm.SelectItemCommand.Execute(vm.Items.Single(i => i.Id == "cigarette"));
        vm.SelectBackgroundCommand.Execute(vm.Backgrounds.Single(b => b.Label == "Dunkel"));

        Assert.Equal("wave", vm.Animation);
        Assert.True(vm.Animations.Single(a => a.Id == "wave").IsSelected);
        Assert.Equal("cigarette", vm.Recipe.Item);
        Assert.Equal("Alice will eine rauchen!", vm.Bubble);
        Assert.Equal("dark", vm.Background);
        Assert.Single(vm.Backgrounds, b => b.IsSelected);
    }

    [Fact]
    public void FavouriteDrink_IsSelectable_AndShownInHand_AndSurvivesReset()
    {
        var vm = Create();

        var drinks = vm.Section("drink");
        vm.SelectTileCommand.Execute(drinks.Tiles.Single(d => d.Id == "monster"));

        Assert.Equal("monster", vm.Recipe.Drink);
        Assert.Equal("monster", vm.Recipe.Item);
        Assert.Single(drinks.Tiles, d => d.IsSelected);
        Assert.Equal("Alice will Monster Ultra White!", vm.Bubble);
        // Vorschau der Kachel: das Getränk in der Hand
        Assert.Equal("wine", drinks.Tiles.Single(d => d.Id == "wine").PreviewRecipe.Item);

        vm.Reset();
        Assert.Equal("monster", vm.Recipe.Drink);
    }

    [Fact]
    public void Bubble_UsesBuddyForEmptyName()
    {
        var vm = Create();
        vm.Name = "";
        vm.SelectItemCommand.Execute(vm.Items.Single(i => i.Id == "none"));

        Assert.Equal("Buddy sagt Hallo!", vm.Bubble);
    }

    [Fact]
    public void Name_IsLimitedTo16Characters()
    {
        var vm = Create();
        vm.Name = "Ein sehr langer Name mit vielen Zeichen";

        Assert.Equal(16, vm.Recipe.Name.Length);
    }

    private static string Json(AvatarRecipe r) => JsonSerializer.Serialize(r, CoffeeBuddyJson.Options);
}

[Collection(DesktopWindowCollection.Name)]
public class AvatarEditorWindowTests
{
    private static void Sta(Action action)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    [Theory]
    [InlineData(TileCrop.Head, 92, 92)]
    [InlineData(TileCrop.Body, 92, 64)]
    [InlineData(TileCrop.Legs, 92, 52)]
    public void Thumbnail_IsCroppedAndNotEmpty(TileCrop crop, int width, int height)
    {
        var bitmap = RigThumbnail.Render(new AvatarRecipe(), crop);

        Assert.Equal(width, bitmap.PixelWidth);
        Assert.Equal(height, bitmap.PixelHeight);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        Assert.Contains(pixels.Where((_, i) => i % 4 == 3), a => a > 0);
    }

    [Fact]
    public void Window_ShowsATileForEveryCatalogOption_AndAllSwatches()
    {
        Sta(() =>
        {
            var vm = new AvatarEditorViewModel(new AvatarRecipe { Name = "Alice" }, greeting: AvatarOnboarding.Greeting);
            var dir = Path.Combine(Path.GetTempPath(), "cb-win-" + Guid.NewGuid().ToString("N"));
            var connection = new FakeBuddyConnection();
            var profile = new AvatarProfile(connection, new AppSettings(), new CommandLine("alice", dir, null, false),
                new BuddyDirectory(connection), Microsoft.Extensions.Logging.Abstractions.NullLogger<AvatarProfile>.Instance);
            var window = new AvatarEditorWindow(vm, profile)
            {
                WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
                Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
            };
            window.Show();
            window.UpdateLayout();
            var root = (System.Windows.FrameworkElement)window.Content;

            var buttons = Descendants(root).OfType<System.Windows.Controls.Button>().ToList();
            int options = AvatarCatalog.Hairstyles.Count + AvatarCatalog.Beards.Count + AvatarCatalog.Glasses.Count + AvatarCatalog.Hats.Count
                          + AvatarCatalog.Neck.Count + AvatarCatalog.Extras.Count + AvatarCatalog.Tops.Count + AvatarCatalog.PantsStyles.Count + AvatarCatalog.Legwear.Count
                          + AvatarCatalog.Drinks.Count;
            Assert.Equal(options, buttons.Count(b => b.DataContext is OptionTile));
            Assert.Equal(options, Descendants(root).OfType<RigThumbnail>().Count());
            Assert.Equal(vm.Sections.SelectMany(s => s.ColorRows).Sum(r => r.Swatches.Count), buttons.Count(b => b.DataContext is ColorSwatch));
            Assert.Equal(vm.Animations.Count + vm.Items.Count + vm.Backgrounds.Count, buttons.Count(b => b.DataContext is EditorChoice));
            Assert.Contains(Descendants(root).OfType<System.Windows.Controls.TextBlock>(), t => t.Text == AvatarOnboarding.Greeting);
            window.Close();
        });
    }

    private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    [Fact]
    public void TrayMenu_OffersEditAvatar()
    {
        var opener = new RecordingOpener();
        var node = Assert.Single(new EditAvatarMenu(opener).CreateNodes());

        Assert.Equal("Avatar bearbeiten …", node.Header);
        node.Click!();
        Assert.Equal(1, opener.Count);
    }

    private sealed class RecordingOpener : IAvatarEditorOpener
    {
        public int Count { get; private set; }
        public void Open(string? greeting = null) => Count++;
    }
}

public sealed class AvatarProfileTests : IDisposable
{
    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "cb-avatar-" + Guid.NewGuid().ToString("N"));
    private readonly FakeBuddyConnection _connection = new();
    private readonly AppSettings _settings = new() { DisplayName = "Alice" };
    private readonly BuddyDirectory _directory;
    private readonly AvatarProfile _profile;
    private readonly FakeEditorOpener _opener = new();

    public AvatarProfileTests()
    {
        _directory = new BuddyDirectory(_connection);
        _profile = new AvatarProfile(_connection, _settings, new CommandLine("alice", _dataDir, null, false), _directory,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AvatarProfile>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dataDir)) Directory.Delete(_dataDir, recursive: true);
    }

    private static BuddyInfo Me(AvatarRecipe? avatar) => new("alice", "Alice", new PresenceState(PresenceKind.Free, null), true, avatar);

    private AvatarOnboarding Onboarding() => new(_connection, _profile, _opener,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<AvatarOnboarding>.Instance);

    [Fact]
    public void Current_WithoutAnyRecipe_IsDefaultWithDisplayName()
    {
        Assert.Equal(new AvatarRecipe { Name = "Alice" }, _profile.Current());
    }

    [Fact]
    public void Current_PrefersLocalRecipe_ThenServer()
    {
        _connection.RaiseBuddies(Me(new AvatarRecipe { Name = "Server", Hat = "cap" }));
        Assert.Equal("cap", _profile.Current().Hat);

        _settings.Avatar = new AvatarRecipe { Name = "Lokal", Hat = "crown" };
        Assert.Equal("crown", _profile.Current().Hat);
    }

    [Fact]
    public async Task Save_SendsToServer_StoresInSettings_AndTakesNameAsDisplayName()
    {
        var recipe = new AvatarRecipe { Name = "Ali", Hat = "crown" };

        Assert.True(await _profile.SaveAsync(recipe));

        Assert.Equal(["SaveAvatar Ali", "SetDisplayName Ali"], _connection.Calls);
        Assert.Equal("crown", _connection.SavedAvatars.Single().Hat);
        Assert.Equal("Ali", _settings.DisplayName);
        var reloaded = AppSettings.Load(_dataDir, "x");
        Assert.Equal("Ali", reloaded.DisplayName);
        Assert.Equal(recipe, reloaded.Avatar);
    }

    [Fact]
    public async Task Save_EmptyName_UsesDisplayName_AndSanitizes()
    {
        await _profile.SaveAsync(new AvatarRecipe { Name = " ", Hair = "dreadlocks" });

        var saved = _connection.SavedAvatars.Single();
        Assert.Equal("Alice", saved.Name);
        Assert.Equal("messy", saved.Hair);
        Assert.Equal("Alice", _settings.DisplayName);
    }

    [Fact]
    public async Task Unlocks_ComeFromServer_AndRedeemReportsResult()
    {
        _connection.Codes["GOOD-CODE"] = new RedeemResult(RedeemStatus.Ok, "maid");
        _connection.Codes["USED-CODE"] = new RedeemResult(RedeemStatus.Used, null);

        Assert.Empty(await _profile.GetUnlocksAsync());
        Assert.Equal(RedeemStatus.Invalid, (await _profile.RedeemAsync("nix"))!.Status);
        Assert.Equal(RedeemStatus.Used, (await _profile.RedeemAsync("USED-CODE"))!.Status);
        Assert.Equal(new RedeemResult(RedeemStatus.Ok, "maid"), await _profile.RedeemAsync("  GOOD-CODE "));
        Assert.Equal(["maid"], await _profile.GetUnlocksAsync());
    }

    [Fact]
    public async Task Unlocks_Offline_AreEmpty_AndRedeemReturnsNull()
    {
        _connection.FailNext = new InvalidOperationException("nicht verbunden");
        Assert.Empty(await _profile.GetUnlocksAsync());
        _connection.FailNext = new InvalidOperationException("nicht verbunden");
        Assert.Null(await _profile.RedeemAsync("GOOD-CODE"));
        Assert.Contains("Server", UnlockCodeDialog.Message(null));
    }

    [Fact]
    public async Task Save_Offline_KeepsLocalCopy_AndReportsFalse()
    {
        _connection.FailNext = new InvalidOperationException("nicht verbunden");

        Assert.False(await _profile.SaveAsync(new AvatarRecipe { Name = "Ali", Hat = "crown" }));

        Assert.Equal("crown", AppSettings.Load(_dataDir, "x").Avatar?.Hat);
    }

    [Fact]
    public void Onboarding_FirstJoinWithoutAnyAvatar_OpensEditorOnce_WithGreeting()
    {
        using var onboarding = Onboarding();

        _connection.RaiseBuddies(Me(null));
        _connection.RaiseBuddies(Me(null));

        var greeting = Assert.Single(_opener.Opened);
        Assert.False(string.IsNullOrWhiteSpace(greeting));
        Assert.Empty(_connection.SavedAvatars);
    }

    [Fact]
    public void Onboarding_WaitsUntilOwnEntryArrives()
    {
        using var onboarding = Onboarding();

        _connection.RaiseBuddies(new BuddyInfo("bob", "Bob", new PresenceState(PresenceKind.Free, null), true, null));
        Assert.Empty(_opener.Opened);

        _connection.RaiseBuddies(Me(null));
        Assert.Single(_opener.Opened);
    }

    [Fact]
    public void Onboarding_LocalRecipeButNoneOnServer_UploadsLocal_WithoutEditor()
    {
        _settings.Avatar = new AvatarRecipe { Name = "Alice", Hat = "crown" };
        using var onboarding = Onboarding();

        _connection.RaiseBuddies(Me(null));

        Assert.Empty(_opener.Opened);
        Assert.Equal("crown", _connection.SavedAvatars.Single().Hat);
    }

    [Fact]
    public void Onboarding_UploadFailed_RetriesWithNextBuddyList()
    {
        _settings.Avatar = new AvatarRecipe { Name = "Alice", Hat = "crown" };
        using var onboarding = Onboarding();

        _connection.FailNext = new InvalidOperationException("weg");
        _connection.RaiseBuddies(Me(null));
        Assert.Empty(_connection.SavedAvatars);

        _connection.RaiseBuddies(Me(null));
        Assert.Single(_connection.SavedAvatars);
        Assert.Empty(_opener.Opened);
    }

    [Fact]
    public void Onboarding_ServerHasAvatar_StoresLocalCopy_WithoutEditor()
    {
        using var onboarding = Onboarding();

        _connection.RaiseBuddies(Me(new AvatarRecipe { Name = "Alice", Hat = "cap" }));

        Assert.Empty(_opener.Opened);
        Assert.Empty(_connection.SavedAvatars);
        Assert.Equal("cap", AppSettings.Load(_dataDir, "x").Avatar?.Hat);
    }

    private sealed class FakeEditorOpener : IAvatarEditorOpener
    {
        public List<string?> Opened { get; } = [];
        public void Open(string? greeting = null) => Opened.Add(greeting);
    }
}
