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
            RefreshStationSessionUi();
            return;
        }

        Title = "Estación de verificación";
        HeaderTextBlock.Text = "Verificación RFID";
        VerifyServerPanel.Visibility = Visibility.Visible;
        RefreshVerifyServerSummary();
        StationContentHost.Content = new ReadStationView();
        RefreshStationSessionUi();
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

    private async void ConfigureServer_Click(object sender, RoutedEventArgs e)
    {
        if (AppSession.Current is null && !App.ShowLogin(this))
        {
            return;
        }

        var dialog = new VerifyStationServerDialog
        {
            Owner = this,
        };

        if (dialog.ShowDialog() == true)
        {
            RefreshVerifyServerSummary();
            await RefreshStationContentAsync();
        }
    }

    private void VerificationReports_Click(object sender, RoutedEventArgs e)
    {
        if (AppSession.Current is null && !App.ShowLogin(this))
        {
            return;
        }

        var window = new Window
        {
            Title = "Reportes de verificacion",
            Width = 1000,
            Height = 700,
            MinWidth = 860,
            MinHeight = 560,
            Owner = this,
            Content = new VerificationReportsView(),
        };

        window.ShowDialog();
    }

    private void RefreshStationSessionUi()
    {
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
            RefreshStationSessionUi();
        }
    }

    private async void AdminPanel_Click(object sender, RoutedEventArgs e)
    {
        if (AppSession.Current is null)
        {
            return;
        }

        App.ShowAdminPanel(this);
        RefreshStationSessionUi();
        await RefreshStationContentAsync();
    }

    private async Task RefreshStationContentAsync()
    {
        switch (StationContentHost.Content)
        {
            case WriteStationView writeView:
                await writeView.ReloadFromDatabaseAsync();
                break;
            case ReadStationView readView:
                await readView.ReloadFromDatabaseAsync();
                break;
        }
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        AppSession.Clear();
        RefreshStationSessionUi();
        await RefreshStationContentAsync();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Close();
}
