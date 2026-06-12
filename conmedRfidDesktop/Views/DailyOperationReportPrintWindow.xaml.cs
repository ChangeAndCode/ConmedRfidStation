using System.Globalization;
using System.Windows;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class DailyOperationReportPrintWindow : Window
{
    private readonly IReadOnlyList<VerificationReportDocument> _reports;
    private readonly string _periodLabel;

    public DailyOperationReportPrintWindow(
        IReadOnlyList<VerificationReportDocument> reports,
        string periodLabel)
    {
        InitializeComponent();
        _reports = reports;
        _periodLabel = periodLabel;
        BindReport();
    }

    private void BindReport()
    {
        PrintedAtTextBlock.Text = DateTime.Now.ToString("g", CultureInfo.CurrentCulture);
        PeriodTextBlock.Text = $"Periodo: {_periodLabel}";

        var lines = DailyOperationReportBuilder.BuildLines(_reports);
        var partSummaries = DailyOperationReportBuilder.BuildPartSummaries(_reports);
        var totalQty = _reports.Sum(report => report.Quantity);

        SummaryTextBlock.Text =
            $"{_reports.Count} orden(es) | {partSummaries.Count} numero(s) de parte | {totalQty} pieza(s) reportadas";

        LinesItems.ItemsSource = lines;
        PartSummaryItems.ItemsSource = partSummaries;
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        if (!VerificationReportPrintHelper.TryPrintLetter(
                PrintRoot,
                $"Reporte operacion diaria {_periodLabel}",
                out var errorMessage))
        {
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                MessageBox.Show(this, errorMessage, "Impresion", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
