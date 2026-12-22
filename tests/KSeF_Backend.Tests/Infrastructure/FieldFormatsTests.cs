using FluentAssertions;
using KSeF.Backend.Infrastructure;
using Xunit;

namespace KSeF_Backend.Tests.Infrastructure;

public class FieldFormatsTests
{
    [Theory]
    [InlineData("5260001228", true)]
    [InlineData("526000122", false)]
    [InlineData("526-000-12-28", false)]
    [InlineData("526000122a", false)]
    [InlineData("٥٢٦٠٠٠١٢٢٨", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Nip_must_have_exactly_ten_ascii_digits(string? value, bool expected) =>
        FieldFormats.IsNip(value).Should().Be(expected);

    [Theory]
    [InlineData("2026-02-28", true)]
    [InlineData("2026-02-30", false)]
    [InlineData("28-02-2026", false)]
    [InlineData("2026-2-8", false)]
    [InlineData(null, false)]
    public void Iso_date_must_be_a_real_date_in_the_expected_format(string? value, bool expected) =>
        FieldFormats.IsIsoDate(value).Should().Be(expected);
}
