using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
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
    private readonly ServiceOrderGs1CatalogService _gs1Catalog = AppServices.ServiceOrderGs1Catalog;
    private List<PartConfigOption> _partOptions = [];
    private ServiceOrderWithProgress? _activeOrder;
    private PartConfigOption? _lockedPartOption;
    private TagProgrammingSessionValues? _lastSession;
    private string? _lastRecordId;
    private string? _capturedRecordId;
    private bool _gs1Validated;
    private bool _awaitingGs1Scan;
    private bool _gs1ScanSubmitInProgress;
    private bool _serialGs1SessionActive;
    private string? _serialGs1OrderId;
    private string? _doubleScanFirstBarcode;
    private readonly DispatcherTimer _gs1ScanDebounceTimer;

    public WriteStationView()
    {
        InitializeComponent();
        _programming = AppServices.CreateProgrammingService(_rfid);
        _gs1ScanDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200),
        };
        _gs1ScanDebounceTimer.Tick += Gs1ScanDebounceTimer_Tick;
        RefreshPorts();
        IsVisibleChanged += WriteStationView_IsVisibleChanged;
    }

    public Task ReloadFromDatabaseAsync(bool refreshStatus = true) =>
        ReloadDataAsync(refreshStatus);

    private async void WriteStationView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded && e.NewValue is true)
        {
            await ReloadDataAsync();
        }
    }

    private void Gs1ScanDebounceTimer_Tick(object? sender, EventArgs e)
    {
        _gs1ScanDebounceTimer.Stop();
        TryProcessGs1ScanFromField();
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
        var resolution = await _activeOrders.TryResolveForProgrammingAsync();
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
        var preserveSerialSession = _serialGs1SessionActive
            && resolution.Active.Order.Id == _serialGs1OrderId;
        if (!preserveSerialSession)
        {
            ResetGs1Validation();
        }

        UpdateGs1ControlsVisibility();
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
        ResetGs1Validation();
        UpdateGs1ControlsVisibility();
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

        var requiresGs1 = _activeOrder?.Order.ReadingMode is not ServiceOrderReadingModes.Manual;
        var gs1Ok = !requiresGs1 || _gs1Validated;

        LeerCodigoButton.IsEnabled = canProgram && requiresGs1;
        WriteTagButton.IsEnabled = canProgram && gs1Ok;
    }

    private void UpdateGs1ControlsVisibility()
    {
        var isManual = _activeOrder?.Order.ReadingMode == ServiceOrderReadingModes.Manual;
        var scanVisibility = isManual ? Visibility.Collapsed : Visibility.Visible;
        LeerCodigoButton.Visibility = scanVisibility;
        Gs1ScanTextBox.Visibility = scanVisibility;
        Gs1ScanCaptureTextBox.Visibility = scanVisibility;
    }

    private void ResetGs1Validation()
    {
        _serialGs1SessionActive = false;
        _serialGs1OrderId = null;
        _gs1Validated = false;
        _awaitingGs1Scan = false;
        _gs1ScanSubmitInProgress = false;
        _doubleScanFirstBarcode = null;
        Gs1CorrectLabel.Visibility = Visibility.Collapsed;
        Gs1PromptTextBlock.Visibility = Visibility.Collapsed;
        Gs1ScanTextBox.Clear();
        Gs1ScanCaptureTextBox.Clear();
        _gs1ScanDebounceTimer.Stop();
    }

    private void ArmGs1ScanListening()
    {
        var order = RequireSelectedOrder();
        _gs1Validated = false;
        _awaitingGs1Scan = true;
        _gs1ScanSubmitInProgress = false;
        _doubleScanFirstBarcode = null;
        Gs1CorrectLabel.Visibility = Visibility.Collapsed;
        Gs1ScanTextBox.Clear();
        Gs1ScanCaptureTextBox.Clear();
        _gs1ScanDebounceTimer.Stop();
        Gs1PromptTextBlock.Text = order.ReadingMode == ServiceOrderReadingModes.DoubleScan
            ? "Escanea el 1er codigo GS1"
            : "Escanea el codigo GS1";
        Gs1PromptTextBlock.Visibility = Visibility.Visible;
        Gs1ScanCaptureTextBox.Focus();
        UpdateActionButtons();
    }

    private void LeerCodigo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var order = RequireSelectedOrder();
            if (order.ReadingMode == ServiceOrderReadingModes.Manual)
            {
                return;
            }

            ResetGs1Validation();
            _serialGs1SessionActive = true;
            _serialGs1OrderId = order.Id;
            ArmGs1ScanListening();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void TryRearmSerialGs1ScanAfterWrite(ServiceOrderDocument serviceOrder)
    {
        if (_serialGs1SessionActive
            && string.Equals(_serialGs1OrderId, serviceOrder.Id, StringComparison.Ordinal)
            && _activeOrder?.Progress.RemainingToProgram > 0
            && serviceOrder.ReadingMode is not ServiceOrderReadingModes.Manual)
        {
            ArmGs1ScanListening();
            return;
        }

        ResetGs1Validation();
    }

    private void Gs1ScanCaptureTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _awaitingGs1Scan)
        {
            e.Handled = true;
            _gs1ScanDebounceTimer.Stop();
            TryProcessGs1ScanFromField();
        }
    }

    private void Gs1ScanCaptureTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_awaitingGs1Scan || _gs1ScanSubmitInProgress)
        {
            return;
        }

        var text = Gs1ScanCaptureTextBox.Text;
        Gs1ScanTextBox.Text = text;

        if (text.Length == 0)
        {
            _gs1ScanDebounceTimer.Stop();
            return;
        }

        if (text.EndsWith('\r') || text.EndsWith('\n'))
        {
            _gs1ScanDebounceTimer.Stop();
            TryProcessGs1ScanFromField();
            return;
        }

        _gs1ScanDebounceTimer.Stop();
        _gs1ScanDebounceTimer.Start();
    }

    private async void TryProcessGs1ScanFromField()
    {
        if (!_awaitingGs1Scan || _gs1ScanSubmitInProgress)
        {
            return;
        }

        var rawScan = Gs1ScanCaptureTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(rawScan))
        {
            return;
        }

        _gs1ScanSubmitInProgress = true;
        try
        {
            await ProcessGs1ScanAsync(rawScan);
            Gs1ScanCaptureTextBox.Clear();
        }
        catch (Exception ex)
        {
            if (_activeOrder?.Order.ReadingMode == ServiceOrderReadingModes.DoubleScan
                && _doubleScanFirstBarcode is not null)
            {
                Gs1PromptTextBlock.Text = "Escanea el 2do codigo GS1";
            }
            else
            {
                _doubleScanFirstBarcode = null;
                if (_awaitingGs1Scan
                    && _activeOrder?.Order.ReadingMode == ServiceOrderReadingModes.DoubleScan)
                {
                    Gs1PromptTextBlock.Text = "Escanea el 1er codigo GS1";
                }
            }

            SetStatus(ex.Message, Brushes.DarkRed);
        }
        finally
        {
            _gs1ScanSubmitInProgress = false;
        }
    }

    private async Task ProcessGs1ScanAsync(string rawScan)
    {
        var order = RequireSelectedOrder();

        switch (order.ReadingMode)
        {
            case ServiceOrderReadingModes.SingleScan:
            {
                var resolution = await _gs1Catalog.ResolveSingleScanAsync(rawScan);
                var parsed = Gs1Parser.ParseSingleScanReading(rawScan);
                Gs1ScanTextBox.Text = parsed.RawScan;
                ValidateResolutionAgainstOrder(order, resolution);
                MarkGs1Validated(
                    $"GS1 resuelto: {resolution.PartNumber} | GTIN {resolution.Gtin} | Lote {resolution.ExpectedLot} | Fecha {resolution.ExpectedManufactureDate}");
                break;
            }

            case ServiceOrderReadingModes.DoubleScan:
                if (_doubleScanFirstBarcode is null)
                {
                    var firstScan = Gs1Parser.ParseFirstScanBarcode(rawScan);
                    if (!string.Equals(firstScan.Gtin, order.Gtin, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            "El GTIN del 1er codigo no coincide con la orden de servicio");
                    }

                    _doubleScanFirstBarcode = firstScan.FirstBarcodeRaw;
                    Gs1ScanTextBox.Text = firstScan.FirstBarcodeRaw;
                    Gs1PromptTextBlock.Text = "Escanea el 2do codigo GS1";
                    SetStatus("1er codigo GS1 correcto. Escanea el 2do codigo.", Brushes.Black);
                    Gs1ScanCaptureTextBox.Clear();
                    Gs1ScanTextBox.Clear();
                    Gs1ScanCaptureTextBox.Focus();
                }
                else
                {
                    var resolution = await _gs1Catalog.ResolveDoubleScanAsync(
                        _doubleScanFirstBarcode,
                        rawScan);
                    var parsedDouble = Gs1Parser.ParseDoubleScanReading(
                        new DoubleScanValidationConfig(order.Gtin!, order.ExpectedLot!.Length),
                        _doubleScanFirstBarcode,
                        rawScan);
                    Gs1ScanTextBox.Text = parsedDouble.SecondBarcodeRaw;
                    ValidateResolutionAgainstOrder(order, resolution);
                    MarkGs1Validated(
                        BuildDoubleScanValidatedStatus(resolution));
                }

                break;

            default:
                throw new InvalidOperationException("El modo de la orden no requiere validacion GS1");
        }
    }

    private static void ValidateResolutionAgainstOrder(
        ServiceOrderDocument order,
        Gs1OrderCatalogResolution resolution)
    {
        if (!string.IsNullOrWhiteSpace(order.PartNumber)
            && !string.IsNullOrWhiteSpace(resolution.PartNumber)
            && !string.Equals(resolution.PartNumber, order.PartNumber, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El numero de parte no coincide con la orden de servicio");
        }

        if (!string.IsNullOrWhiteSpace(order.Gtin)
            && !string.Equals(resolution.Gtin, order.Gtin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El GTIN escaneado no coincide con la orden de servicio");
        }

        if (!string.IsNullOrWhiteSpace(order.ExpectedLot)
            && !string.Equals(resolution.ExpectedLot, order.ExpectedLot, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El lote escaneado no coincide con la orden de servicio");
        }

        if (!string.IsNullOrWhiteSpace(order.ExpectedManufactureDate)
            && !string.Equals(
                resolution.ExpectedManufactureDate,
                order.ExpectedManufactureDate,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La fecha escaneada no coincide con la orden de servicio");
        }
    }

    private static string BuildDoubleScanValidatedStatus(Gs1OrderCatalogResolution resolution)
    {
        var partSegment = string.IsNullOrWhiteSpace(resolution.PartNumber)
            ? string.Empty
            : $"{resolution.PartNumber} | ";

        return $"GS1 resuelto: {partSegment}GTIN {resolution.Gtin} | Lote {resolution.ExpectedLot} | Fecha {resolution.ExpectedManufactureDate}";
    }

    private void MarkGs1Validated(string? statusMessage = null)
    {
        _gs1Validated = true;
        _awaitingGs1Scan = false;
        _doubleScanFirstBarcode = null;
        _gs1ScanDebounceTimer.Stop();
        Gs1PromptTextBlock.Visibility = Visibility.Collapsed;
        Gs1CorrectLabel.Visibility = Visibility.Visible;
        UpdateActionButtons();
        SetStatus(statusMessage ?? "Codigo GS1 validado correctamente.", Brushes.DarkGreen);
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
        LotTextBox.MaxLength = order.ReadingMode == ServiceOrderReadingModes.Manual ? 9 : 0;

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
        order.ReadingMode is ServiceOrderReadingModes.Manual
            or ServiceOrderReadingModes.SingleScan
            or ServiceOrderReadingModes.DoubleScan
        && !string.IsNullOrWhiteSpace(order.ExpectedLot)
        && !string.IsNullOrWhiteSpace(order.ExpectedManufactureDate);

    private void ResetCaptureFields()
    {
        LotTextBox.Clear();
        DateCodeTextBox.Clear();
        LotTextBox.MaxLength = 0;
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
            _capturedRecordId = await ResolveCapturedRecordForWriteAsync(
                serviceOrder,
                AppSession.Current?.Username);
            EnsurePortSelected();
            SetStatus("WRITING...", Brushes.DarkGoldenrod);

            var option = RequireLockedPart();
            var mapping = await _partCatalog.ResolveMappingAsync(option.BackendPartNumber);
            var (lifeConfig, authCodeAdjustments) = await _partCatalog.ResolveProgrammingConfigAsync(option);
            var lot = LotTextBox.Text.Trim();
            var dateCode = DateCodeTextBox.Text.Trim();
            var tagId = _rfid.ReadTagId();
            TagIdTextBox.Text = tagId;

            await _records.EnsureTagAvailableForProgrammingAsync(
                tagId,
                serviceOrder.Id,
                TryReadAuthCodeFromTag(tagId));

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

            UpdateGs1ControlsVisibility();
            await ReloadDataAsync(refreshStatus: false);
            TryRearmSerialGs1ScanAfterWrite(serviceOrder);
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

            SetStatus("READING...", Brushes.DarkGoldenrod);
            var successMessage = await VerifyLastWrittenTagAsync();
            await ReloadDataAsync(refreshStatus: false);
            SetStatus(successMessage, Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task<string> VerifyLastWrittenTagAsync()
    {
        if (_lastSession is null)
        {
            throw new InvalidOperationException("Primero ejecuta Write Tag para tener valores de referencia.");
        }

        if (string.IsNullOrWhiteSpace(_lastRecordId))
        {
            throw new InvalidOperationException("No hay un registro reciente para verificar.");
        }

        EnsurePortSelected();

        var snapshot = _rfid.ReadTagSnapshot();
        TagIdTextBox.Text = snapshot.TagId;

        var verification = _programming.VerifyWriteStation(_lastSession, snapshot.PayloadHex);
        if (!verification.IsSuccess)
        {
            throw new InvalidOperationException(verification.Message);
        }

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
        return verification.Message;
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

        if (order.ReadingMode == ServiceOrderReadingModes.Manual)
        {
            var lot = LotTextBox.Text.Trim();
            if (!lot.All(char.IsDigit))
            {
                throw new InvalidOperationException("Lot Number must only contain numbers.");
            }

            if (lot.Length != 9)
            {
                throw new InvalidOperationException("El lote manual debe tener exactamente 9 digitos");
            }

            var dateCode = DateCodeTextBox.Text.Trim();

            if (!string.IsNullOrWhiteSpace(order.ExpectedLot)
                && !string.Equals(order.ExpectedLot, lot, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("El lote no coincide con la orden de servicio");
            }

            if (!string.IsNullOrWhiteSpace(order.ExpectedManufactureDate)
                && !string.Equals(order.ExpectedManufactureDate, dateCode, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("La fecha no coincide con la orden de servicio");
            }
        }
    }

    private async Task<string> ResolveCapturedRecordForWriteAsync(
        ServiceOrderDocument order,
        string? createdBy)
    {
        if (!string.IsNullOrWhiteSpace(_capturedRecordId))
        {
            var inSession = await _records.FindByIdAsync(_capturedRecordId);
            if (inSession is not null
                && inSession.Status == ProgrammingRecordStatuses.Captured
                && string.Equals(inSession.ServiceOrderId, order.Id, StringComparison.Ordinal))
            {
                await ApplyCapturedRecordFieldsAsync(_capturedRecordId);
                return _capturedRecordId;
            }

            _capturedRecordId = null;
        }

        var pendingCapture = await _records.FindLatestCapturedForServiceOrderAsync(order.Id);
        if (pendingCapture is not null)
        {
            _capturedRecordId = pendingCapture.Id;
            await ApplyCapturedRecordFieldsAsync(pendingCapture.Id);
            return pendingCapture.Id;
        }

        return await RegisterCaptureForWriteAsync(order, createdBy);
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

    private string? TryReadAuthCodeFromTag(string tagId)
    {
        try
        {
            return LegacyTagCodec.DecodePayload(_rfid.ReadTagData(tagId)).AuthCode;
        }
        catch
        {
            return null;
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
