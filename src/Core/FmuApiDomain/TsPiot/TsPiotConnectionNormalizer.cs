using FmuApiDomain.TsPiot.Models;

namespace FmuApiDomain.TsPiot;

/// <summary>
/// Приводит адрес ТС ПИоТ к HTTPS и собирает ключи поиска состояния модуля.
/// </summary>
public static class TsPiotConnectionNormalizer
{
    public static TsPiotConnectionSettings Normalize(TsPiotConnectionSettings source)
    {
        var copy = new TsPiotConnectionSettings
        {
            Host = source.Host,
            Port = source.Port,
            InformationPort = source.InformationPort,
            InformationEndpoint = source.InformationEndpoint
        };

        if (copy.Host.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            copy.Host = "https://" + copy.Host["http://".Length..];

        if (!copy.Host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            copy.Host = $"https://{copy.Host}";

        return copy;
    }

    public static IEnumerable<string> LookupKeys(TsPiotConnectionSettings connection)
    {
        var host = connection.Host.Trim();
        var port = connection.Port.Trim();
        var withoutScheme = host;

        if (withoutScheme.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            withoutScheme = withoutScheme["https://".Length..];
        else if (withoutScheme.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            withoutScheme = withoutScheme["http://".Length..];

        yield return $"{host}:{port}";
        yield return $"https://{withoutScheme}:{port}";
        yield return $"{withoutScheme}:{port}";
        yield return $"http://{withoutScheme}:{port}";
    }
}
