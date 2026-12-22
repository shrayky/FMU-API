namespace FmuApiApplication.Mark;

/// <summary>
/// Решает, пора ли запускать суточную повторную проверку марок.
/// </summary>
public static class RequestedMarksRecheckSchedule
{
    public static bool ShouldStart(
        DateTime now,
        TimeOnly scheduledTime,
        DateOnly? lastSuccessDate,
        DateTime? lastFailureAt,
        TimeSpan retryInterval)
    {
        if (TimeOnly.FromDateTime(now) < scheduledTime)
            return false;

        if (lastSuccessDate == DateOnly.FromDateTime(now))
            return false;

        if (lastFailureAt is { } failedAt && now - failedAt < retryInterval)
            return false;

        return true;
    }
}
