using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Legacy;
using ConMedRfid.Core.Rfid;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class WriteStationView : UserControl
{
    private readonly RfidSerialService _rfid = new();
    private readonly TagProgrammingService _programming;
    private readonly PartConfigCatalogService _partCatalog = AppServices.PartConfigCatalog;
    private readonly ServiceOrderManagementService _serviceOrders = AppServices.ServiceOrderManagement;
    private readonly ProgrammingRecordRepository _records = AppServices.ProgrammingRecords;
    private List<PartConfigOption> _partOptions = [];
    private TagProgrammingSessionValues? _lastSession;
    private string? _lastRecordId;

    public WriteStationView()
    {
        InitializeComponent();
        _programming = AppServices.CreateProgrammingService(_rfid);
        RefreshPorts();
    }

    private async void WriteStationView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async void ReloadData_Click(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async Task ReloadDataAsync()
    {
        try
        {
            _partOptions = await _partCatalog.LoadLegacyOptionsAsync();
            var orders = await _serviceOrders.ListAvailableForProgrammingAsync();

            PartNumberCombo.ItemsSource = _partOptions;
            ServiceOrderCombo.ItemsSource = orders;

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
                $"Cargados {_partOptions.Count} part numbers y {orders.Count} ordenes abiertas desde MongoDB.",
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

    private async void WriteTag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ValidateWriteInputs();
            EnsurePortSelected();
            SetStatus("WRITING...", Brushes.DarkGoldenrod);

            var option = (PartConfigOption)PartNumberCombo.SelectedItem;
            var mapping = await _partCatalog.ResolveMappingAsync(option.BackendPartNumber);
            var (lifeConfig, authCodeAdjustments) = await _partCatalog.ResolveProgrammingConfigAsync(option);
            var lot = LotTextBox.Text.Trim();
            var dateCode = DateCodeTextBox.Text.Trim();
            var tagId = _rfid.ReadTagId();
            TagIdTextBox.Text = tagId;

            var session = _programming.PrepareProgrammingSession(
                mapping,
                lifeConfig,
                authCodeAdjustments,
                lot,
                dateCode,
                tagId);
            _lastSession = session;
            AuthCodeTextBox.Text = session.AuthCode;
            InitLifeTextBox.Text = session.InitialLifeMinutes.ToString();
            RemLifeTextBox.Text = session.RemainingLifeMinutes.ToString();
            BackendPartTextBox.Text = session.BackendPartNumber;

            _programming.WritePreparedPayload(tagId, session.PayloadHex);

            var serviceOrder = (ServiceOrderCombo.SelectedItem as ServiceOrderProgrammingOption)?.Order;
            var savedRecord = await _records.CompleteProgrammingAsync(new CompleteProgrammingRecordInput(
                null,
                session.BackendPartNumber,
                session.LegacyRfidPartNumber,
                option.PartConfigId,
                serviceOrder?.Id,
                serviceOrder?.Folio,
                session.Lot,
                session.DateCode,
                tagId,
                session.AuthCode,
                session.PayloadHex,
                _rfid.PortName));

            _lastRecordId = savedRecord.Id;
            SetStatus("WRITE COMPLETE", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void ReadVerify_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_lastSession is null)
            {
                throw new InvalidOperationException("Primero ejecuta Write Tag para tener valores de referencia.");
            }

            EnsurePortSelected();
            SetStatus("READING...", Brushes.DarkGoldenrod);

            var snapshot = _rfid.ReadTagSnapshot();
            TagIdTextBox.Text = snapshot.TagId;

            var verification = _programming.VerifyWriteStation(_lastSession, snapshot.PayloadHex);

            if (verification.IsSuccess)
            {
                SetStatus(verification.Message, Brushes.DarkGreen);

                if (!string.IsNullOrWhiteSpace(_lastRecordId))
                {
                    await _records.MarkVerifiedAsync(_lastRecordId);
                }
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

    private void ValidateWriteInputs()
    {
        if (ComPortCombo.SelectedItem is not string || string.IsNullOrWhiteSpace((string)ComPortCombo.SelectedItem))
        {
            throw new InvalidOperationException("MISSING COM PORT, CAN'T WRITE");
        }

        if (PartNumberCombo.SelectedItem is not PartConfigOption)
        {
            throw new InvalidOperationException("MISSING PART NO., CAN'T WRITE");
        }

        if (string.IsNullOrWhiteSpace(LotTextBox.Text))
        {
            throw new InvalidOperationException("MISSING LOT NUMBER, CAN'T WRITE");
        }

        if (string.IsNullOrWhiteSpace(DateCodeTextBox.Text))
        {
            throw new InvalidOperationException("MISSING DATE CODE, CAN'T WRITE");
        }

        if (!LotTextBox.Text.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("Lot Number must only contain numbers.");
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
