using System.Windows;

namespace PokeIdleDeck.Views;

// Keep confirmation buttons in the selected language even when Windows uses another one.
public partial class DeckDialog : Window
{
    private DeckDialog(Window owner, string message, string title, bool confirm)
    {
        InitializeComponent();
        Owner = owner;
        Title = title;
        Message.Text = message;
        CancelButton.Content = Ui.Choose("Não", "No");
        AcceptButton.Content = confirm ? Ui.Choose("Sim", "Yes") : "OK";
        CancelButton.Visibility = confirm ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsDefault = confirm;
        AcceptButton.IsDefault = !confirm;
    }

    internal static bool Confirm(Window owner, string message, string title) =>
        new DeckDialog(owner, message, title, true).ShowDialog() == true;

    internal static void ShowInfo(Window owner, string message, string title) =>
        new DeckDialog(owner, message, title, false).ShowDialog();

    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
