using System.Windows;
using ConMedRfid.Infrastructure.Services;
using conmedRfidDesktop.Views;

namespace conmedRfidDesktop;

public static class VerificationReportWorkflow
{
    public static async Task TryOfferReportAfterVerificationAsync(Window? owner, string? serviceOrderId)
    {
        if (string.IsNullOrWhiteSpace(serviceOrderId))
        {
            return;
        }

        var summary = await AppServices.VerificationReports.GetSummaryForServiceOrderAsync(serviceOrderId);
        if (!summary.CanGenerate)
        {
            return;
        }

        try
        {
            var report = await AppServices.VerificationReports.CreateAsync(
                new CreateVerificationReportInput(serviceOrderId, Actor: AppSession.CurrentActor));

            var window = new VerificationReportPrintWindow(
                report,
                VerificationReportPrintMode.Print,
                VerificationReportActionSources.PublicStation);

            if (owner is not null)
            {
                window.Owner = owner;
            }

            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                owner,
                ex.Message,
                "Reporte de verificacion",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
