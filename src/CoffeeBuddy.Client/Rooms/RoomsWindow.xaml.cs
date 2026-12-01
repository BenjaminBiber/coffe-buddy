using System.Windows;

namespace CoffeeBuddy.Client.Rooms;

/// <summary>Dünnes Fenster für <see cref="RoomsViewModel"/>. Beim ersten Start modal: endet mit dem gewählten Raum.</summary>
public partial class RoomsWindow : Window
{
    public RoomsWindow(RoomsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Finished += room =>
        {
            Room = room;
            DialogResult = true;
        };
        Loaded += (_, _) => (string.IsNullOrEmpty(viewModel.ServerUrl) ? ServerBox : CodeBox).Focus();
    }

    /// <summary>Beim ersten Start: der gewählte Raum (nur bei <c>DialogResult == true</c>).</summary>
    public SavedRoom? Room { get; private set; }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>Rückfrage mit Ja/Nein über diesem Fenster.</summary>
    public bool Ask(string question) =>
        MessageBox.Show(this, question, "Coffee Buddy", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
