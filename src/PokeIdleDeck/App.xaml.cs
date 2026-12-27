using System.IO;
using System.Windows;
using PokeIdleDeck.Services;
using PokeIdleDeck.Views;

namespace PokeIdleDeck;

public partial class App : Application
{
    private FileStream? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var directory = SettingsStore.DefaultDirectory;
        try
        {
            Directory.CreateDirectory(directory);
            _instance = File.Open(Path.Combine(directory, "deck.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.SetLanguage(new SettingsStore(directory).Load(out _).Language);
            MessageBox.Show(Ui.Choose("O deck já está aberto ou a pasta de dados locais está indisponível.",
                "The deck is already running or its local folder is unavailable."),
                "pokeidle-deck", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var window = new MainWindow(new SettingsStore(directory));
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
