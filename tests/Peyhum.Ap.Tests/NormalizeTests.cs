using Peyhum.Ap.Core;

namespace Peyhum.Ap.Tests;

public class NormalizeTests
{
    [Theory]
    [InlineData("INV-00123", "INV123")]
    [InlineData("inv 123", "INV123")]
    [InlineData("BW-000871", "BW871")]
    [InlineData("2026/100", "2026100")]
    [InlineData("0", "0")]
    public void References_compare_without_punctuation_case_or_leading_zeros(string input, string expected)
    {
        Assert.Equal(expected, Normalize.Reference(input));
    }

    [Theory]
    [InlineData("Maple Leaf Foods Inc.", "maple leaf foods")]
    [InlineData("Distributions Mont-Royal Ltée", "distributions mont royal")]
    [InlineData("The Linen Co., Ltd", "linen")]
    public void Company_names_compare_without_suffixes_accents_or_punctuation(string input, string expected)
    {
        Assert.Equal(expected, Normalize.CompanyName(input));
    }

    [Fact]
    public void Tax_numbers_compare_without_spaces()
    {
        Assert.Equal("123456789RT0001", Normalize.TaxNumber("12345 6789 rt 0001"));
    }
}
