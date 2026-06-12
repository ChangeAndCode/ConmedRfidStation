using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Core.Rfid;

namespace conmedRfidDesktop;

public partial class MainWindow : Window
{
    private readonly RfidSerialService _rfid = new();
    private static readonly string BlankPayloadHex = string.Concat(Enumerable.Repeat("20", 48));

    public MainWindow()
    {
        InitializeComponent();
        RefreshPorts();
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

        SetStatus("Puertos COM actualizados.", Brushes.Black);
    }

    private void ReadTagId_Click(object sender, RoutedEventArgs e)
    {
        RunRfidAction("Leyendo Tag ID...", () =>
        {
            var tagId = _rfid.ReadTagId();
            TagIdTextBox.Text = tagId;
            SetStatus("Tag ID leido correctamente.", Brushes.DarkGreen);
        });
    }

    private void ReadPayload_Click(object sender, RoutedEventArgs e)
    {
        RunRfidAction("Leyendo payload...", () =>
        {
            var snapshot = _rfid.ReadTagSnapshot();
            TagIdTextBox.Text = snapshot.TagId;
            PayloadTextBox.Text = snapshot.PayloadHex;
            SetStatus("Payload leido correctamente.", Brushes.DarkGreen);
        });
    }

    private void WritePayload_Click(object sender, RoutedEventArgs e)
    {
        var payload = PayloadTextBox.Text.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal)
            .Trim()
            .ToUpperInvariant();

        if (payload.Length != RfidSerialService.LegacyPayloadHexLength)
        {
            SetStatus(
                $"El payload debe tener {RfidSerialService.LegacyPayloadHexLength} caracteres hex.",
                Brushes.DarkRed);
            return;
        }

        RunRfidAction("Escribiendo payload...", () =>
        {
            var tagId = string.IsNullOrWhiteSpace(TagIdTextBox.Text)
                ? _rfid.ReadTagId()
                : TagIdTextBox.Text.Trim().ToUpperInvariant();

            TagIdTextBox.Text = tagId;
            _rfid.WriteTagData(tagId, payload);
            SetStatus("WRITE COMPLETE", Brushes.DarkGreen);
        });
    }

    private void WriteBlankPayload_Click(object sender, RoutedEventArgs e)
    {
        PayloadTextBox.Text = BlankPayloadHex;
        WritePayload_Click(sender, e);
    }

    private void RunRfidAction(string workingMessage, Action action)
    {
        try
        {
            EnsurePortSelected();
            SetStatus(workingMessage, Brushes.DarkGoldenrod);
            action();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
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

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }

    protected override void OnClosed(EventArgs e)
    {
        _rfid.Dispose();
        base.OnClosed(e);
    }
}
