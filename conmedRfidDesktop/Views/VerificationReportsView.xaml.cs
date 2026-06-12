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
    private List<VerificationReportRow> _rows = [];
    private VerificationReportDocument? _selectedReport;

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
    }

    private async void VerificationReportsView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private async void FilterStatusCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ReloadAsync();
        }
    }

    private void ReportsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReportsGrid.SelectedItem is VerificationReportRow row)
        {
            _selectedReport = row.Report;
            UpdateActionButtons();
            SelectedDetailTextBlock.Text =
                $"Folio {row.Folio} | Part {row.PartNumber} | Lote {row.Lot} | Status {row.Status}";
            return;
        }

        _selectedReport = null;
        SelectedDetailTextBlock.Text = string.Empty;
        UpdateActionButtons();
    }

    private async Task ReloadAsync()
    {
        try
        {
            var status = FilterStatusCombo.SelectedItem as string;
            var filters = new VerificationReportListFilters(
                Status: status is "Todos" or null ? null : status);

            var reports = await _reports.ListAsync(filters);
            _rows = reports
                .Select(report => new VerificationReportRow(report))
                .ToList();

            ReportsGrid.ItemsSource = _rows;
            SummaryTextBlock.Text = $"{_rows.Count} reportes cargados";
            SetStatus(string.Empty, Brushes.Black);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void UpdateActionButtons()
    {
        var actions = _selectedReport is null
            ? null
            : VerificationReportService.GetAvailableActions(_selectedReport.Status);

        PrintButton.IsEnabled = _selectedReport is not null;
        MarkPrintedButton.IsEnabled = actions?.CanMarkPrinted == true;
        MarkInterruptedButton.IsEnabled = actions?.CanMarkPrintInterrupted == true;
        ReprintButton.IsEnabled = actions?.CanReprint == true;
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
            var interruptions = await _reports.ListPrintInterruptionsAsync();
            if (interruptions.Count == 0)
            {
                throw new InvalidOperationException("No hay motivos de interrupcion configurados");
            }

            await _reports.MarkPrintInterruptedAsync(new UpdateVerificationReportStatusInput(
                _selectedReport.Id,
                PrintInterruptionId: interruptions[0].Id,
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

    private sealed class VerificationReportRow
    {
        public VerificationReportRow(VerificationReportDocument report)
        {
            Report = report;
            Folio = report.ServiceOrderFolio;
            PartNumber = report.PartNumber;
            Lot = report.Lot;
            Quantity = report.Quantity;
            Status = report.Status;
            CreatedAtDisplay = report.CreatedAt?.ToLocalTime().ToString(
                "g",
                CultureInfo.CurrentCulture) ?? string.Empty;
        }

        public VerificationReportDocument Report { get; }

        public string Folio { get; }

        public string PartNumber { get; }

        public string Lot { get; }

        public int Quantity { get; }

        public string Status { get; }

        public string CreatedAtDisplay { get; }
    }
}
