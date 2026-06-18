using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Legacy;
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
        SupervisorRepTextBlock.Text = _report.ManufacturingRepresentativeName;
    }

    private async Task BindReportRowsAsync()
    {
        var rows = new List<VerificationReportRowView>();
        foreach (var row in _report.Rows)
        {
            var record = await AppServices.ProgrammingRecords.FindByIdAsync(row.ProgrammingRecordId);
            var rfidTagId = record?.ProgrammingData?.Rfid?.TagId
                ?? record?.VerificationData?.TagId
                ?? record?.VerificationData?.RfidPayload?.TagId
                ?? string.Empty;

            var bfcAuthCode = row.LabelSerial;
            if (string.IsNullOrWhiteSpace(bfcAuthCode))
            {
                bfcAuthCode = record?.ProgrammingData?.Rfid?.AuthCode ?? string.Empty;
                if (string.IsNullOrWhiteSpace(bfcAuthCode)
                    && !string.IsNullOrWhiteSpace(record?.VerificationData?.RfidPayloadText))
                {
                    bfcAuthCode = LegacyTagCodec.DecodePayload(record.VerificationData.RfidPayloadText).AuthCode;
                }
            }

            rows.Add(new VerificationReportRowView(rfidTagId, bfcAuthCode, row));
        }

        RowsItems.ItemsSource = rows;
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
        try
        {
            await BindReportRowsAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }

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
        if (!VerificationReportPrintHelper.TryPrintLetter(
                PrintRoot,
                $"Reporte {_report.ServiceOrderFolio}",
                out var errorMessage))
        {
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                SetStatus(errorMessage, Brushes.DarkRed);
            }

            return;
        }

        _hasAttemptedPrint = true;
        ConfirmPrintedButton.IsEnabled = _actions.CanMarkPrinted;
        ConfirmInterruptedButton.IsEnabled = _actions.CanMarkPrintInterrupted
            && InterruptionCombo.SelectedItem is PrintInterruptionDocument;
        ConfirmReprintedButton.IsEnabled = _actions.CanReprint;
        SetStatus("Impresion enviada en tamano carta. Confirma el resultado.", Brushes.DarkGreen);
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

    private sealed class VerificationReportRowView(string rfidTagId, string bfcAuthCode, VerificationReportRowDocument row)
    {
        public string RfidTagIdDisplay { get; } = string.IsNullOrWhiteSpace(rfidTagId)
            ? "—"
            : rfidTagId.Trim().ToLowerInvariant();

        public string BfcAuthCode { get; } = string.IsNullOrWhiteSpace(bfcAuthCode)
            ? "—"
            : bfcAuthCode.Trim().ToUpperInvariant();

        public string ProgrammedAtDisplay { get; } =
            row.ProgrammedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

        public string VerifiedAtDisplay { get; } =
            row.VerifiedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
    }
}
