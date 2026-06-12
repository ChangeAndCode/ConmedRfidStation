namespace ConMedRfid.Core.Legacy;

public sealed record LegacyTagLifeConfig(
    int InitialLifeMinutes,
    int RemainingLifeMinutes,
    int Multiplier);

public static class LegacyTagRules
{
    public static string ResolvePartNumberKey(string partNumber) =>
        partNumber.Trim();

    public static int ApplyAuthCodeAdjustments(int crcValue, IReadOnlyList<int> masks)
    {
        foreach (var mask in masks)
        {
            crcValue ^= mask;
        }

        return crcValue;
    }
}
