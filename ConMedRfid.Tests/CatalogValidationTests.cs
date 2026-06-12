using ConMedRfid.Core.Catalog;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class CatalogValidationTests
{
    [Fact]
    public void NormalizeGtin_AcceptsFourteenDigits()
    {
        Assert.Equal("20845854081720", CatalogValidation.NormalizeGtin("20845854081720"));
    }

    [Fact]
    public void NormalizeGtin_RejectsInvalidLength()
    {
        Assert.Throws<InvalidOperationException>(() => CatalogValidation.NormalizeGtin("123"));
    }

    [Fact]
    public void NormalizeRfidProgram_UppercasesValue()
    {
        Assert.Equal("CTVS353", CatalogValidation.NormalizeRfidProgram("ctvs353"));
    }

    [Fact]
    public void NormalizeRepresentativeName_TrimsSpaces()
    {
        Assert.Equal(
            "Juan Perez",
            CatalogValidation.NormalizeRepresentativeName("  Juan   Perez  ", "name"));
    }
}
