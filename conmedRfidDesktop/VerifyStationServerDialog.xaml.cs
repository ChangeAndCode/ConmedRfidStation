using System.Diagnostics;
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

        var restart = MessageBox.Show(
            this,
            "La configuracion se guardo. Debes reiniciar la aplicacion para conectar al servidor.",
            "Servidor de datos",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Information);

        if (restart != MessageBoxResult.OK)
        {
            DialogResult = true;
            Close();
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            MessageBox.Show(
                this,
                "No se pudo reiniciar automaticamente. Cierra y abre la aplicacion manualmente.",
                "Servidor de datos",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            DialogResult = true;
            Close();
            return;
        }

        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
        Application.Current.Shutdown();
    }
}
