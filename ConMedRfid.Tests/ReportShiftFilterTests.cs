using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class ReportShiftFilterTests
{
    [Theory]
    [InlineData(6, ReportShiftFilter.Shift1, true)]
    [InlineData(13, ReportShiftFilter.Shift1, true)]
    [InlineData(14, ReportShiftFilter.Shift1, false)]
    [InlineData(14, ReportShiftFilter.Shift2, true)]
    [InlineData(21, ReportShiftFilter.Shift2, true)]
    [InlineData(22, ReportShiftFilter.Shift2, false)]
    [InlineData(22, ReportShiftFilter.Shift3, true)]
    [InlineData(5, ReportShiftFilter.Shift3, true)]
    public void Matches_UsesLocalHour(int hour, string shiftId, bool expected)
    {
        var local = new DateTime(2026, 6, 12, hour, 30, 0, DateTimeKind.Local);
        var utc = local.ToUniversalTime();

        Assert.Equal(expected, ReportShiftFilter.Matches(utc, shiftId));
    }

    [Fact]
    public void Matches_AllShift_AcceptsAnyHour()
    {
        var utc = DateTime.UtcNow;
        Assert.True(ReportShiftFilter.Matches(utc, ReportShiftFilter.All));
        Assert.True(ReportShiftFilter.Matches(utc, null));
    }
}
