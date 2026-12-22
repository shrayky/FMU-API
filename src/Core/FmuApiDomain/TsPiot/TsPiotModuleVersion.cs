namespace FmuApiDomain.TsPiot;

/// <summary>
/// Сравнение версии модуля ТС ПИоТ с порогами init ЛМ и проверки EAN.
/// </summary>
public static class TsPiotModuleVersion
{
    public const string MinLmInitVersion = "1.6.4.3";
    public const string MinEanCheckVersion = "1.7.0.3";

    public static bool SupportsLmInit(string? version)
        => IsAtLeast(version, MinLmInitVersion);

    public static bool SupportsEanCheck(string? version)
        => IsAtLeast(version, MinEanCheckVersion);

    public static bool IsAtLeast(string? version, string minimum)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Trim() == "-")
            return false;

        var left = ParseParts(version);
        var right = ParseParts(minimum);
        var length = Math.Max(left.Length, right.Length);

        for (var i = 0; i < length; i++)
        {
            var a = i < left.Length ? left[i] : 0;
            var b = i < right.Length ? right[i] : 0;

            if (a > b)
                return true;

            if (a < b)
                return false;
        }

        return true;
    }

    private static int[] ParseParts(string version)
    {
        var raw = version.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (raw.Length == 0)
            return [];

        var parts = new int[raw.Length];
        for (var i = 0; i < raw.Length; i++)
        {
            if (!int.TryParse(raw[i], out parts[i]))
                return [];
        }

        return parts;
    }
}
