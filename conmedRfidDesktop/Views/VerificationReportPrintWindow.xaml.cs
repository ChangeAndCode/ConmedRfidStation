using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public enum VerificationReportPrintMode
{
    Print,
    Reprint,
}

public partial class VerificationReportPrintWindow : Window
{
    private readonly VerificationReportDocument _report;
    private readonly VerificationReportPrintMode _mode;
    private readonly string _actionSource;
    private readonly VerificationReportService _service = AppServices.VerificationReports;
    private VerificationReportAvailableActions _actions;
    private bool _hasAttemptedPrint;

    public VerificationReportPrintWindow(
        VerificationReportDocument report,
        VerificationReportPrintMode mode,
        string actionSource)
    {
        InitializeComponent();
        _report = report;
        _mode = mode;
        _actionSource = actionSource;
        _actions = VerificationReportService.GetAvailableActions(report.Status);
        BindReport();
        ConfigureActions();
    }

    private void BindReport()
    {
        PrintedAtTextBlock.Text = DateTime.Now.ToString("g", CultureInfo.CurrentCulture);
        TitleTextBlock.Text = $"Reporte {_report.ServiceOrderFolio}";
        PartNumberTextBlock.Text = _report.PartNumber;
        LotTextBlock.Text = _report.Lot;
        ManufactureDateTextBlock.Text = _report.ManufactureDate;
        ManufacturingRepTextBlock.Text = _report.ManufacturingRepresentativeName;
        QualityRepTextBlock.Text = _report.QualityRepresentativeName;
        RowsGrid.ItemsSource = _report.Rows
            .Select(row => new VerificationReportRowView(row))
            .ToList();
    }

    private void ConfigureActions()
    {
        if (_mode == VerificationReportPrintMode.Reprint)
        {
            Title = "Reimpresion de reporte";
            ActionTitleTextBlock.Text = "Confirma el resultado de la reimpresion";
            PrintButton.Content = "Reimprimir / Guardar PDF";
            ConfirmPrintedButton.Visibility = Visibility.Collapsed;
            ConfirmInterruptedButton.Visibility = Visibility.Collapsed;
            ConfirmReprintedButton.Visibility = Visibility.Visible;
            InterruptionPanel.Visibility = Visibility.Collapsed;
            return;
        }

        ActionTitleTextBlock.Text = "Confirma el resultado de la impresion";
        ConfirmReprintedButton.Visibility = Visibility.Collapsed;
        InterruptionPanel.Visibility = _actions.CanMarkPrintInterrupted
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_mode != VerificationReportPrintMode.Print || !_actions.CanMarkPrintInterrupted)
        {
            return;
        }

        try
        {
            InterruptionCombo.ItemsSource = await _service.ListPrintInterruptionsAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            dialog.PrintVisual(PrintRoot, $"Reporte {_report.ServiceOrderFolio}");
            _hasAttemptedPrint = true;
            ConfirmPrintedButton.IsEnabled = _actions.CanMarkPrinted;
            ConfirmInterruptedButton.IsEnabled = _actions.CanMarkPrintInterrupted
                && InterruptionCombo.SelectedItem is PrintInterruptionDocument;
            ConfirmReprintedButton.IsEnabled = _actions.CanReprint;
            SetStatus("Impresion enviada. Confirma el resultado.", Brushes.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void ConfirmPrinted_Click(object sender, RoutedEventArgs e)
    {
        if (!_hasAttemptedPrint)
        {
            SetStatus("Primero imprime o guarda el PDF.", Brushes.DarkRed);
            return;
        }

        await RunStatusUpdateAsync(async () =>
        {
            await _service.MarkAsPrintedAsync(new UpdateVerificationReportStatusInput(
                _report.Id,
                Notes: NotesTextBox.Text,
                Actor: AppSession.CurrentActor,
                Source: _actionSource));

            DialogResult = true;
            Close();
        });
    }

    private async void ConfirmInterrupted_Click(object sender, RoutedEventArgs e)
    {
        if (InterruptionCombo.SelectedItem is not PrintInterruptionDocument interruption)
        {
            SetStatus("Selecciona un motivo de interrupcion.", Brushes.DarkRed);
            return;
        }

        await RunStatusUpdateAsync(async () =>
        {
            await _service.MarkPrintInterruptedAsync(new UpdateVerificationReportStatusInput(
                _report.Id,
                PrintInterruptionId: interruption.Id,
                Notes: NotesTextBox.Text,
                Actor: AppSession.CurrentActor,
                Source: _actionSource));

            DialogResult = true;
            Close();
        });
    }

    private async void ConfirmReprinted_Click(object sender, RoutedEventArgs e)
    {
        if (!_hasAttemptedPrint)
        {
            SetStatus("Primero reimprime o guarda el PDF.", Brushes.DarkRed);
            return;
        }

        await RunStatusUpdateAsync(async () =>
        {
            await _service.ReprintAsync(new UpdateVerificationReportStatusInput(
                _report.Id,
                Notes: NotesTextBox.Text,
                Actor: AppSession.CurrentActor,
                Source: _actionSource));

            DialogResult = true;
            Close();
        });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private async Task RunStatusUpdateAsync(Func<Task> action)
    {
        try
        {
            PrintButton.IsEnabled = false;
            ConfirmPrintedButton.IsEnabled = false;
            ConfirmInterruptedButton.IsEnabled = false;
            ConfirmReprintedButton.IsEnabled = false;
            await action();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
            PrintButton.IsEnabled = true;
            ConfirmPrintedButton.IsEnabled = _hasAttemptedPrint && _actions.CanMarkPrinted;
            ConfirmInterruptedButton.IsEnabled = _hasAttemptedPrint && _actions.CanMarkPrintInterrupted;
            ConfirmReprintedButton.IsEnabled = _hasAttemptedPrint && _actions.CanReprint;
        }
    }

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }

    private sealed class VerificationReportRowView(VerificationReportRowDocument row)
    {
        public string ProgrammingRecordId { get; } = row.ProgrammingRecordId;

        public string ProgrammedAtDisplay { get; } =
            row.ProgrammedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

        public string VerifiedAtDisplay { get; } =
            row.VerifiedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
    }
}
