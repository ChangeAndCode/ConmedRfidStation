namespace ConMedRfid.Core.Rfid;

internal static class Stpv3Crc
{
    public static string Calculate(string packetCore)
    {
        ushort crc = 0;
        var charIndex = 0;

        while (charIndex < packetCore.Length)
        {
            var pair = packetCore.Substring(charIndex, Math.Min(2, packetCore.Length - charIndex));
            charIndex += 2;

            if (pair.Length < 2)
            {
                continue;
            }

            var dataByte = Convert.ToByte(pair, 16);
            ushort crc16 = crc;

            crc16 ^= dataByte;

            for (var bit = 0; bit < 8; bit++)
            {
                if ((crc16 & 0x1) == 0x1)
                {
                    crc16 = (ushort)((crc16 >> 1) ^ 0x8408);
                }
                else
                {
                    crc16 >>= 1;
                }
            }

            crc = crc16;
        }

        return crc.ToString("X4");
    }
}
