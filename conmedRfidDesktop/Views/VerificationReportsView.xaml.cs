using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class VerificationReportsView : UserControl
{
    private readonly VerificationReportService _reports = AppServices.VerificationReports;
    private readonly PartConfigRepository _partConfigs = AppServices.PartConfigs;
    private List<VerificationReportRow> _rows = [];
    private VerificationReportDocument? _selectedReport;
    private bool _suppressDateSync;

    public VerificationReportsView()
    {
        InitializeComponent();
        FilterStatusCombo.ItemsSource = new[]
        {
            "Todos",
            VerificationReportStatuses.Generated,
            VerificationReportStatuses.PrintInterrupted,
            VerificationReportStatuses.Printed,
            VerificationReportStatuses.Reprinted,
        };
        FilterStatusCombo.SelectedIndex = 0;
        FilterShiftCombo.ItemsSource = ReportShiftFilter.Options;
        FilterShiftCombo.SelectedIndex = 0;
    }

    private async void VerificationReportsView_Loaded(object sender, RoutedEventArgs e)
    {
        EligibleOrdersPanel.Visibility = AppRoleAccess.IsSupervisor
            ? Visibility.Visible
            : Visibility.Collapsed;

        await LoadPartFilterAsync();
        await ReloadAsync();
    }

    private async Task LoadPartFilterAsync()
    {
        try
        {
            var parts = (await _partConfigs.ListActiveLegacyAsync())
                .Select(part => part.PartNumber.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(part => part, StringComparer.OrdinalIgnoreCase)
                .Prepend("Todos")
                .ToList();

            FilterPartCombo.ItemsSource = parts;
            FilterPartCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void Search_Click(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private async void DailyReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var filters = DailyOperationReportBuilder.WithDefaultToday(BuildFilters());
            var reports = await _reports.ListAsync(filters);
            if (reports.Count == 0)
            {
                SetStatus(
                    "No hay reportes generados para el periodo seleccionado. Genera los folios pendientes primero.",
                    Brushes.DarkRed);
                return;
            }

            var window = new DailyOperationReportPrintWindow(
                reports,
                DailyOperationReportBuilder.DescribePeriod(filters))
            {
                Owner = Window.GetWindow(this),
            };

            window.ShowDialog();
            SetStatus($"Reporte diario listo: {reports.Count} orden(es).", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        FilterPartCombo.SelectedIndex = 0;
        FilterStatusCombo.SelectedIndex = 0;
        FilterShiftCombo.SelectedIndex = 0;
        FilterDayPicker.SelectedDate = null;
        FilterFromPicker.SelectedDate = null;
        FilterToPicker.SelectedDate = null;
        await ReloadAsync();
    }

    private void FilterDate_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _suppressDateSync)
        {
            return;
        }

        if (sender == FilterDayPicker && FilterDayPicker.SelectedDate is not null)
        {
            _suppressDateSync = true;
            FilterFromPicker.SelectedDate = null;
            FilterToPicker.SelectedDate = null;
            _suppressDateSync = false;
        }
        else if ((sender == FilterFromPicker || sender == FilterToPicker)
                 && (FilterFromPicker.SelectedDate is not null || FilterToPicker.SelectedDate is not null))
        {
            _suppressDateSync = true;
            FilterDayPicker.SelectedDate = null;
            _suppressDateSync = false;
        }
    }

    private void ReportsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReportsGrid.SelectedItem is VerificationReportRow row)
        {
            _selectedReport = row.Report;
            _ = UpdateActionButtonsAsync();
            SelectedDetailTextBlock.Text =
                $"Folio {row.Folio} | Part {row.PartNumber} | Lote {row.Lot} | Fecha mfg {row.ManufactureDate} | "
                + $"Qty {row.Quantity} | {row.StatusDisplay} | Generado {row.CreatedAtDisplay}";
            return;
        }

        _selectedReport = null;
        SelectedDetailTextBlock.Text = "Selecciona un reporte para ver detalle e imprimir.";
        _ = UpdateActionButtonsAsync();
    }

    private async Task ReloadAsync()
    {
        try
        {
            var filters = BuildFilters();
            var reports = await _reports.ListAsync(filters);
            _rows = reports
                .Select(report => new VerificationReportRow(report))
                .ToList();

            ReportsGrid.ItemsSource = _rows;
            SummaryTextBlock.Text = BuildSummaryText(filters, _rows.Count);
            SetStatus(string.Empty, Brushes.Black);

            if (AppRoleAccess.IsSupervisor)
            {
                await LoadEligibleOrdersAsync();
            }

            if (_selectedReport is not null)
            {
                var selected = _rows.FirstOrDefault(row => row.Report.Id == _selectedReport.Id);
                ReportsGrid.SelectedItem = selected;
            }
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task LoadEligibleOrdersAsync()
    {
        var eligible = await _reports.ListOrdersEligibleForReportAsync();
        EligibleOrdersGrid.ItemsSource = eligible
            .Where(item => item.ExistingReport is null)
            .Select(item => new EligibleOrderRow(item))
            .ToList();
    }

    private async void GenerateReport_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: EligibleOrderRow row } || !row.CanGenerate)
        {
            return;
        }

        try
        {
            var report = await _reports.CreateAsync(
                new CreateVerificationReportInput(row.ServiceOrderId, Actor: AppSession.CurrentActor));

            OpenPrintWindow(report, VerificationReportPrintMode.Print);
            await ReloadAsync();
            SetStatus($"Reporte generado para folio {row.Folio}.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private static string BuildSummaryText(VerificationReportListFilters filters, int count)
    {
        var summary = $"{count} reporte(s) encontrado(s)";
        var activeFilters = DescribeActiveFilters(filters);
        if (activeFilters.Count == 0)
        {
            return summary;
        }

        var hint = count == 0
            ? " Prueba Limpiar si esperabas ver reportes de otra fecha o turno."
            : string.Empty;

        return $"{summary} | Filtros: {string.Join(", ", activeFilters)}{hint}";
    }

    private static List<string> DescribeActiveFilters(VerificationReportListFilters filters)
    {
        var active = new List<string>();

        if (!string.IsNullOrWhiteSpace(filters.PartNumber))
        {
            active.Add($"Part {filters.PartNumber}");
        }

        if (!string.IsNullOrWhiteSpace(filters.Status))
        {
            active.Add($"Status {filters.Status}");
        }

        if (!string.IsNullOrWhiteSpace(filters.Shift))
        {
            active.Add($"Turno {filters.Shift}");
        }

        if (filters.CreatedOn is DateOnly day)
        {
            active.Add($"Dia {day:dd/MM/yyyy}");
        }
        else
        {
            if (filters.CreatedFrom is DateOnly from)
            {
                active.Add($"Desde {from:dd/MM/yyyy}");
            }

            if (filters.CreatedTo is DateOnly to)
            {
                active.Add($"Hasta {to:dd/MM/yyyy}");
            }
        }

        return active;
    }

    private VerificationReportListFilters BuildFilters()
    {
        var status = FilterStatusCombo.SelectedItem as string;
        var part = FilterPartCombo.SelectedItem as string;

        DateOnly? createdOn = FilterDayPicker.SelectedDate is DateTime day
            ? DateOnly.FromDateTime(day)
            : null;

        DateOnly? createdFrom = FilterFromPicker.SelectedDate is DateTime from
            ? DateOnly.FromDateTime(from)
            : null;

        DateOnly? createdTo = FilterToPicker.SelectedDate is DateTime to
            ? DateOnly.FromDateTime(to)
            : null;

        return new VerificationReportListFilters(
            Status: status is "Todos" or null ? null : status,
            PartNumber: part is "Todos" or null ? null : part,
            CreatedOn: createdOn,
            CreatedFrom: createdOn is null ? createdFrom : null,
            CreatedTo: createdOn is null ? createdTo : null,
            Shift: FilterShiftCombo.SelectedValue as string);
    }

    private async Task UpdateActionButtonsAsync()
    {
        var actions = _selectedReport is null
            ? null
            : VerificationReportService.GetAvailableActions(_selectedReport.Status);

        PrintButton.IsEnabled = _selectedReport is not null;
        MarkPrintedButton.IsEnabled = actions?.CanMarkPrinted == true;
        MarkInterruptedButton.IsEnabled = actions?.CanMarkPrintInterrupted == true;
        ReprintButton.IsEnabled = actions?.CanReprint == true;

        if (actions?.CanMarkPrintInterrupted == true)
        {
            try
            {
                InterruptionCombo.ItemsSource = await _reports.ListPrintInterruptionsAsync();
                InterruptionPickerPanel.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                InterruptionPickerPanel.Visibility = Visibility.Collapsed;
                SetStatus(ex.Message, Brushes.DarkRed);
            }

            return;
        }

        InterruptionPickerPanel.Visibility = Visibility.Collapsed;
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedReport is null)
        {
            return;
        }

        OpenPrintWindow(_selectedReport, VerificationReportPrintMode.Print);
    }

    private async void MarkPrinted_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedReport is null)
        {
            return;
        }

        try
        {
            await _reports.MarkAsPrintedAsync(new UpdateVerificationReportStatusInput(
                _selectedReport.Id,
                Actor: AppSession.CurrentActor,
                Source: VerificationReportActionSources.AuthenticatedDashboard));

            await ReloadAsync();
            SetStatus("Reporte marcado como impreso.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void MarkInterrupted_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedReport is null)
        {
            return;
        }

        try
        {
            if (InterruptionCombo.SelectedItem is not PrintInterruptionDocument interruption)
            {
                throw new InvalidOperationException("Selecciona un motivo de interrupcion");
            }

            await _reports.MarkPrintInterruptedAsync(new UpdateVerificationReportStatusInput(
                _selectedReport.Id,
                PrintInterruptionId: interruption.Id,
                Actor: AppSession.CurrentActor,
                Source: VerificationReportActionSources.AuthenticatedDashboard));

            await ReloadAsync();
            SetStatus("Reporte marcado como impresion interrumpida.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void Reprint_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedReport is null)
        {
            return;
        }

        OpenPrintWindow(_selectedReport, VerificationReportPrintMode.Reprint);
    }

    private void OpenPrintWindow(VerificationReportDocument report, VerificationReportPrintMode mode)
    {
        var window = new VerificationReportPrintWindow(
            report,
            mode,
            VerificationReportActionSources.AuthenticatedDashboard)
        {
            Owner = Window.GetWindow(this),
        };

        if (window.ShowDialog() == true)
        {
            _ = ReloadAsync();
        }
    }

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }

    private static string FormatStatus(string status) =>
        status switch
        {
            VerificationReportStatuses.Generated => "Generado",
            VerificationReportStatuses.PrintInterrupted => "Impresion interrumpida",
            VerificationReportStatuses.Printed => "Impreso",
            VerificationReportStatuses.Reprinted => "Reimpreso",
            _ => status,
        };

    private sealed class EligibleOrderRow
    {
        public EligibleOrderRow(ServiceOrderReportEligibility eligibility)
        {
            ServiceOrderId = eligibility.Order.Id;
            Folio = eligibility.Order.Folio;
            PartNumber = eligibility.Order.PartNumber ?? string.Empty;
            VerifiedDisplay = $"{eligibility.Progress.VerifiedCount}/{eligibility.Order.Quantity}";
            CanGenerate = eligibility.ExistingReport is null
                && !string.IsNullOrWhiteSpace(eligibility.Order.CreatedByUsername);
            SupervisorDisplay = eligibility.Order.CreatedByUsername ?? "Sin supervisor";
            ReportStatusDisplay = eligibility.ExistingReport is null
                ? "Sin reporte"
                : FormatStatus(eligibility.ExistingReport.Status);
        }

        public string ServiceOrderId { get; }

        public string Folio { get; }

        public string PartNumber { get; }

        public string VerifiedDisplay { get; }

        public string ReportStatusDisplay { get; }

        public string SupervisorDisplay { get; }

        public bool CanGenerate { get; }
    }

    private sealed class VerificationReportRow
    {
        public VerificationReportRow(VerificationReportDocument report)
        {
            Report = report;
            Folio = report.ServiceOrderFolio;
            PartNumber = report.PartNumber;
            Lot = report.Lot;
            ManufactureDate = report.ManufactureDate;
            Quantity = report.Quantity;
            StatusDisplay = FormatStatus(report.Status);
            CreatedAtDisplay = report.CreatedAt?.ToLocalTime().ToString(
                "g",
                CultureInfo.CurrentCulture) ?? string.Empty;
        }

        public VerificationReportDocument Report { get; }

        public string Folio { get; }

        public string PartNumber { get; }

        public string Lot { get; }

        public string ManufactureDate { get; }

        public int Quantity { get; }

        public string StatusDisplay { get; }

        public string CreatedAtDisplay { get; }
    }
}
