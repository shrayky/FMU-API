using FmuApiApplication.Mark;
using FmuApiDomain.Documents;
using FmuApiDomain.Statistics.Entities;
using System.Text;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Отбор уникальных марок из статистики проверок за последние 24 часа.
/// </summary>
public class RequestedMarksFromStatisticsTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0);
    private const string Inn = "2464122182";
    private const string MarkA = "010460000000000021AAAA";
    private const string MarkB = "010460000000000021BBBB";

    [Fact]
    public void За_24_часа_остаются_уникальные_марки_с_последней_записью()
    {
        var checks = new[]
        {
            Check("sgtin-a", MarkA, Now.AddHours(-5)),
            Check("sgtin-a", MarkA, Now.AddHours(-1)),
            Check("sgtin-b", MarkB, Now.AddHours(-2))
        };

        var selected = RequestedMarksFromStatistics.Select(checks, Now);

        Assert.Equal(2, selected.Count);
        Assert.Equal(Now.AddHours(-1), selected.Single(item => item.SGtin == "sgtin-a").CheckDate);
        Assert.Equal(MarkA, selected.Single(item => item.SGtin == "sgtin-a").Code);
        Assert.Equal(Inn, selected.Single(item => item.SGtin == "sgtin-a").Inn);
        Assert.Contains(selected, item => item.SGtin == "sgtin-b");
    }

    [Fact]
    public void Записи_старше_24_часов_не_попадают_в_отбор()
    {
        var checks = new[]
        {
            Check("sgtin-old", MarkA, Now.AddHours(-25)),
            Check("sgtin-new", MarkB, Now.AddHours(-23))
        };

        var selected = RequestedMarksFromStatistics.Select(checks, Now);

        Assert.Single(selected);
        Assert.Equal("sgtin-new", selected[0].SGtin);
    }

    [Fact]
    public void Запись_без_кода_марки_пропускается()
    {
        var checks = new[]
        {
            new StatisticEntity
            {
                SGtin = "sgtin-empty",
                CheckDate = Now.AddHours(-1)
            }
        };

        var selected = RequestedMarksFromStatistics.Select(checks, Now);

        Assert.Empty(selected);
    }

    private static StatisticEntity Check(string sgtin, string mark, DateTime checkDate)
        => new()
        {
            SGtin = sgtin,
            CheckDate = checkDate,
            CheckRequest = new RequestDocument
            {
                Positions =
                [
                    new Position
                    {
                        Marking_codes = [Convert.ToBase64String(Encoding.UTF8.GetBytes(mark))],
                        Organisation = new Organization { Inn = Inn }
                    }
                ]
            }
        };
}
