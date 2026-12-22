using FmuApiDomain.Statistics.Entities;

namespace FmuApiApplication.Mark;

/// <summary>
/// Собирает уникальные марки из статистики проверок за последние 24 часа.
/// </summary>
public static class RequestedMarksFromStatistics
{
    public static List<RequestedMark> Select(IEnumerable<StatisticEntity> checks, DateTime now)
    {
        var from = now.AddHours(-24);

        return checks
            .Where(check => check.CheckDate >= from && check.CheckDate <= now)
            .Select(ToRequestedMark)
            .Where(mark => mark != null)
            .Select(mark => mark!)
            .GroupBy(mark => mark.SGtin, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(mark => mark.CheckDate).First())
            .ToList();
    }

    private static RequestedMark? ToRequestedMark(StatisticEntity check)
    {
        if (string.IsNullOrWhiteSpace(check.SGtin) || check.CheckRequest == null)
            return null;

        var code = check.CheckRequest.Mark;
        if (string.IsNullOrWhiteSpace(code))
            return null;

        return new RequestedMark(check.SGtin, code, check.CheckRequest.Inn, check.CheckDate);
    }
}
