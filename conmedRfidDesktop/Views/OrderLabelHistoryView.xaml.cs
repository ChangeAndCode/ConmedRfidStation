using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ConMedRfid.Core.Legacy;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class OrderLabelHistoryView : UserControl
{
    private const string ActiveOrdersScope = "Activas";
    private const string AllOrdersScope = "Todas";

    private readonly ServiceOrderManagementService _orders = AppServices.ServiceOrderManagement;
    private readonly ProgrammingRecordRepository _records = AppServices.ProgrammingRecords;
    private readonly DispatcherTimer _autoRefreshTimer;
    private List<OrderOption> _orderOptions = [];
    private bool _suppressOrderSelectionChange;

    public OrderLabelHistoryView()
    {
        InitializeComponent();
        OrderScopeCombo.ItemsSource = new[] { ActiveOrdersScope, AllOrdersScope };
        OrderScopeCombo.SelectedIndex = 0;
        _autoRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(4),
        };
        _autoRefreshTimer.Tick += AutoRefreshTimer_Tick;
    }

    private async void OrderLabelHistoryView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadOrdersAsync();

    private void OrderLabelHistoryView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            StartAutoRefresh();
            _ = ReloadHistoryAsync();
            return;
        }

        StopAutoRefresh();
    }

    private void StartAutoRefresh()
    {
        if (AutoRefreshCheckBox.IsChecked == true)
        {
            _autoRefreshTimer.Start();
        }
    }

    private void StopAutoRefresh() => _autoRefreshTimer.Stop();

    private void AutoRefreshCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        if (IsVisible && AutoRefreshCheckBox.IsChecked == true)
        {
            StartAutoRefresh();
        }
        else
        {
            StopAutoRefresh();
        }
    }

    private async void AutoRefreshTimer_Tick(object? sender, EventArgs e) =>
        await ReloadHistoryAsync();

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await ReloadHistoryAsync(refreshOrders: true);

    private async void OrderScopeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ReloadOrdersAsync();
        }
    }

    private async void OrderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressOrderSelectionChange || !IsLoaded)
        {
            return;
        }

        await ReloadHistoryAsync();
    }

    private async Task ReloadOrdersAsync()
    {
        try
        {
            var selectedId = (OrderCombo.SelectedItem as OrderOption)?.OrderId;
            var scope = OrderScopeCombo.SelectedItem as string ?? ActiveOrdersScope;
            var rows = await _orders.ListWithProgressAsync(new ServiceOrderListFilters());
            _orderOptions = rows
                .Where(row => scope != ActiveOrdersScope
                    || row.Order.Status is ServiceOrderStatuses.Open or ServiceOrderStatuses.Paused)
                .OrderByDescending(row => row.Order.CreatedAt ?? DateTime.MinValue)
                .ThenByDescending(row => row.Order.Folio, StringComparer.OrdinalIgnoreCase)
                .Select(row => new OrderOption(row))
                .ToList();

            _suppressOrderSelectionChange = true;
            OrderCombo.ItemsSource = _orderOptions;
            var nextSelection = _orderOptions.FirstOrDefault(option => option.OrderId == selectedId)
                ?? _orderOptions.FirstOrDefault(option =>
                    option.Status == ServiceOrderStatuses.Open
                    && option.Progress.ProgrammedCount + option.Progress.VerifiedCount > 0)
                ?? _orderOptions.FirstOrDefault();
            OrderCombo.SelectedItem = nextSelection;
            _suppressOrderSelectionChange = false;

            await ReloadHistoryAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadHistoryAsync(bool refreshOrders = false)
    {
        if (refreshOrders)
        {
            await ReloadOrdersAsync();
            return;
        }

        try
        {
            if (OrderCombo.SelectedItem is not OrderOption selected)
            {
                HistoryGrid.ItemsSource = Array.Empty<LabelHistoryRow>();
                SetStatus("Selecciona una orden para ver su historial.", Brushes.DarkGoldenrod);
                return;
            }

            var programmed = await _records.ListProgrammedByServiceOrderAsync(selected.OrderId);
            var verified = await _records.ListVerifiedByServiceOrderAsync(selected.OrderId);
            var records = programmed
                .Concat(verified)
                .OrderBy(record => record.ProgrammedAt ?? record.CreatedAt ?? DateTime.MinValue)
                .ThenBy(record => record.Id, StringComparer.Ordinal)
                .ToList();

            var rows = records
                .Select((record, index) => BuildRow(index + 1, record))
                .ToList();

            HistoryGrid.ItemsSource = rows;
            var progress = (await _orders.GetWithProgressAsync(selected.OrderId))?.Progress
                ?? selected.Progress;
            SetStatus(
                $"{selected.Folio}: {rows.Count} etiqueta(s) registrada(s) | Programadas {progress.ProgrammedCount} | Verificadas {progress.VerifiedCount} | Objetivo {selected.Quantity}",
                Brushes.Black);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private static LabelHistoryRow BuildRow(int index, ProgrammingRecordDocument record)
    {
        var tagId = record.ProgrammingData?.Rfid?.TagId
            ?? record.VerificationData?.TagId
            ?? record.VerificationData?.RfidPayload?.TagId
            ?? string.Empty;

        return new LabelHistoryRow
        {
            Index = index,
            TagId = tagId,
            BfcAuthCode = ResolveBfcAuthCode(record),
            Lot = record.Lot ?? record.VerificationData?.RfidPayload?.Lot ?? string.Empty,
            ManufactureDate = record.ManufactureDate
                ?? record.VerificationData?.RfidPayload?.ManufactureDate
                ?? string.Empty,
            Status = FormatStatus(record.Status),
            ProgrammedAtDisplay = FormatTimestamp(record.ProgrammedAt),
            VerifiedAtDisplay = FormatTimestamp(record.VerifiedAt),
            ProgrammedBy = record.ProgrammingData?.ProgrammedBy ?? string.Empty,
        };
    }

    private static string ResolveBfcAuthCode(ProgrammingRecordDocument record)
    {
        var authCode = record.ProgrammingData?.Rfid?.AuthCode;
        if (!string.IsNullOrWhiteSpace(authCode))
        {
            return authCode.Trim().ToUpperInvariant();
        }

        if (!string.IsNullOrWhiteSpace(record.VerificationData?.RfidPayloadText))
        {
            return LegacyTagCodec.DecodePayload(record.VerificationData.RfidPayloadText).AuthCode;
        }

        return string.Empty;
    }

    private static string FormatStatus(string status) =>
        status switch
        {
            ProgrammingRecordStatuses.Programmed => "Escrita",
            ProgrammingRecordStatuses.Verified => "Verificada",
            _ => status,
        };

    private static string FormatTimestamp(DateTime? value) =>
        value is null
            ? "—"
            : value.Value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }

    private sealed class OrderOption(ServiceOrderWithProgress row)
    {
        public string OrderId { get; } = row.Order.Id;
        public string Folio { get; } = row.Order.Folio;
        public string Status { get; } = row.Order.Status;
        public int Quantity { get; } = row.Order.Quantity;
        public ServiceOrderProgress Progress { get; } = row.Progress;
        public string DisplayName =>
            $"{row.Order.Folio} ({row.Order.Status}) — {row.Progress.ProgrammedCount + row.Progress.VerifiedCount}/{row.Order.Quantity}";
    }

    private sealed class LabelHistoryRow
    {
        public int Index { get; init; }
        public string TagId { get; init; } = string.Empty;
        public string BfcAuthCode { get; init; } = string.Empty;
        public string Lot { get; init; } = string.Empty;
        public string ManufactureDate { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public string ProgrammedAtDisplay { get; init; } = string.Empty;
        public string VerifiedAtDisplay { get; init; } = string.Empty;
        public string ProgrammedBy { get; init; } = string.Empty;
    }
}
