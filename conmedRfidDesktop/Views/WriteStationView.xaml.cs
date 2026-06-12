using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Gs1;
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
    private readonly ActiveServiceOrderService _activeOrders = AppServices.ActiveServiceOrders;
    private readonly CaptureReadService _capture = AppServices.CaptureReads;
    private readonly ProgrammingRecordRepository _records = AppServices.ProgrammingRecords;
    private List<PartConfigOption> _partOptions = [];
    private ServiceOrderWithProgress? _activeOrder;
    private PartConfigOption? _lockedPartOption;
    private TagProgrammingSessionValues? _lastSession;
    private string? _lastRecordId;
    private string? _capturedRecordId;

    public WriteStationView()
    {
        InitializeComponent();
        _programming = AppServices.CreateProgrammingService(_rfid);
        RefreshPorts();
    }

    private async void WriteStationView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadDataAsync();

    private async Task ReloadDataAsync(bool refreshStatus = true)
    {
        try
        {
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
            ClearActiveOrderDisplay();
            SetStatus($"No se pudo cargar MongoDB: {ex.Message}", Brushes.DarkRed);
        }
    }

    private async Task ApplyActiveOrderAsync(bool refreshStatus)
    {
        var resolution = await _activeOrders.TryResolveAsync();
        if (resolution is null)
        {
            _activeOrder = null;
            _lockedPartOption = null;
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
        UpdateProgrammingCounter();
        UpdateActionButtons();

        if (_lockedPartOption is null)
        {
            ActivePartTextBlock.Text = _activeOrder.Order.PartNumber ?? "—";
            if (refreshStatus)
            {
                SetStatus(
                    "La orden activa no tiene un numero de parte legacy configurado en catalogo.",
                    Brushes.DarkRed);
            }

            return;
        }

        ApplyLockedPartFields(_lockedPartOption);
        ApplyOrderCaptureFields(_activeOrder.Order);

        if (refreshStatus)
        {
            var statusMessage = $"Orden activa {_activeOrder.Order.Folio} lista para programacion.";
            if (resolution.OpenOrders.Count > 1)
            {
                statusMessage += $" {ActiveServiceOrderService.MultipleOpenOrdersMessage}";
            }

            if (_activeOrder.Progress.RemainingToProgram <= 0)
            {
                statusMessage = $"La orden {_activeOrder.Order.Folio} ya completo la cantidad objetivo de programacion.";
            }

            SetStatus(statusMessage, Brushes.Black);
        }
    }

    private void ClearActiveOrderDisplay()
    {
        ActiveOrderFolioTextBlock.Text = "—";
        ActiveOrderProgressTextBlock.Text = string.Empty;
        ActivePartTextBlock.Text = "—";
        ProgrammingCounterTextBlock.Text = "0 / 0";
        ProgrammingRemainingTextBlock.Text = "Faltan 0 por grabar";
        ResetCaptureFields();
        UpdateActionButtons();
    }

    private void UpdateProgrammingCounter()
    {
        if (_activeOrder is null)
        {
            ProgrammingCounterTextBlock.Text = "0 / 0";
            ProgrammingRemainingTextBlock.Text = "Faltan 0 por grabar";
            return;
        }

        var programmed = _activeOrder.Progress.ProgrammedCount;
        var total = _activeOrder.Order.Quantity;
        var remaining = _activeOrder.Progress.RemainingToProgram;

        ProgrammingCounterTextBlock.Text = $"{programmed} / {total}";
        ProgrammingRemainingTextBlock.Text = remaining <= 0
            ? "Orden completada en programacion"
            : $"Faltan {remaining} por grabar";
    }

    private void UpdateActionButtons()
    {
        var canProgram = _activeOrder is not null
            && _lockedPartOption is not null
            && _activeOrder.Progress.RemainingToProgram > 0;

        WriteTagButton.IsEnabled = canProgram;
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

    private void ApplyOrderCaptureFields(ServiceOrderDocument order)
    {
        var lockCapture = ShouldLockCaptureFields(order);

        if (lockCapture)
        {
            LotTextBox.Text = order.ExpectedLot!;
            DateCodeTextBox.Text = order.ExpectedManufactureDate!;
        }
        else
        {
            LotTextBox.Clear();
            DateCodeTextBox.Clear();
        }

        LotTextBox.IsReadOnly = lockCapture;
        DateCodeTextBox.IsReadOnly = lockCapture;
    }

    private static bool ShouldLockCaptureFields(ServiceOrderDocument order) =>
        order.ReadingMode is ServiceOrderReadingModes.SingleScan or ServiceOrderReadingModes.DoubleScan
        && !string.IsNullOrWhiteSpace(order.ExpectedLot)
        && !string.IsNullOrWhiteSpace(order.ExpectedManufactureDate);

    private void ResetCaptureFields()
    {
        LotTextBox.Clear();
        DateCodeTextBox.Clear();
        LotTextBox.IsReadOnly = false;
        DateCodeTextBox.IsReadOnly = false;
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

    private void EnsureProgrammingCapacity()
    {
        if (_activeOrder is not null && _activeOrder.Progress.RemainingToProgram <= 0)
        {
            throw new InvalidOperationException(ServiceOrderProgrammingService.ProgrammingCapacityExceededMessage);
        }
    }

    private async void WriteTag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            EnsureProgrammingCapacity();
            var serviceOrder = RequireSelectedOrder();
            ValidateWriteInputs(serviceOrder);
            _capturedRecordId = await RegisterCaptureForWriteAsync(serviceOrder, AppSession.Current?.Username);
            EnsurePortSelected();
            SetStatus("WRITING...", Brushes.DarkGoldenrod);

            var option = RequireLockedPart();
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

            EnsurePartMatchesOrder(option, serviceOrder);
            var savedRecord = await _records.CompleteProgrammingAsync(new CompleteProgrammingRecordInput(
                _capturedRecordId,
                session.BackendPartNumber,
                session.LegacyRfidPartNumber,
                option.PartConfigId,
                serviceOrder.Id,
                serviceOrder.Folio,
                session.Lot,
                session.DateCode,
                tagId,
                session.AuthCode,
                session.PayloadHex,
                _rfid.PortName));

            _lastRecordId = savedRecord.Id;
            _capturedRecordId = null;
            if (!LotTextBox.IsReadOnly)
            {
                LotTextBox.Clear();
                DateCodeTextBox.Clear();
            }

            await ReloadDataAsync(refreshStatus: false);
            UpdateProgrammingCounter();
            UpdateActionButtons();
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
                var successMessage = verification.Message;

                if (!string.IsNullOrWhiteSpace(_lastRecordId))
                {
                    var decoded = LegacyTagCodec.DecodePayload(snapshot.PayloadHex, _lastSession.LifeMultiplier);
                    await _records.MarkVerifiedAsync(
                        _lastRecordId,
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

                    var record = await _records.FindByIdAsync(_lastRecordId);
                    if (!string.IsNullOrWhiteSpace(record?.ServiceOrderId))
                    {
                        await _serviceOrders.CloseIfVerificationCompletedAsync(record.ServiceOrderId);
                        await VerificationReportWorkflow.TryOfferReportAfterVerificationAsync(
                            Window.GetWindow(this),
                            record.ServiceOrderId);
                    }

                    _capturedRecordId = null;
                    await ReloadDataAsync(refreshStatus: false);
                }

                SetStatus(successMessage, Brushes.DarkGreen);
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

    private void ValidateWriteInputs(ServiceOrderDocument order)
    {
        if (ComPortCombo.SelectedItem is not string || string.IsNullOrWhiteSpace((string)ComPortCombo.SelectedItem))
        {
            throw new InvalidOperationException("MISSING COM PORT, CAN'T WRITE");
        }

        _ = RequireLockedPart();

        if (string.IsNullOrWhiteSpace(LotTextBox.Text))
        {
            throw new InvalidOperationException("MISSING LOT NUMBER, CAN'T WRITE");
        }

        if (string.IsNullOrWhiteSpace(DateCodeTextBox.Text))
        {
            throw new InvalidOperationException("MISSING DATE CODE, CAN'T WRITE");
        }

        if (order.ReadingMode is ServiceOrderReadingModes.SingleScan
            or ServiceOrderReadingModes.DoubleScan)
        {
            var dateCode = DateCodeTextBox.Text.Trim();
            if (dateCode.Length != 6 || !dateCode.All(char.IsDigit))
            {
                throw new InvalidOperationException(
                    "Date Code debe ser 6 digitos en formato YYMMDD (ej. 220901 para 01-sep-2022).");
            }
        }

        if (order.ReadingMode == ServiceOrderReadingModes.Manual
            && !LotTextBox.Text.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("Lot Number must only contain numbers.");
        }
    }

    private async Task<string> RegisterCaptureForWriteAsync(
        ServiceOrderDocument order,
        string? createdBy)
    {
        var lot = LotTextBox.Text.Trim();
        var dateCode = DateCodeTextBox.Text.Trim();
        CaptureReadResult result;

        switch (order.ReadingMode)
        {
            case ServiceOrderReadingModes.Manual:
                ValidateManualCaptureInputs(order);
                result = await _capture.RegisterManualCaptureAsync(new RegisterManualCaptureInput(
                    order.Id,
                    order.PartNumber!,
                    lot,
                    dateCode,
                    CreatedBy: createdBy));
                break;

            case ServiceOrderReadingModes.SingleScan:
                if (string.IsNullOrWhiteSpace(order.Gtin))
                {
                    throw new InvalidOperationException("La orden activa no tiene GTIN configurado");
                }

                var singleScan = Gs1BarcodeComposer.BuildSingleScanBarcode(order.Gtin, dateCode, lot);
                result = await _capture.RegisterSingleScanCaptureAsync(new RegisterSingleScanCaptureInput(
                    order.Id,
                    order.PartNumber!,
                    singleScan,
                    CreatedBy: createdBy));
                break;

            case ServiceOrderReadingModes.DoubleScan:
                if (string.IsNullOrWhiteSpace(order.Gtin))
                {
                    throw new InvalidOperationException("La orden activa no tiene GTIN configurado");
                }

                var lockedPart = RequireLockedPart();
                var firstScan = Gs1BarcodeComposer.BuildDoubleScanFirstBarcode(order.Gtin);
                var secondScan = Gs1BarcodeComposer.BuildDoubleScanSecondBarcode(dateCode, lot);
                result = await _capture.RegisterDoubleScanCaptureAsync(new RegisterDoubleScanCaptureInput(
                    order.Id,
                    lockedPart.PartConfigId,
                    firstScan,
                    secondScan,
                    CreatedBy: createdBy));
                break;

            default:
                throw new InvalidOperationException("El modo de la orden no es valido");
        }

        await ApplyCapturedRecordFieldsAsync(result.ProgrammingRecordId);
        return result.ProgrammingRecordId;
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

    private ServiceOrderDocument RequireSelectedOrder()
    {
        return _activeOrder?.Order
            ?? throw new InvalidOperationException(ActiveServiceOrderService.NoActiveOrderMessage);
    }

    private PartConfigOption RequireLockedPart()
    {
        return _lockedPartOption
            ?? throw new InvalidOperationException("La orden activa no tiene un numero de parte valido");
    }

    private void ValidateManualCaptureInputs(ServiceOrderDocument order)
    {
        if (string.IsNullOrWhiteSpace(LotTextBox.Text) || string.IsNullOrWhiteSpace(DateCodeTextBox.Text))
        {
            throw new InvalidOperationException("Lot y Date Code son obligatorios para captura manual");
        }

        var option = RequireLockedPart();
        EnsurePartMatchesOrder(option, order);
    }

    private static void EnsurePartMatchesOrder(PartConfigOption option, ServiceOrderDocument order)
    {
        if (!string.IsNullOrWhiteSpace(order.PartNumber)
            && !string.Equals(option.BackendPartNumber, order.PartNumber, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El part number no coincide con la orden de servicio");
        }
    }

    private async Task ApplyCapturedRecordFieldsAsync(string recordId)
    {
        var record = await _records.FindByIdAsync(recordId);
        if (record is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(record.Lot))
        {
            LotTextBox.Text = record.Lot;
        }

        if (!string.IsNullOrWhiteSpace(record.ManufactureDate))
        {
            DateCodeTextBox.Text = record.ManufactureDate;
        }
    }

}
