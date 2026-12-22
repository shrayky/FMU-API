using CSharpFunctionalExtensions;
using FmuApiApplication.Mark;
using FmuApiApplication.Mark.Services;
using FmuApiApplication.State;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.Documents;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.Mark.Models;
using FmuApiDomain.Statistics.Entities;
using FmuApiDomain.Statistics.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Повторная проверка статуса марок, запрошенных кассой за последние 24 часа.
/// </summary>
public class RequestedMarksStatusRecheckServiceTests
{
    private const string Inn = "2464122182";
    private const string Mark = "010460000000000021AAAA";
    private const string Sgtin = "010460000000000021AAAA";

    [Fact]
    public async Task Выключенная_настройка_не_проверяет_марки()
    {
        var fixture = Create(enabled: false, tsPiot: true);

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, fixture.Statistics.ChecksBetweenCalls);
        Assert.Equal(0, fixture.TsPiot.CheckCalls);
        Assert.Equal(0, fixture.Online.Calls);
    }

    [Fact]
    public async Task Выключенное_сохранение_статистики_пропускает_прогон()
    {
        var fixture = Create(enabled: true, tsPiot: true, saveStatistics: false);

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(0, fixture.TsPiot.CheckCalls);
        Assert.Equal(0, fixture.Online.Calls);
    }

    [Fact]
    public async Task При_включённом_тс_пиот_проверка_идёт_через_пиот_организации()
    {
        var fixture = Create(enabled: true, tsPiot: true);
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, fixture.TsPiot.CheckCalls);
        Assert.Equal(Mark, fixture.TsPiot.LastMark);
        Assert.Equal("https://10.11.8.107", fixture.TsPiot.LastConnection?.Host);
        Assert.Equal(0, fixture.Online.Calls);
    }

    [Fact]
    public async Task Без_тс_пиот_проверка_идёт_через_онлайн_канал_организации()
    {
        var fixture = Create(enabled: true, tsPiot: false, xApiKey: "live-key");
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, fixture.Online.Calls);
        Assert.Equal(1, fixture.Online.LastGroup?.Id);
        Assert.Equal(0, fixture.TsPiot.CheckCalls);
    }

    [Fact]
    public async Task Без_тс_пиот_истекший_xapikey_проверяется_uuid_токеном()
    {
        var fixture = Create(enabled: true, tsPiot: false, xApiKey: "old-key", xApiKeyExpired: true);
        fixture.State.UpdateTrueApiToken(Inn, "uuid-token-1", DateTime.Now.AddHours(1));
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, fixture.Online.Calls);
    }

    [Fact]
    public async Task Без_ключа_и_токена_марка_пропускается()
    {
        var fixture = Create(enabled: true, tsPiot: false, xApiKey: "");
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, fixture.Online.Calls);
        Assert.Empty(fixture.Marks.Saved);
    }

    [Fact]
    public async Task Успешный_ответ_сохраняется_в_базу_марок()
    {
        var fixture = Create(enabled: true, tsPiot: true);
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(fixture.Marks.Saved);
        Assert.Equal(Sgtin, fixture.Marks.Saved[0].SGtin);
    }

    [Fact]
    public async Task Отказ_тс_пиот_на_первой_марке_возвращает_ошибку()
    {
        var fixture = Create(enabled: true, tsPiot: true);
        fixture.TsPiot.Failure = "смена закрыта";
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-2)));
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-1), "010460000000000021BBBB", "sgtin-b"));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(1, fixture.TsPiot.CheckCalls);
        Assert.Empty(fixture.Marks.Saved);
    }

    [Fact]
    public async Task Марки_старше_24_часов_не_проверяются()
    {
        var fixture = Create(enabled: true, tsPiot: true);
        fixture.Statistics.Checks.Add(Statistic(DateTime.Now.AddHours(-25)));

        var result = await fixture.Service.Recheck(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, fixture.TsPiot.CheckCalls);
    }

    private static Fixture Create(
        bool enabled,
        bool tsPiot,
        bool saveStatistics = true,
        string xApiKey = "live-key",
        bool xApiKeyExpired = false)
    {
        var parameters = new Parameters
        {
            ServerConfig = new ServerConfig { TsPiotEnabled = tsPiot },
            Statistics = new StatisticsSettings { SaveToDb = saveStatistics },
            SaleControlConfig = new SaleControlConfig { RecheckRequestedMarksEnabled = enabled },
            Database = new CouchDbConnection { Enable = true },
            OrganisationConfig = new OrganizationConfiguration
            {
                PrintGroups =
                [
                    new PrintGroupData
                    {
                        Id = 1,
                        INN = Inn,
                        XAPIKEY = xApiKey,
                        XApiKeyExpired = xApiKeyExpired,
                        TsPiot = new TsPiotConnectionSettings
                        {
                            Host = "https://10.11.8.107",
                            Port = "51401"
                        }
                    }
                ]
            }
        };

        var fixture = new Fixture
        {
            Parameters = parameters,
            State = new ApplicationState()
        };

        fixture.Service = new RequestedMarksStatusRecheckService(
            NullLogger<RequestedMarksStatusRecheckService>.Instance,
            new FakeParameters(parameters),
            fixture.State,
            fixture.Statistics,
            fixture.TsPiot,
            fixture.Online,
            fixture.Marks);

        return fixture;
    }

    private static StatisticEntity Statistic(DateTime checkDate, string mark = Mark, string sgtin = Sgtin)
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

    private sealed class Fixture
    {
        public RequestedMarksStatusRecheckService Service { get; set; } = null!;
        public Parameters Parameters { get; set; } = null!;
        public ApplicationState State { get; set; } = null!;
        public FakeStatistics Statistics { get; } = new();
        public FakeTsPiot TsPiot { get; } = new();
        public FakeOnline Online { get; } = new();
        public FakeMarks Marks { get; } = new();
    }

    private sealed class FakeParameters(Parameters parameters) : IParametersService
    {
        public Parameters Current() => parameters;
        public Task<Parameters> CurrentAsync() => Task.FromResult(parameters);
        public Task UpdateAsync(Parameters value) => Task.CompletedTask;
        public Task<Result> ApplyFromCentral(FmuApiDomain.CentralServiceExchange.Models.FmuApiSetting value) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeStatistics : ICheckStatisticRepository
    {
        public List<StatisticEntity> Checks { get; } = [];
        public int ChecksBetweenCalls { get; private set; }

        public Task Add(StatisticEntity entity) => Task.CompletedTask;
        public Task<StatisticEntity?> ById(string id) => Task.FromResult<StatisticEntity?>(null);
        public Task<Dictionary<string, LastMarkCheck>> LastChecks(IReadOnlyList<string> sgtins) =>
            Task.FromResult(new Dictionary<string, LastMarkCheck>());
        public Task<MarkCheckStatistics> CheckStatisticsByDays(DateTime fromDate, DateTime toDate) =>
            Task.FromResult(new MarkCheckStatistics());
        public Task<MarkCheckStatistics> CheckStatisticsByDay(long day) =>
            Task.FromResult(new MarkCheckStatistics());
        public Task<Result> ClearStorageToDay(DateTime day, CancellationToken stoppingToken) =>
            Task.FromResult(Result.Success());
        public Task<Result> ClearAll(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<List<StatisticEntity>> ChecksBetween(DateTime fromDate, DateTime toDate)
        {
            ChecksBetweenCalls++;
            return Task.FromResult(Checks
                .Where(item => item.CheckDate >= fromDate && item.CheckDate <= toDate)
                .ToList());
        }
    }

    private sealed class FakeTsPiot : ITsPiotService
    {
        public int CheckCalls { get; private set; }
        public string? LastMark { get; private set; }
        public TsPiotConnectionSettings? LastConnection { get; private set; }
        public string? Failure { get; set; }

        public Task<Result<CheckMarksDataTrueApi>> Check(string mark, TsPiotConnectionSettings connectionSettings)
        {
            CheckCalls++;
            LastMark = mark;
            LastConnection = connectionSettings;

            if (Failure != null)
                return Task.FromResult(Result.Failure<CheckMarksDataTrueApi>(Failure));

            return Task.FromResult(Result.Success(Answer()));
        }

        public Task<Result<TsPiotEanCheckResponse>> CheckEan(string ean, TsPiotConnectionSettings connectionSettings) =>
            Task.FromResult(Result.Failure<TsPiotEanCheckResponse>("EAN в этом тесте не ожидается"));
    }

    private sealed class FakeOnline : IOnLineMarkCheckService
    {
        public int Calls { get; private set; }
        public PrintGroupData? LastGroup { get; private set; }

        public Task<Result<CheckMarksDataTrueApi>> RequestMarkState(CheckMarksRequestData marks, int organizationCode) =>
            RequestMarkState(marks, new PrintGroupData { Id = organizationCode });

        public Task<Result<CheckMarksDataTrueApi>> RequestMarkState(CheckMarksRequestData marks, PrintGroupData group)
        {
            Calls++;
            LastGroup = group;
            return Task.FromResult(Result.Success(Answer()));
        }

        public Task<Result<CheckMarksDataTrueApi>> RequestMarkState(CheckMarksRequestData marks) =>
            RequestMarkState(marks, 0);
    }

    private sealed class FakeMarks : IMarkStateManager
    {
        public List<(string SGtin, CheckMarksDataTrueApi Data)> Saved { get; } = [];

        public Task<MarkEntity> Information(string sGtin) => Task.FromResult(new MarkEntity());
        public Task<List<MarkEntity>> InformationBulk(List<string> sGtins) => Task.FromResult(new List<MarkEntity>());

        public Task<Result> Save(string sGtin, CheckMarksDataTrueApi trueMarkData)
        {
            Saved.Add((sGtin, trueMarkData));
            return Task.FromResult(Result.Success());
        }

        public Task<Result> UpdateMarkState(string sgtin, string newState) => Task.FromResult(Result.Success());
        public Task<MarkEntity> ChangeState(string sGtin, string newState, SaleData saleData, int atolItemType = 0) =>
            Task.FromResult(new MarkEntity());
        public Task<DateTime?> ExpireDateFromGisMtStock(string sGtin) => Task.FromResult<DateTime?>(null);
        public Task<int> KegVolume(string sGtin) => Task.FromResult(0);
        public Task<MarkLocalStatus> LocalStatus(string markCode) => Task.FromResult(new MarkLocalStatus());
        public Task<Result> ReturnToSale(string inn, string markCode) => Task.FromResult(Result.Success());
    }

    private static CheckMarksDataTrueApi Answer()
        => new()
        {
            Code = 0,
            ReqId = "req-1",
            Codes = [new CodeDataTrueApi { Cis = Mark, Found = true }]
        };
}
