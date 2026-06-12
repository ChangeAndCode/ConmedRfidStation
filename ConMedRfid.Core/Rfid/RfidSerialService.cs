using System.IO.Ports;

namespace ConMedRfid.Core.Rfid;

public sealed class RfidSerialService : IDisposable
{
    public const int LegacyPayloadHexLength = 96;

    private const int BaudRate = 38400;
    private const int ResponseDelayMs = 500;
    private const int MaxAttempts = 6;

    private readonly SerialPort _port = new();
    private string _portName = string.Empty;

    public static string[] GetPortNames() => SerialPort.GetPortNames();

    public string PortName
    {
        get => _portName;
        set
        {
            _portName = value?.Trim() ?? string.Empty;
            OpenPort();
        }
    }

    public bool IsOpen => _port.IsOpen;

    public void OpenPort()
    {
        if (string.IsNullOrWhiteSpace(_portName))
        {
            throw new InvalidOperationException("Selecciona un puerto COM.");
        }

        if (_port.IsOpen)
        {
            _port.Close();
        }

        _port.BaudRate = BaudRate;
        _port.DataBits = 8;
        _port.StopBits = StopBits.One;
        _port.Parity = Parity.None;
        _port.PortName = _portName;
        _port.Open();
    }

    public void ClosePort()
    {
        if (_port.IsOpen)
        {
            _port.Close();
        }
    }

    public string ReadTagId()
    {
        EnsurePortOpen();

        var packet = Stpv3PacketBuilder.BuildSelectTagPacket();
        var response = SendAndReceive(packet);
        return Stpv3ResponseParser.ParseSelectTagId(response);
    }

    public string ReadTagData(string tagId)
    {
        EnsurePortOpen();

        var packet = Stpv3PacketBuilder.BuildReadTagDataPacket(tagId);
        var response = ExecuteWithRetries(packet, Stpv3ResponseParser.ParseReadTagData);
        return response;
    }

    public RfidTagSnapshot ReadTagSnapshot()
    {
        var tagId = ReadTagId();
        var payloadHex = ReadTagData(tagId);
        return new RfidTagSnapshot(tagId, payloadHex);
    }

    public void WriteTagData(string tagId, string payloadHex)
    {
        EnsurePortOpen();

        if (string.Equals(tagId, "No Tag in Field", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("WRITE FAILED");
        }

        var packet = Stpv3PacketBuilder.BuildWriteTagDataPacket(tagId, payloadHex);
        ExecuteWithRetries(packet, Stpv3ResponseParser.EnsureWriteSuccess);
    }

    public void Dispose()
    {
        ClosePort();
        _port.Dispose();
    }

    private void EnsurePortOpen()
    {
        if (!_port.IsOpen)
        {
            OpenPort();
        }
    }

    private byte[] SendAndReceive(byte[] packet)
    {
        _port.DiscardInBuffer();
        _port.DiscardOutBuffer();
        _port.Write(packet, 0, packet.Length);
        Thread.Sleep(ResponseDelayMs);

        var bytesToRead = _port.BytesToRead;
        if (bytesToRead <= 0)
        {
            return [];
        }

        var buffer = new byte[bytesToRead];
        _port.Read(buffer, 0, bytesToRead);
        return buffer;
    }

    private T ExecuteWithRetries<T>(byte[] packet, Func<byte[], T> parseResponse)
    {
        Exception? lastError = null;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                var response = SendAndReceive(packet);
                return parseResponse(response);
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }

        throw lastError ?? new InvalidOperationException("Operacion RFID fallida.");
    }

    private void ExecuteWithRetries(byte[] packet, Action<byte[]> parseResponse)
    {
        ExecuteWithRetries(packet, buffer =>
        {
            parseResponse(buffer);
            return true;
        });
    }
}

public sealed record RfidTagSnapshot(string TagId, string PayloadHex);
