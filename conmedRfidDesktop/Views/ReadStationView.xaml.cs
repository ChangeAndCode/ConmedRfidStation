using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Legacy;
using ConMedRfid.Core.Rfid;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class ReadStationView : UserControl
{
    private readonly RfidSerialService _rfid = new();
    private readonly TagProgrammingService _programming;
    private readonly PartConfigCatalogService _partCatalog = AppServices.PartConfigCatalog;
    private List<PartConfigOption> _partOptions = [];

    public ReadStationView()
    {
        InitializeComponent();
        _programming = AppServices.CreateProgrammingService(_rfid);
        RefreshPorts();
    }

    private async void ReadStationView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async void ReloadData_Click(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async Task ReloadDataAsync()
    {
        try
        {
            _partOptions = await _partCatalog.LoadLegacyOptionsAsync();
            PartNumberCombo.ItemsSource = _partOptions;

            if (_partOptions.Count > 0)
            {
                PartNumberCombo.SelectedIndex = 0;
            }

            if (_partOptions.Count == 0)
            {
                SetStatus(
                    "MongoDB respondio pero no hay part configs legacy. Ejecuta: cd conmedRfidBackend && npm run seed:legacy",
                    Brushes.DarkGoldenrod);
                return;
            }

            SetStatus(
                $"Cargados {_partOptions.Count} part numbers desde MongoDB.",
                Brushes.Black);
        }
        catch (Exception ex)
        {
            SetStatus($"No se pudo cargar MongoDB: {ex.Message}", Brushes.DarkRed);
        }
    }

    private void RefreshPorts_Click(object sender, RoutedEventArgs e) => RefreshPorts();

    private void RefreshPorts()
    {
        var selected = ComPortCombo.SelectedItem as string;
        ComPortCombo.Items.Clear();

        foreach (var port in RfidSerialService.GetPortNames().OrderBy(static name => name))
        {
            ComPortCombo.Items.Add(port);
        }

        if (!string.IsNullOrWhiteSpace(selected))
        {
            ComPortCombo.SelectedItem = selected;
        }
        else if (ComPortCombo.Items.Count > 0)
        {
            ComPortCombo.SelectedIndex = 0;
        }
    }

    private void PartNumberCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PartNumberCombo.SelectedItem is not PartConfigOption option)
        {
            return;
        }

        BackendPartTextBox.Text = option.BackendPartNumber;
        InitLifeTextBox.Text = option.InitialLifeMinutes.ToString();
        RemLifeTextBox.Text = option.RemainingLifeMinutes.ToString();
    }

    private void VerifyTag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ComPortCombo.SelectedItem is not string || string.IsNullOrWhiteSpace((string)ComPortCombo.SelectedItem))
            {
                throw new InvalidOperationException("SELECT COM PORT, CAN'T READ");
            }

            if (PartNumberCombo.SelectedItem is not PartConfigOption option)
            {
                throw new InvalidOperationException("SELECT PART NO");
            }

            EnsurePortSelected();
            SetStatus("READING...", Brushes.DarkGoldenrod);

            var snapshot = _rfid.ReadTagSnapshot();
            TagIdTextBox.Text = snapshot.TagId;

            var decoded = LegacyTagCodec.DecodePayload(snapshot.PayloadHex);
            AuthCodeTextBox.Text = decoded.AuthCode;
            LotTextBox.Text = decoded.Lot;
            DateCodeTextBox.Text = decoded.DateCode;

            SetStatus("VERIFYING...", Brushes.DarkGoldenrod);

            var verification = _programming.VerifyReadStation(
                option.LegacyRfidPartNumber,
                option.LifeConfig,
                snapshot.PayloadHex);

            if (verification.IsSuccess)
            {
                SetStatus(verification.Message, Brushes.DarkGreen);
            }
            else
            {
                SetStatus(verification.Message, Brushes.DarkRed);
            }
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void EnsurePortSelected()
    {
        if (ComPortCombo.SelectedItem is not string portName || string.IsNullOrWhiteSpace(portName))
        {
            throw new InvalidOperationException("Selecciona un puerto COM.");
        }

        if (!_rfid.IsOpen || !string.Equals(_rfid.PortName, portName, StringComparison.OrdinalIgnoreCase))
        {
            _rfid.PortName = portName;
        }
    }

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }
}
