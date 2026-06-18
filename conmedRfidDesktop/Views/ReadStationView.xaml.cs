using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Legacy;
using ConMedRfid.Core.Rfid;
using ConMedRfid.Infrastructure.Configuration;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Persistence;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class ReadStationView : UserControl
{
    private readonly RfidSerialService _rfid = new();
    private readonly TagProgrammingService _programming;
    private readonly PartConfigCatalogService _partCatalog = AppServices.PartConfigCatalog;
    private readonly ServiceOrderManagementService _serviceOrders = AppServices.ServiceOrderManagement;
    private readonly ActiveServiceOrderService _activeOrders = AppServices.ActiveServiceOrders;
    private readonly ProgrammingRecordRepository _records = AppServices.ProgrammingRecords;
    private List<PartConfigOption> _partOptions = [];
    private ServiceOrderWithProgress? _activeOrder;
    private PartConfigOption? _lockedPartOption;
    private ProgrammingRecordOption? _activeRecordOption;
    private bool _databaseAvailable;

    public ReadStationView()
    {
        InitializeComponent();
        _programming = AppServices.CreateProgrammingService(_rfid);
        RefreshPorts();
        IsVisibleChanged += ReadStationView_IsVisibleChanged;
    }

    public Task ReloadFromDatabaseAsync(bool refreshStatus = true) =>
        ReloadDataAsync(refreshStatus);

    private async void ReadStationView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded && e.NewValue is true)
        {
            await ReloadDataAsync();
        }
    }

    private async void ReadStationView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async Task ReloadDataAsync(bool refreshStatus = true)
    {
        try
        {
            AppServices.RefreshMongoConnection();
            await MongoDbConnectionProbe.EnsureAvailableAsync(
                AppServices.MongoSettings.ConnectionString,
                AppServices.MongoSettings.DatabaseName);
            _databaseAvailable = true;

            _partOptions = await _partCatalog.LoadLegacyOptionsAsync();

            if (_partOptions.Count == 0)
            {
                ClearActiveOrderDisplay();
                SetStatus(
                    "MongoDB respondio pero no hay part configs legacy. Ejecuta: cd conmedRfidBackend && npm run seed:legacy",
                    Brushes.DarkGoldenrod);
                return;
            }

            await ApplyActiveOrderAsync(refreshStatus);
        }
        catch (Exception ex)
        {
            _databaseAvailable = false;
            ClearActiveOrderDisplay();
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ApplyActiveOrderAsync(bool refreshStatus)
    {
        var resolution = await _activeOrders.TryResolveForVerificationAsync();
        if (resolution is null)
        {
            _activeOrder = null;
            _lockedPartOption = null;
            _activeRecordOption = null;
            ClearActiveOrderDisplay();
            if (refreshStatus)
            {
                SetStatus(ActiveServiceOrderService.NoActiveOrderMessage, Brushes.DarkGoldenrod);
            }

            return;
        }

        _activeOrder = resolution.Active;
        _lockedPartOption = ResolvePartOption(_activeOrder.Order.PartNumber);

        ActiveOrderFolioTextBlock.Text = _activeOrder.Order.Folio;
        ActiveOrderProgressTextBlock.Text =
            $"Modo: {_activeOrder.Order.ReadingMode} | Cantidad objetivo: {_activeOrder.Order.Quantity}";
        UpdateVerifyButton();

        if (_lockedPartOption is null)
        {
            ActivePartTextBlock.Text = _activeOrder.Order.PartNumber ?? "—";
        }
        else
        {
            ApplyLockedPartFields(_lockedPartOption);
        }

        await LoadActiveProgrammingRecordAsync();
        UpdateActiveOrderLabel();

        if (refreshStatus)
        {
            var statusMessage = $"Orden activa {_activeOrder.Order.Folio} lista para verificacion.";
            if (resolution.OpenOrders.Count > 1)
            {
                statusMessage += $" {ActiveServiceOrderService.MultipleOpenOrdersMessage}";
            }

            if (_activeOrder.Progress.RemainingToVerify <= 0)
            {
                statusMessage = $"La orden {_activeOrder.Order.Folio} ya completo la cantidad objetivo de verificacion.";
            }
            else if (_activeRecordOption is null)
            {
                statusMessage = "No hay registros programados pendientes de verificar en la última orden terminada.";
            }

            SetStatus(statusMessage, Brushes.Black);
        }
    }

    private void UpdateActiveOrderLabel()
    {
        ActiveOrderLabelTextBlock.Text = HasPendingVerificationWork()
            ? "Orden activa"
            : "Última orden terminada";
    }

    private bool HasPendingVerificationWork() =>
        _activeOrder is not null
        && _activeRecordOption is not null
        && _activeOrder.Progress.RemainingToVerify > 0;

    private async Task LoadActiveProgrammingRecordAsync()
    {
        _activeRecordOption = null;
        ActiveRecordTextBlock.Text = "Sin registros pendientes de verificar";

        if (_activeOrder is null)
        {
            return;
        }

        var records = await _records.ListProgrammedByServiceOrderAsync(_activeOrder.Order.Id);
        var next = records
            .OrderBy(record => record.ProgrammedAt ?? record.CreatedAt)
            .FirstOrDefault();

        if (next is null)
        {
            UpdateVerifyButton();
            UpdateActiveOrderLabel();
            UpdateVerificationCounter();
            return;
        }

        _activeRecordOption = ProgrammingRecordOption.From(next);
        ActiveRecordTextBlock.Text = $"Siguiente: {_activeRecordOption.Label}";
        UpdateVerifyButton();
        UpdateActiveOrderLabel();
        UpdateVerificationCounter();
    }

    private void ClearActiveOrderDisplay()
    {
        ActiveOrderFolioTextBlock.Text = "—";
        ActiveOrderProgressTextBlock.Text = string.Empty;
        ActivePartTextBlock.Text = "—";
        ActiveRecordTextBlock.Text = "—";
        VerificationCounterTextBlock.Text = "0 / 0";
        VerificationRemainingTextBlock.Text = "Faltan 0 por verificar";
        ActiveOrderLabelTextBlock.Text = "Orden activa";
        UpdateVerifyButton();
    }

    private void UpdateVerificationCounter()
    {
        if (_activeOrder is null)
        {
            VerificationCounterTextBlock.Text = "0 / 0";
            VerificationRemainingTextBlock.Text = "Faltan 0 por verificar";
            return;
        }

        var verified = _activeOrder.Progress.VerifiedCount;
        var total = _activeOrder.Order.Quantity;
        var remaining = _activeOrder.Progress.RemainingToVerify;

        VerificationCounterTextBlock.Text = $"{verified} / {total}";
        if (!HasPendingVerificationWork())
        {
            VerificationRemainingTextBlock.Text = remaining <= 0
                ? "Orden completada en verificacion"
                : "Sin etiquetas pendientes de verificar";
            return;
        }

        VerificationRemainingTextBlock.Text = $"Faltan {remaining} por verificar";
    }

    private void UpdateVerifyButton()
    {
        VerifyTagButton.IsEnabled = _databaseAvailable
            && _activeOrder is not null
            && _lockedPartOption is not null
            && _activeRecordOption is not null
            && _activeOrder.Progress.RemainingToVerify > 0;
    }

    private PartConfigOption? ResolvePartOption(string? partNumber)
    {
        if (string.IsNullOrWhiteSpace(partNumber))
        {
            return null;
        }

        var normalized = partNumber.Trim().ToUpperInvariant();
        return _partOptions.FirstOrDefault(option =>
                   string.Equals(option.BackendPartNumber, normalized, StringComparison.OrdinalIgnoreCase))
               ?? _partOptions.FirstOrDefault(option =>
                   string.Equals(option.LegacyRfidPartNumber, normalized, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyLockedPartFields(PartConfigOption option)
    {
        ActivePartTextBlock.Text = option.DisplayLabel;
        BackendPartTextBox.Text = option.BackendPartNumber;
        InitLifeTextBox.Text = option.InitialLifeMinutes.ToString();
        RemLifeTextBox.Text = option.RemainingLifeMinutes.ToString();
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

    private async void VerifyTag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_activeOrder is not null && _activeOrder.Progress.RemainingToVerify <= 0)
            {
                throw new InvalidOperationException(
                    "La orden de servicio activa ya alcanzo la cantidad objetivo de verificacion.");
            }

            if (ComPortCombo.SelectedItem is not string || string.IsNullOrWhiteSpace((string)ComPortCombo.SelectedItem))
            {
                throw new InvalidOperationException("SELECT COM PORT, CAN'T READ");
            }

            var option = _lockedPartOption
                ?? throw new InvalidOperationException("La orden activa no tiene un numero de parte valido");

            var recordOption = _activeRecordOption
                ?? throw new InvalidOperationException("No hay registros programados pendientes de verificar");

            EnsurePortSelected();
            SetStatus("READING...", Brushes.DarkGoldenrod);

            var snapshot = _rfid.ReadTagSnapshot();
            TagIdTextBox.Text = snapshot.TagId;

            await _records.EnsureTagBelongsToActiveServiceOrderForVerificationAsync(
                snapshot.TagId,
                _activeOrder!.Order.Id,
                _activeOrder.Order.Folio);

            if (await _records.IsTagVerifiedAsync(snapshot.TagId))
            {
                throw new InvalidOperationException("Esta etiqueta ya fue verificada anteriormente.");
            }

            var matchingRecord = await _records.FindProgrammedByTagIdForServiceOrderAsync(
                snapshot.TagId,
                _activeOrder!.Order.Id);
            if (matchingRecord is null)
            {
                throw new InvalidOperationException(
                    "Esta etiqueta no corresponde a un registro programado pendiente de la orden activa.");
            }

            var decoded = LegacyTagCodec.DecodePayload(snapshot.PayloadHex);
            AuthCodeTextBox.Text = decoded.AuthCode;
            LotTextBox.Text = decoded.Lot;
            DateCodeTextBox.Text = decoded.DateCode;

            SetStatus("VERIFYING...", Brushes.DarkGoldenrod);

            var verification = _programming.VerifyReadStation(
                option.LegacyRfidPartNumber,
                option.LifeConfig,
                snapshot.PayloadHex);

            if (!verification.IsSuccess)
            {
                SetStatus(verification.Message, Brushes.DarkRed);
                return;
            }

            EnsureRecordMatchesDecoded(matchingRecord, decoded);

            await _records.MarkVerifiedAsync(
                matchingRecord.Id,
                new ProgrammingVerificationDocument
                {
                    TagId = snapshot.TagId,
                    RfidPayloadText = snapshot.PayloadHex,
                    RfidPayload = new ProgrammingVerificationRfidPayloadDocument
                    {
                        PartNumber = decoded.PartNumber,
                        RawPartNumber = decoded.PartNumberRaw,
                        Lot = decoded.Lot,
                        ManufactureDate = decoded.DateCode,
                        TagId = snapshot.TagId,
                    },
                });

            if (!string.IsNullOrWhiteSpace(matchingRecord.ServiceOrderId))
            {
                await _serviceOrders.CloseIfVerificationCompletedAsync(matchingRecord.ServiceOrderId);
                await VerificationReportWorkflow.TryOfferReportAfterVerificationAsync(
                    Window.GetWindow(this),
                    matchingRecord.ServiceOrderId);
            }

            var successMessage = verification.Message;
            await ReloadDataAsync(refreshStatus: false);
            UpdateVerificationCounter();
            UpdateVerifyButton();
            SetStatus(successMessage, Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private static void EnsureRecordMatchesDecoded(
        ProgrammingRecordDocument record,
        DecodedLegacyTagPayload decoded)
    {
        if (!string.IsNullOrWhiteSpace(record.Lot)
            && !string.Equals(record.Lot, decoded.Lot, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El lote del tag no coincide con el registro capturado");
        }

        if (!string.IsNullOrWhiteSpace(record.ManufactureDate)
            && !string.Equals(record.ManufactureDate, decoded.DateCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El date code del tag no coincide con el registro capturado");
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
        var prefix = foreground == Brushes.DarkGreen
            ? "OK"
            : foreground == Brushes.DarkRed
                ? "ERROR"
                : "INFO";

        LogTextBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {prefix}: {message}{Environment.NewLine}");
        LogTextBox.ScrollToEnd();
    }

    private sealed class ProgrammingRecordOption
    {
        public required ProgrammingRecordDocument Record { get; init; }
        public string Label { get; init; } = string.Empty;

        public static ProgrammingRecordOption From(ProgrammingRecordDocument record) =>
            new()
            {
                Record = record,
                Label = $"{record.PartNumber} | lot {record.Lot} | {record.Status}",
            };
    }
}
