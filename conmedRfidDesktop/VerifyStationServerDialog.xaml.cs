using System.Windows;
using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Persistence;

namespace conmedRfidDesktop;

public partial class VerifyStationServerDialog : Window
{
    public VerifyStationServerDialog()
    {
        InitializeComponent();

        var settings = VerifyStationSettingsStore.Load();
        HostTextBox.Text = settings.WriteStationHost ?? string.Empty;
        PortTextBox.Text = (settings.MongoPort > 0 ? settings.MongoPort : MongoDbSettings.DefaultMongoPort)
            .ToString();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var hostError = VerifyStationSettingsStore.TryValidateWriteStationHost(HostTextBox.Text);
        if (hostError is not null)
        {
            MessageBox.Show(this, hostError, "Servidor de datos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var portError = VerifyStationSettingsStore.TryValidateMongoPort(PortTextBox.Text);
        if (portError is not null)
        {
            MessageBox.Show(this, portError, "Servidor de datos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var host = HostTextBox.Text.Trim();
        var port = string.IsNullOrWhiteSpace(PortTextBox.Text)
            ? MongoDbSettings.DefaultMongoPort
            : int.Parse(PortTextBox.Text.Trim());

        try
        {
            await MongoDbConnectionProbe.EnsureAvailableAsync(
                VerifyStationSettingsStore.BuildConnectionString(host, port),
                MongoDbSettings.DefaultDatabaseName);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "Servidor de datos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        VerifyStationSettingsStore.Save(new VerifyStationSettings
        {
            WriteStationHost = host,
            MongoPort = port,
        });

        AppServices.RefreshMongoConnection();

        MessageBox.Show(
            this,
            $"Configuracion guardada. Conectando a {host}:{port}.",
            "Servidor de datos",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        DialogResult = true;
        Close();
    }
}
