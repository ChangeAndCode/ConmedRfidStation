using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace conmedRfidDesktop;

internal static class VerificationReportPrintHelper
{
    public static bool TryPrintLetter(FrameworkElement visual, string jobName, out string? errorMessage)
    {
        errorMessage = null;
        Transform? previousTransform = null;

        try
        {
            var dialog = new PrintDialog();
            var ticket = dialog.PrintTicket ?? new PrintTicket();
            ticket.PageMediaSize = new PageMediaSize(PageMediaSizeName.NorthAmericaLetter);
            ticket.PageOrientation = PageOrientation.Portrait;
            dialog.PrintTicket = ticket;

            if (dialog.ShowDialog() != true)
            {
                return false;
            }

            var capabilities = dialog.PrintQueue.GetPrintCapabilities(dialog.PrintTicket);
            var printableWidth = capabilities.PageImageableArea?.ExtentWidth ?? (7.5 * 96);
            var printableHeight = capabilities.PageImageableArea?.ExtentHeight ?? (10 * 96);

            visual.UpdateLayout();
            visual.Measure(new Size(printableWidth, double.PositiveInfinity));
            visual.Arrange(new Rect(0, 0, printableWidth, visual.DesiredSize.Height));

            var scale = Math.Min(1d, printableHeight / Math.Max(visual.DesiredSize.Height, 1d));
            if (scale < 0.999d)
            {
                previousTransform = visual.LayoutTransform;
                visual.LayoutTransform = new ScaleTransform(scale, scale);
                visual.UpdateLayout();
                visual.Measure(new Size(printableWidth, double.PositiveInfinity));
                visual.Arrange(new Rect(0, 0, printableWidth, visual.DesiredSize.Height));
            }

            dialog.PrintVisual(visual, jobName);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        finally
        {
            visual.LayoutTransform = previousTransform;
        }
    }
}
