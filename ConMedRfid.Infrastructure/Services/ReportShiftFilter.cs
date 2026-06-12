namespace ConMedRfid.Infrastructure.Services;

public static class ReportShiftFilter
{
    public const string All = "";
    public const string Shift1 = "1";
    public const string Shift2 = "2";
    public const string Shift3 = "3";

    public static IReadOnlyList<(string Id, string Label)> Options { get; } =
    [
        (All, "Todos los turnos"),
        (Shift1, "Turno 1 (06:00 - 14:00)"),
        (Shift2, "Turno 2 (14:00 - 22:00)"),
        (Shift3, "Turno 3 (22:00 - 06:00)"),
    ];

    public static bool Matches(DateTime? createdAtUtc, string? shiftId)
    {
        if (string.IsNullOrWhiteSpace(shiftId))
        {
            return true;
        }

        if (createdAtUtc is null)
        {
            return false;
        }

        var hour = createdAtUtc.Value.ToLocalTime().Hour;

        return shiftId switch
        {
            Shift1 => hour is >= 6 and < 14,
            Shift2 => hour is >= 14 and < 22,
            Shift3 => hour is >= 22 or < 6,
            _ => true,
        };
    }
}
