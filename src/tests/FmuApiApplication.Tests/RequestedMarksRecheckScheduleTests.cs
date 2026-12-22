using FmuApiApplication.Mark;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Расписание суточной повторной проверки марок и повтор после отказа ТС ПИоТ.
/// </summary>
public class RequestedMarksRecheckScheduleTests
{
    private static readonly TimeOnly Ten = new(10, 0);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(10);

    [Fact]
    public void До_заданного_времени_прогон_не_начинается()
    {
        var now = new DateTime(2026, 12, 22, 9, 59, 0);

        Assert.False(RequestedMarksRecheckSchedule.ShouldStart(now, Ten, null, null, Retry));
    }

    [Fact]
    public void После_заданного_времени_прогон_начинается()
    {
        var now = new DateTime(2026, 12, 22, 10, 0, 0);

        Assert.True(RequestedMarksRecheckSchedule.ShouldStart(now, Ten, null, null, Retry));
    }

    [Fact]
    public void После_успешного_прогона_повтор_в_те_же_сутки_не_запускается()
    {
        var now = new DateTime(2026, 12, 22, 15, 0, 0);

        Assert.False(RequestedMarksRecheckSchedule.ShouldStart(
            now,
            Ten,
            DateOnly.FromDateTime(now),
            null,
            Retry));
    }

    [Fact]
    public void После_отказа_повтор_раньше_чем_через_10_минут_не_запускается()
    {
        var now = new DateTime(2026, 12, 22, 10, 5, 0);
        var failedAt = now.AddMinutes(-5);

        Assert.False(RequestedMarksRecheckSchedule.ShouldStart(now, Ten, null, failedAt, Retry));
    }

    [Fact]
    public void После_отказа_через_10_минут_прогон_повторяется()
    {
        var now = new DateTime(2026, 12, 22, 10, 15, 0);
        var failedAt = now.AddMinutes(-10);

        Assert.True(RequestedMarksRecheckSchedule.ShouldStart(now, Ten, null, failedAt, Retry));
    }
}
