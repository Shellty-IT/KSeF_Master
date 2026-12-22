using FluentAssertions;
using KSeF.Backend.Infrastructure.KSeF;
using Xunit;

namespace KSeF_Backend.Tests.Infrastructure;

public class KSeFErrorParserTests
{
    [Theory]
    [InlineData(
        """{"title":"Forbidden","status":403,"detail":"Brak wymaganych uprawnień."}""",
        "Brak wymaganych uprawnień.")]
    [InlineData(
        """{"status":{"code":429,"description":"Too Many Requests","details":["Spróbuj ponownie po 30 sekundach."]}}""",
        "Too Many Requests — Spróbuj ponownie po 30 sekundach.")]
    [InlineData(
        """{"status":400,"detail":"Żądanie jest nieprawidłowe.","errors":[{"code":21405,"description":"Błąd walidacji.","details":["Zły zakres dat."]}]}""",
        "Błąd walidacji. — Zły zakres dat.")]
    [InlineData(
        """{"exception":{"exceptionDetailList":[{"exceptionCode":21405,"exceptionDescription":"Błąd walidacji.","details":["Zły zakres dat."]}]}}""",
        "Błąd walidacji. — Zły zakres dat.")]
    public void Parse_returns_the_reason_given_by_ksef(string body, string expected)
    {
        KSeFErrorParser.Parse(body).Should().Be(expected);
    }
}
