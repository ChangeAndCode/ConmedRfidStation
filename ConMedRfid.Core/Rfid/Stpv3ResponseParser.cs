namespace ConMedRfid.Core.Rfid;

internal static class Stpv3ResponseParser
{
    public static string ParseSelectTagId(byte[] buffer)
    {
        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("Board connection error. Check connection hardware.");
        }

        var responseHex = BytesToHex(buffer);
        var commandCode = GetCommandCode(responseHex);

        if (commandCode == "8101")
        {
            throw new InvalidOperationException("No Tag in Field");
        }

        var tagIdByteLength = Convert.ToInt32(responseHex.Substring(14, 4), 16);

        if (tagIdByteLength <= 0)
        {
            throw new InvalidOperationException("SELECT FAILED: respuesta invalida del lector.");
        }

        var tagId = responseHex.Substring(18, tagIdByteLength * 2);

        if (string.IsNullOrWhiteSpace(tagId))
        {
            throw new InvalidOperationException("SELECT FAILED: tagId vacio.");
        }

        return tagId;
    }

    public static string ParseReadTagData(byte[] buffer)
    {
        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("READ FAILED");
        }

        var responseHex = BytesToHex(buffer);
        var commandCode = GetCommandCode(responseHex);

        if (commandCode != "0102")
        {
            throw new InvalidOperationException($"READ FAILED: codigo={commandCode}");
        }

        var tagDataLen = Convert.ToInt32(responseHex.Substring(10, 4), 16) * 2;
        var tagData = responseHex.Substring(14, tagDataLen);

        if (string.IsNullOrWhiteSpace(tagData))
        {
            throw new InvalidOperationException("READ FAILED");
        }

        return tagData;
    }

    public static void EnsureWriteSuccess(byte[] buffer)
    {
        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("WRITE FAILED");
        }

        var commandCode = GetCommandCode(BytesToHex(buffer));

        if (commandCode == "8103")
        {
            throw new InvalidOperationException("WRITE FAILED: el lector rechazo la escritura.");
        }

        if (commandCode != "0103")
        {
            throw new InvalidOperationException($"WRITE FAILED: codigo={commandCode}");
        }
    }

    private static string GetCommandCode(string responseHex)
    {
        if (responseHex.Length < 10)
        {
            return string.Empty;
        }

        return responseHex.Substring(6, 4);
    }

    private static string BytesToHex(byte[] bytes) =>
        Convert.ToHexString(bytes);
}
