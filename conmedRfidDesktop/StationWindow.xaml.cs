using System.Windows;
using conmedRfidDesktop.Views;
using ConMedRfid.Infrastructure.Configuration;

namespace conmedRfidDesktop;

public enum StationKind
{
    Write,
    Verify,
}

public partial class StationWindow : Window
{
    private readonly StationKind _kind;

    public StationWindow(StationKind kind)
    {
        _kind = kind;
        InitializeComponent();

        if (kind == StationKind.Write)
        {
            Title = "Estación de programación";
            HeaderTextBlock.Text = "Programación RFID";
            StationContentHost.Content = new WriteStationView();
            RefreshProgrammingSessionUi();
            return;
        }

        Title = "Estación de verificación";
        HeaderTextBlock.Text = "Verificación RFID";
        ProgrammingSessionPanel.Visibility = Visibility.Collapsed;
        VerifyServerPanel.Visibility = Visibility.Visible;
        RefreshVerifyServerSummary();
        StationContentHost.Content = new ReadStationView();
    }

    private void RefreshVerifyServerSummary()
    {
        var settings = VerifyStationSettingsStore.Load();
        if (string.IsNullOrWhiteSpace(settings.WriteStationHost))
        {
            VerifyServerSummaryTextBlock.Text = "Servidor: local (configurar IP escritura)";
            return;
        }

        var port = settings.MongoPort > 0 ? settings.MongoPort : MongoDbSettings.DefaultMongoPort;
        VerifyServerSummaryTextBlock.Text = $"Servidor: {settings.WriteStationHost}:{port}";
    }

    private void ConfigureServer_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new VerifyStationServerDialog
        {
            Owner = this,
        };

        if (dialog.ShowDialog() == true)
        {
            RefreshVerifyServerSummary();
        }
    }

    private void RefreshProgrammingSessionUi()
    {
        if (_kind != StationKind.Write)
        {
            return;
        }

        var user = AppSession.Current;
        var isAuthenticated = user is not null;

        SessionTextBlock.Visibility = isAuthenticated ? Visibility.Visible : Visibility.Collapsed;
        LoginButton.Visibility = isAuthenticated ? Visibility.Collapsed : Visibility.Visible;
        AdminPanelButton.Visibility = isAuthenticated ? Visibility.Visible : Visibility.Collapsed;
        LogoutButton.Visibility = isAuthenticated ? Visibility.Visible : Visibility.Collapsed;

        SessionTextBlock.Text = isAuthenticated
            ? $"Sesion: {user!.Username} ({user.Role})"
            : string.Empty;
    }

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        if (App.ShowLogin(this))
        {
            RefreshProgrammingSessionUi();
        }
    }

    private void AdminPanel_Click(object sender, RoutedEventArgs e)
    {
        if (AppSession.Current is null)
        {
            return;
        }

        App.ShowAdminPanel(this);
        RefreshProgrammingSessionUi();
    }

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        AppSession.Clear();
        RefreshProgrammingSessionUi();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Close();
}
