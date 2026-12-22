using System.Globalization;
using System.Text;

namespace KSeF.Backend.Infrastructure;

public static class FieldFormats
{
    public static bool IsNip(string? value) =>
        value is { Length: 10 } && value.All(char.IsAsciiDigit);

    public static bool IsIsoDate(string? value) => TryParseIsoDate(value, out _);

    public static bool TryParseIsoDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);

    public static string RemoveWhitespace(string? value) =>
        string.Concat((value ?? string.Empty).Where(character => !char.IsWhiteSpace(character)));

    public static bool IsKSeFText(string? value) =>
        value is null || value.EnumerateRunes().All(IsAllowedInKSeF);

    private static bool IsAllowedInKSeF(Rune rune) => rune.Value switch
    {
        '\t' or '\n' or '\r' or 0x85 => true,
        < 0x20 or (>= 0x7F and <= 0x9F) or (>= 0xFDD0 and <= 0xFDEF) => false,
        _ => (rune.Value & 0xFFFE) != 0xFFFE
    };
}
