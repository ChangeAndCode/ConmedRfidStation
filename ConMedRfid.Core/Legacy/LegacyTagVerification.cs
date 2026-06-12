namespace ConMedRfid.Core.Legacy;

public sealed record WriteStationExpectedValues(
    string PartNumber,
    string Lot,
    string AuthCode,
    string DateCode,
    int InitialLifeMinutes,
    int RemainingLifeMinutes);

public sealed record LegacyVerificationResult(
    bool IsSuccess,
    string Message,
    DecodedLegacyTagPayload? Decoded = null);

public static class LegacyTagVerification
{
    public static LegacyVerificationResult VerifyWriteStation(
        WriteStationExpectedValues expected,
        DecodedLegacyTagPayload decoded)
    {
        var errors = new List<string>();

        if (!MatchesWithPadding(expected.PartNumber, decoded.PartNumber))
        {
            errors.Add($"Part No: {decoded.PartNumber}");
        }

        if (!MatchesWithPadding(expected.Lot, decoded.Lot))
        {
            errors.Add($"Lot No: {decoded.Lot}");
        }

        if (!MatchesWithPadding(expected.AuthCode, decoded.AuthCode))
        {
            errors.Add($"Auth Code: {decoded.AuthCode}");
        }

        if (!MatchesWithPadding(expected.DateCode, decoded.DateCode))
        {
            errors.Add($"Date Code: {decoded.DateCode}");
        }

        if (!MatchesWithPadding(expected.InitialLifeMinutes.ToString(), decoded.InitialLifeMinutes.ToString()))
        {
            errors.Add($"Init Life: {decoded.InitialLifeMinutes}");
        }

        if (!MatchesWithPadding(expected.RemainingLifeMinutes.ToString(), decoded.RemainingLife1Minutes.ToString()) ||
            !MatchesWithPadding(expected.RemainingLifeMinutes.ToString(), decoded.RemainingLife2Minutes.ToString()))
        {
            errors.Add($"Rem Life: {decoded.RemainingLife1Minutes}, {decoded.RemainingLife2Minutes}");
        }

        if (errors.Count == 0)
        {
            return new LegacyVerificationResult(true, "READ COMPLETE, TAG VERIFIED", decoded);
        }

        return new LegacyVerificationResult(false, string.Concat(errors), decoded);
    }

    public static LegacyVerificationResult VerifyReadStation(
        string selectedPartNumber,
        LegacyTagLifeConfig lifeConfig,
        DecodedLegacyTagPayload decoded)
    {
        var errors = new List<string>();

        if (decoded.InitialLifeMinutes != lifeConfig.InitialLifeMinutes)
        {
            errors.Add($"INIT LIFE READ AS {decoded.InitialLifeMinutes}. ");
        }

        if (decoded.RemainingLife1Minutes != lifeConfig.RemainingLifeMinutes)
        {
            errors.Add($"REM LIFE READ AS {decoded.RemainingLife1Minutes}. ");
        }

        if (decoded.RemainingLife2Minutes != lifeConfig.RemainingLifeMinutes)
        {
            errors.Add($"REM LIFE 2 READ AS {decoded.RemainingLife2Minutes}. ");
        }

        if (!MatchesWithPadding(selectedPartNumber, decoded.PartNumber))
        {
            errors.Add($"PART NO READ AS {decoded.PartNumber}. ");
        }

        if (errors.Count == 0)
        {
            return new LegacyVerificationResult(true, "VERIFICATION SUCCESSFUL", decoded);
        }

        return new LegacyVerificationResult(false, "VERIFY FAILED, " + string.Concat(errors), decoded);
    }

    private static bool MatchesWithPadding(string expected, string actual)
    {
        var paddedExpected = expected;

        for (var index = 0; index <= 10; index++)
        {
            if (string.Equals(paddedExpected, actual, StringComparison.Ordinal))
            {
                return true;
            }

            paddedExpected += " ";
        }

        return false;
    }
}
