using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class ServiceOrdersView : UserControl
{
    private readonly ServiceOrderManagementService _orders = AppServices.ServiceOrderManagement;
    private readonly ServiceOrderChangeRequestService _changeRequests = AppServices.ServiceOrderChangeRequests;
    private readonly ServiceOrderGs1CatalogService _gs1Catalog = AppServices.ServiceOrderGs1Catalog;
    private readonly PartConfigRepository _partConfigs = AppServices.PartConfigs;
    private readonly CatalogRepository _catalog = AppServices.Catalog;
    private List<ServiceOrderRow> _rows = [];
    private string? _selectedOrderId;
    private Gs1OrderCatalogResolution? _createCatalogResolution;

    public ServiceOrdersView()
    {
        InitializeComponent();
        FilterStatusCombo.ItemsSource = new[] { "Todos", "open", "paused", "blocked", "closed" };
        FilterStatusCombo.SelectedIndex = 0;
        CreateModeCombo.ItemsSource = new[]
        {
            ServiceOrderReadingModes.Manual,
            ServiceOrderReadingModes.SingleScan,
            ServiceOrderReadingModes.DoubleScan,
        };
        CreateModeCombo.SelectedIndex = 0;
        EditStatusCombo.ItemsSource = new[]
        {
            ServiceOrderStatuses.Open,
            ServiceOrderStatuses.Paused,
            ServiceOrderStatuses.Closed,
        };
    }

    private async void ServiceOrdersView_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyRoleAccess();
        UpdateCreateOrderButtonState();
        await ReloadAsync();
    }

    private void CreateQuantityTextBox_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdateCreateOrderButtonState();

    private void UpdateCreateOrderButtonState()
    {
        var quantityText = CreateQuantityTextBox.Text.Trim();
        CreateOrderButton.IsEnabled = !string.IsNullOrWhiteSpace(quantityText)
            && int.TryParse(quantityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
            && quantity > 0;
    }

    private void ApplyRoleAccess()
    {
        var canManage = AppRoleAccess.CanManageServiceOrders;
        var visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
        OrdersManagePanel.Visibility = visibility;
        ChangeRequestsPanel.Visibility = visibility;
    }

    private static void EnsureCanManageOrders()
    {
        if (!AppRoleAccess.CanManageServiceOrders)
        {
            throw new InvalidOperationException("Solo el supervisor puede gestionar ordenes de servicio");
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private async void FilterStatusCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ReloadOrdersAsync();
        }
    }

    private async void CreateModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            _createCatalogResolution = null;
            CreateGs1ScanTextBox.Clear();
            CreateGs1SecondScanTextBox.Clear();
            CreatePartCombo.SelectedItem = null;
            CreateManualDateTextBox.Clear();
            CreateManualLotTextBox.Clear();
            await UpdateCreateCatalogAsync();
        }
    }

    private void OrdersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is not ServiceOrderRow row)
        {
            _selectedOrderId = null;
            EditQuantityTextBox.Text = string.Empty;
            EditNotesTextBox.Text = string.Empty;
            UpdateOrderActionButtons(null);
            return;
        }

        _selectedOrderId = row.Id;
        EditQuantityTextBox.Text = row.Quantity.ToString(CultureInfo.InvariantCulture);
        EditNotesTextBox.Text = row.Notes ?? string.Empty;
        EditStatusCombo.SelectedItem = row.Status;
        UpdateOrderActionButtons(row);
    }

    private void UpdateOrderActionButtons(ServiceOrderRow? row)
    {
        var status = row?.Status;
        PauseOrderButton.IsEnabled = string.Equals(status, ServiceOrderStatuses.Open, StringComparison.Ordinal);
        ResumeOrderButton.IsEnabled = string.Equals(status, ServiceOrderStatuses.Paused, StringComparison.Ordinal);
        CancelOrderButton.IsEnabled = string.Equals(status, ServiceOrderStatuses.Open, StringComparison.Ordinal)
            || string.Equals(status, ServiceOrderStatuses.Paused, StringComparison.Ordinal);
    }

    private async void ResolveGs1_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (CreateModeCombo.SelectedItem is not string mode)
            {
                throw new InvalidOperationException("Selecciona un modo de lectura");
            }

            var rawScan = CreateGs1ScanTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(rawScan))
            {
                throw new InvalidOperationException("Captura el codigo GS1 para resolver la orden");
            }

            Gs1OrderCatalogResolution resolution = mode switch
            {
                ServiceOrderReadingModes.Manual =>
                    await _gs1Catalog.ResolveManualAsync(rawScan),
                ServiceOrderReadingModes.SingleScan =>
                    await _gs1Catalog.ResolveSingleScanAsync(rawScan),
                ServiceOrderReadingModes.DoubleScan =>
                    await _gs1Catalog.ResolveDoubleScanAsync(
                        rawScan,
                        RequireSecondGs1Scan()),
                _ => throw new InvalidOperationException("El modo de lectura no es valido"),
            };

            await ApplyGs1ResolutionAsync(resolution);
            SetStatus(BuildResolveSuccessMessage(resolution), Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void CreateOrder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            EnsureCanManageOrders();

            if (CreateModeCombo.SelectedItem is not string mode)
            {
                throw new InvalidOperationException("Selecciona un modo de lectura");
            }

            if (string.IsNullOrWhiteSpace(CreateQuantityTextBox.Text))
            {
                throw new InvalidOperationException("Debe especificar la cantidad");
            }

            if (!int.TryParse(
                    CreateQuantityTextBox.Text.Trim(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var quantity)
                || quantity <= 0)
            {
                throw new InvalidOperationException("La cantidad debe ser un entero positivo");
            }

            var partNumber = RequireCreatePartNumber(mode);
            var (expectedLot, expectedManufactureDate) = ResolveCreateCaptureFields(mode);

            var input = new CreateServiceOrderInput(
                mode,
                quantity,
                partNumber,
                CreateGtinCombo.SelectedItem is GtinDocument gtin ? gtin.Value : null,
                CreateProgramCombo.SelectedItem is RfidProgramDocument program ? program.Value : null,
                CreateNotesTextBox.Text,
                expectedLot,
                expectedManufactureDate);

            var created = await _orders.CreateAsync(input, AppSession.CurrentActor);
            SetStatus($"Orden creada: {created.Folio}", Brushes.DarkGreen);
            CreateQuantityTextBox.Clear();
            CreateNotesTextBox.Clear();
            CreateGs1ScanTextBox.Clear();
            CreateGs1SecondScanTextBox.Clear();
            CreatePartCombo.SelectedItem = null;
            CreateManualDateTextBox.Clear();
            CreateManualLotTextBox.Clear();
            _createCatalogResolution = null;
            UpdateResolvedCaptureDisplay(mode);
            UpdateCreateOrderButtonState();
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void SaveOrder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            EnsureCanManageOrders();

            if (string.IsNullOrWhiteSpace(_selectedOrderId))
            {
                throw new InvalidOperationException("Selecciona una orden");
            }

            if (!int.TryParse(EditQuantityTextBox.Text.Trim(), out var quantity) || quantity <= 0)
            {
                throw new InvalidOperationException("La cantidad debe ser un entero positivo");
            }

            var status = EditStatusCombo.SelectedItem as string;
            await _orders.UpdateAsync(
                _selectedOrderId,
                new UpdateServiceOrderInput(quantity, EditNotesTextBox.Text, status),
                AppSession.CurrentActor);

            SetStatus("Orden actualizada", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void PauseOrder_Click(object sender, RoutedEventArgs e) =>
        await ChangeOrderStatusAsync(
            "Orden pausada",
            orderId => _orders.PauseAsync(orderId, AppSession.CurrentActor));

    private async void ResumeOrder_Click(object sender, RoutedEventArgs e) =>
        await ChangeOrderStatusAsync(
            "Orden reanudada",
            orderId => _orders.ResumeAsync(orderId, AppSession.CurrentActor));

    private async void CancelOrder_Click(object sender, RoutedEventArgs e) =>
        await ChangeOrderStatusAsync(
            "Orden cancelada",
            orderId => _orders.CancelAsync(orderId, AppSession.CurrentActor));

    private async Task ChangeOrderStatusAsync(
        string successMessage,
        Func<string, Task<ServiceOrderDocument>> action)
    {
        try
        {
            EnsureCanManageOrders();

            if (string.IsNullOrWhiteSpace(_selectedOrderId))
            {
                throw new InvalidOperationException("Selecciona una orden");
            }

            await action(_selectedOrderId);
            SetStatus(successMessage, Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void MissingProduct_Click(object sender, RoutedEventArgs e) =>
        await CreateChangeRequestAsync(ServiceOrderChangeRequestTypes.MissingProduct);

    private async void ExtraProduct_Click(object sender, RoutedEventArgs e) =>
        await CreateChangeRequestAsync(ServiceOrderChangeRequestTypes.ExtraProduct);

    private async Task CreateChangeRequestAsync(string requestType)
    {
        try
        {
            EnsureCanManageOrders();

            if (string.IsNullOrWhiteSpace(_selectedOrderId))
            {
                throw new InvalidOperationException("Selecciona una orden");
            }

            await _changeRequests.CreateAsync(_selectedOrderId, requestType, AppSession.CurrentActor);
            SetStatus("Solicitud de cambio creada", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void ResolveRequest_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            EnsureCanManageOrders();

            if (RequestsGrid.SelectedItem is not ServiceOrderChangeRequestDocument request)
            {
                throw new InvalidOperationException("Selecciona una solicitud pendiente");
            }

            if (string.IsNullOrWhiteSpace(_selectedOrderId)
                || !string.Equals(request.ServiceOrderId, _selectedOrderId, StringComparison.Ordinal))
            {
                _selectedOrderId = request.ServiceOrderId;
                SelectOrderInGrid(request.ServiceOrderId);
            }

            if (!int.TryParse(EditQuantityTextBox.Text.Trim(), out var quantity) || quantity <= 0)
            {
                throw new InvalidOperationException("La cantidad debe ser un entero positivo");
            }

            var status = EditStatusCombo.SelectedItem as string ?? ServiceOrderStatuses.Open;
            await _changeRequests.ResolveAsync(
                request.Id,
                new ResolveChangeRequestInput(
                    quantity,
                    EditNotesTextBox.Text,
                    status,
                    "Resuelto desde desktop",
                    null,
                    null,
                    null,
                    null),
                AppSession.CurrentActor);

            SetStatus("Solicitud resuelta", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadAsync()
    {
        await UpdateCreateCatalogAsync();
        await ReloadOrdersAsync();
        await ReloadRequestsAsync();
    }

    private async Task ReloadOrdersAsync()
    {
        try
        {
            var status = FilterStatusCombo.SelectedItem as string;
            var filters = status is "open" or "paused" or "blocked" or "closed"
                ? new ServiceOrderListFilters(Status: status)
                : new ServiceOrderListFilters();

            var items = await _orders.ListWithProgressAsync(filters);
            _rows = items.Select(ServiceOrderRow.From).ToList();
            OrdersGrid.ItemsSource = _rows;

            if (!string.IsNullOrWhiteSpace(_selectedOrderId))
            {
                SelectOrderInGrid(_selectedOrderId);
            }

            SetStatus($"{_rows.Count} ordenes cargadas", Brushes.Black);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadRequestsAsync()
    {
        try
        {
            var pending = await _changeRequests.ListAsync(ServiceOrderChangeRequestStatuses.Pending);
            RequestsGrid.ItemsSource = pending;
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task UpdateCreateCatalogAsync()
    {
        if (CreateModeCombo.SelectedItem is not string mode)
        {
            return;
        }

        var isDouble = mode == ServiceOrderReadingModes.DoubleScan;
        var isManual = mode == ServiceOrderReadingModes.Manual;
        var manualFieldVisibility = isManual ? Visibility.Visible : Visibility.Collapsed;
        CreateManualDateLabel.Visibility = manualFieldVisibility;
        CreateManualDateTextBox.Visibility = manualFieldVisibility;
        CreateManualLotLabel.Visibility = manualFieldVisibility;
        CreateManualLotTextBox.Visibility = manualFieldVisibility;
        var resolvedFieldVisibility = isManual ? Visibility.Collapsed : Visibility.Visible;
        CreateResolvedDateLabel.Visibility = resolvedFieldVisibility;
        CreateResolvedDateTextBox.Visibility = resolvedFieldVisibility;
        CreateResolvedLotLabel.Visibility = resolvedFieldVisibility;
        CreateResolvedLotTextBox.Visibility = resolvedFieldVisibility;
        UpdateResolvedCaptureDisplay(mode);
        CreateGs1SecondLabel.Visibility = isDouble ? Visibility.Visible : Visibility.Collapsed;
        CreateGs1SecondScanTextBox.Visibility = isDouble ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetRow(ResolveGs1Button, isDouble ? 2 : 1);
        Grid.SetColumn(ResolveGs1Button, isDouble ? 4 : 4);
        if (isDouble)
        {
            Grid.SetColumnSpan(CreateGs1ScanTextBox, 4);
        }
        else
        {
            Grid.SetColumnSpan(CreateGs1ScanTextBox, 3);
        }

        CreatePartLabel.Visibility = Visibility.Visible;
        CreatePartCombo.Visibility = Visibility.Visible;
        CreateGtinLabel.Visibility = Visibility.Visible;
        CreateGtinCombo.Visibility = Visibility.Visible;
        CreateProgramLabel.Visibility = Visibility.Visible;
        CreateProgramCombo.Visibility = Visibility.Visible;

        CreateGtinCombo.ItemsSource = await _catalog.ListActiveGtinsAsync();
        CreateProgramCombo.ItemsSource = await _catalog.ListActiveRfidProgramsAsync();
        if (isDouble)
        {
            if (!string.IsNullOrWhiteSpace(_createCatalogResolution?.Gtin))
            {
                await PopulateDoubleScanPartChoicesAsync(_createCatalogResolution.Gtin, resolutionPartNumber: null);
            }
            else
            {
                CreatePartCombo.ItemsSource = Array.Empty<PartConfigDocument>();
                CreatePartCombo.SelectedItem = null;
            }
        }
        else
        {
            CreatePartCombo.ItemsSource = await _partConfigs.ListActiveByReadingModeAsync(mode);
        }
    }

    private void UpdateResolvedCaptureDisplay(string mode)
    {
        if (mode is not (ServiceOrderReadingModes.SingleScan or ServiceOrderReadingModes.DoubleScan))
        {
            CreateResolvedDateTextBox.Text = string.Empty;
            CreateResolvedLotTextBox.Text = string.Empty;
            return;
        }

        CreateResolvedDateTextBox.Text = _createCatalogResolution?.ExpectedManufactureDate ?? string.Empty;
        CreateResolvedLotTextBox.Text = _createCatalogResolution?.ExpectedLot ?? string.Empty;
    }

    private async Task ApplyGs1ResolutionAsync(Gs1OrderCatalogResolution resolution)
    {
        _createCatalogResolution = resolution;
        await UpdateCreateCatalogAsync();

        if (resolution.ReadingMode is ServiceOrderReadingModes.Manual
            or ServiceOrderReadingModes.SingleScan)
        {
            if (CreatePartCombo.ItemsSource is IEnumerable<PartConfigDocument> parts)
            {
                CreatePartCombo.SelectedItem = parts.FirstOrDefault(part =>
                    string.Equals(part.PartNumber, resolution.PartNumber, StringComparison.OrdinalIgnoreCase));
            }
        }
        else if (resolution.ReadingMode == ServiceOrderReadingModes.DoubleScan
            && !string.IsNullOrWhiteSpace(resolution.Gtin))
        {
            await PopulateDoubleScanPartChoicesAsync(resolution.Gtin, resolution.PartNumber);
        }

        if (!string.IsNullOrWhiteSpace(resolution.Gtin)
            && CreateGtinCombo.ItemsSource is IEnumerable<GtinDocument> gtins)
        {
            CreateGtinCombo.SelectedItem = gtins.FirstOrDefault(gtin =>
                string.Equals(gtin.Value, resolution.Gtin, StringComparison.Ordinal));
        }

        if (!string.IsNullOrWhiteSpace(resolution.RfidProgram)
            && CreateProgramCombo.ItemsSource is IEnumerable<RfidProgramDocument> programs)
        {
            CreateProgramCombo.SelectedItem = programs.FirstOrDefault(program =>
                string.Equals(program.Value, resolution.RfidProgram, StringComparison.OrdinalIgnoreCase));
        }

        if (CreateModeCombo.SelectedItem is string mode)
        {
            UpdateResolvedCaptureDisplay(mode);
        }
    }

    private void SelectOrderInGrid(string orderId)
    {
        var row = _rows.FirstOrDefault(item => item.Id == orderId);
        if (row is not null)
        {
            OrdersGrid.SelectedItem = row;
        }
    }

    private async Task PopulateDoubleScanPartChoicesAsync(string gtin, string? resolutionPartNumber)
    {
        var parts = await _partConfigs.ListActiveDoubleScanByGtinAsync(gtin);
        CreatePartCombo.ItemsSource = parts;

        if (parts.Count == 0)
        {
            CreatePartCombo.SelectedItem = null;
            return;
        }

        if (!string.IsNullOrWhiteSpace(resolutionPartNumber))
        {
            CreatePartCombo.SelectedItem = parts.FirstOrDefault(part =>
                string.Equals(part.PartNumber, resolutionPartNumber, StringComparison.OrdinalIgnoreCase));
            return;
        }

        CreatePartCombo.SelectedItem = parts.Count == 1 ? parts[0] : null;
    }

    private string RequireCreatePartNumber(string mode)
    {
        if (CreatePartCombo.SelectedItem is PartConfigDocument selectedPart)
        {
            return selectedPart.PartNumber;
        }

        if (mode == ServiceOrderReadingModes.DoubleScan)
        {
            throw new InvalidOperationException("Selecciona el numero de parte para la orden de doble lectura");
        }

        return _createCatalogResolution?.PartNumber
            ?? throw new InvalidOperationException("Selecciona el numero de parte para la orden");
    }

    private static string BuildResolveSuccessMessage(Gs1OrderCatalogResolution resolution)
    {
        if (!string.IsNullOrWhiteSpace(resolution.PartNumber))
        {
            return $"Catalogo resuelto: {resolution.PartNumber} ({resolution.ReadingMode})";
        }

        if (resolution.ReadingMode == ServiceOrderReadingModes.DoubleScan)
        {
            return $"Catalogo resuelto: GTIN {resolution.Gtin} | RFID {resolution.RfidProgram}. Selecciona Part y crea la orden.";
        }

        return $"Catalogo resuelto: GTIN {resolution.Gtin} | RFID {resolution.RfidProgram} ({resolution.ReadingMode})";
    }

    private (string? ExpectedLot, string? ExpectedManufactureDate) ResolveCreateCaptureFields(string mode)
    {
        if (mode != ServiceOrderReadingModes.Manual)
        {
            return (_createCatalogResolution?.ExpectedLot, _createCatalogResolution?.ExpectedManufactureDate);
        }

        return (RequireManualLot(), RequireManualDate());
    }

    private string RequireManualLot()
    {
        var lot = CreateManualLotTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(lot))
        {
            throw new InvalidOperationException("Captura el lote para la orden manual");
        }

        if (!lot.All(char.IsDigit))
        {
            throw new InvalidOperationException("El lote manual debe contener solo numeros");
        }

        if (lot.Length != 9)
        {
            throw new InvalidOperationException("El lote manual debe tener exactamente 9 digitos");
        }

        return lot;
    }

    private string RequireManualDate()
    {
        var dateCode = CreateManualDateTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(dateCode))
        {
            throw new InvalidOperationException("Captura la fecha para la orden manual");
        }

        if (dateCode.Length != 6 || !dateCode.All(char.IsDigit))
        {
            throw new InvalidOperationException(
                "La fecha manual debe ser 6 digitos en formato YYMMDD (ej. 220901 para 01-sep-2022)");
        }

        return dateCode;
    }

    private string RequireSecondGs1Scan()
    {
        var secondScan = CreateGs1SecondScanTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(secondScan))
        {
            throw new InvalidOperationException("Captura el segundo codigo GS1");
        }

        return secondScan;
    }

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }

    private sealed class ServiceOrderRow
    {
        public string Id { get; init; } = string.Empty;
        public string Folio { get; init; } = string.Empty;
        public string ReadingMode { get; init; } = string.Empty;
        public string PartNumber { get; init; } = string.Empty;
        public string Gtin { get; init; } = string.Empty;
        public int Quantity { get; init; }
        public string Status { get; init; } = string.Empty;
        public string? Notes { get; init; }
        public int ReservedCount { get; init; }
        public int ProgrammedCount { get; init; }
        public int VerifiedCount { get; init; }
        public int RemainingToCapture { get; init; }

        public static ServiceOrderRow From(ServiceOrderWithProgress item) =>
            new()
            {
                Id = item.Order.Id,
                Folio = item.Order.Folio,
                ReadingMode = item.Order.ReadingMode,
                PartNumber = item.Order.PartNumber ?? string.Empty,
                Gtin = item.Order.Gtin ?? string.Empty,
                Quantity = item.Order.Quantity,
                Status = item.Order.Status,
                Notes = item.Order.Notes,
                ReservedCount = item.Progress.ReservedCount,
                ProgrammedCount = item.Progress.ProgrammedCount,
                VerifiedCount = item.Progress.VerifiedCount,
                RemainingToCapture = item.Progress.RemainingToCapture,
            };
    }
}
