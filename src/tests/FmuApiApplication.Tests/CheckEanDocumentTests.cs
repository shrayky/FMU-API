using CSharpFunctionalExtensions;
using FmuApiApplication.Documents;
using FmuApiApplication.State;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.Documents;
using FmuApiDomain.Documents.Interfaces;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Проверка признака маркированности по EAN через ТС ПИоТ для запроса Frontol.
/// </summary>
public class CheckEanDocumentTests
{
    private const string EanBase64 = "NDYwNzA1MzQ3MzU0NA==";
    private const string Ean = "4607053473544";
    private const string Inn = "246104058720";

    [Fact]
    public void Декодирует_EAN_из_Base64_без_добивки_до_GTIN14()
    {
        var document = EanDocument();

        Assert.True(document.IsEanCheck());
        Assert.Equal(Ean, document.DecodedEan());
        Assert.Equal(13, document.DecodedEan().Length);
    }

    [Fact]
    public async Task Успешная_проверка_кладёт_ответ_ТС_ПИоТ_в_ean_response()
    {
        var tsPiot = new FakeTsPiotService
        {
            EanResponse = BlockedResponse(true, "Нужен DataMatrix")
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3");

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Code);
        Assert.Equal(Ean, tsPiot.LastEan);
        Assert.Empty(result.Value.Eans);
        Assert.Single(result.Value.EanResponse.Eans);
        Assert.Equal(Ean, result.Value.EanResponse.Eans[0].Gtin);
        Assert.True(result.Value.EanResponse.Eans[0].EanBlocked);
        Assert.Equal("Нужен DataMatrix", result.Value.EanResponse.Eans[0].Message);
        Assert.Empty(result.Value.EsmResponse.Message ?? string.Empty);
    }

    [Fact]
    public async Task EANblocked_false_разрешает_продажу_по_штрихкоду()
    {
        var tsPiot = new FakeTsPiotService
        {
            EanResponse = BlockedResponse(false, null)
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3");

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Eans);
        Assert.False(result.Value.EanResponse.Eans[0].EanBlocked);
    }

    [Fact]
    public async Task Выключенная_настройка_не_ходит_в_ТС_ПИоТ()
    {
        var tsPiot = new FakeTsPiotService();
        var service = CreateService(
            EanDocument(),
            tsPiot,
            moduleVersion: "1.7.0.3",
            checkEnabled: false);

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, tsPiot.CheckEanCalls);
        Assert.Empty(result.Value.Eans);
        Assert.False(result.Value.EanResponse.Eans[0].EanBlocked);
        Assert.Equal(Ean, result.Value.EanResponse.Eans[0].Gtin);
    }

    [Fact]
    public async Task Версия_ниже_порога_разрешает_продажу_по_штрихкоду()
    {
        var tsPiot = new FakeTsPiotService();
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.2");

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, tsPiot.CheckEanCalls);
        Assert.Empty(result.Value.Eans);
        Assert.False(result.Value.EanResponse.Eans[0].EanBlocked);
        Assert.Equal(Ean, result.Value.EanResponse.Eans[0].Gtin);
    }

    [Fact]
    public async Task Протокол_v1_разрешает_продажу_по_штрихкоду()
    {
        var tsPiot = new FakeTsPiotService();
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3", protocolVersion: 1);

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, tsPiot.CheckEanCalls);
        Assert.False(result.Value.EanResponse.Eans[0].EanBlocked);
        Assert.Equal(Ean, result.Value.EanResponse.Eans[0].Gtin);
    }

    [Fact]
    public async Task Неизвестная_версия_всё_равно_вызывает_проверку_EAN()
    {
        var tsPiot = new FakeTsPiotService
        {
            EanResponse = BlockedResponse(false, null)
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "-");

        var result = await service.ActionAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, tsPiot.CheckEanCalls);
    }

    [Fact]
    public async Task Ошибка_ТС_ПИоТ_возвращается_кассе()
    {
        var tsPiot = new FakeTsPiotService
        {
            Failure = "Локальный модуль недоступен"
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3");

        var result = await service.ActionAsync();

        Assert.True(result.IsFailure);
        Assert.Contains("Локальный модуль недоступен", result.Error);
        Assert.Equal(1, tsPiot.CheckEanCalls);
    }

    [Fact]
    public async Task Адрес_ТС_ПИоТ_берётся_из_esm_позиции()
    {
        var tsPiot = new FakeTsPiotService
        {
            EanResponse = BlockedResponse(false, null)
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3");

        await service.ActionAsync();

        Assert.Equal("https://10.11.8.107", tsPiot.LastConnection?.Host);
        Assert.Equal("51401", tsPiot.LastConnection?.Port);
    }

    [Fact]
    public async Task JSON_ответа_совпадает_с_форматом_FMU()
    {
        var tsPiot = new FakeTsPiotService
        {
            EanResponse = BlockedResponse(false, null)
        };
        var service = CreateService(EanDocument(), tsPiot, moduleVersion: "1.7.0.3");

        var result = await service.ActionAsync();
        var json = JsonSerializer.Serialize(result.Value, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(0, root.GetProperty("eans").GetArrayLength());
        Assert.Equal(0, root.GetProperty("organisations").GetArrayLength());
        var ean = root.GetProperty("ean_response").GetProperty("eans")[0];
        Assert.False(ean.GetProperty("EANblocked").GetBoolean());
        Assert.Equal(Ean, ean.GetProperty("gtin").GetString());
        Assert.False(ean.TryGetProperty("message", out _));
    }

    [Fact]
    public void Настройка_проверки_EAN_включена_по_умолчанию()
    {
        Assert.True(new SaleControlConfig().CheckMarkingRequiredByEan);

        var loaded = JsonSerializer.Deserialize<SaleControlConfig>("{}");

        Assert.NotNull(loaded);
        Assert.True(loaded!.CheckMarkingRequiredByEan);
    }

    private static IFrontolDocumentService CreateService(
        RequestDocument document,
        FakeTsPiotService tsPiot,
        string moduleVersion,
        bool checkEnabled = true,
        int protocolVersion = 3)
    {
        var parameters = new Parameters
        {
            ServerConfig = new ServerConfig { TsPiotEnabled = true },
            SaleControlConfig = new SaleControlConfig { CheckMarkingRequiredByEan = checkEnabled },
            OrganisationConfig = new OrganizationConfiguration
            {
                PrintGroups =
                [
                    new PrintGroupData
                    {
                        Id = 1,
                        INN = Inn,
                        TsPiot = new TsPiotConnectionSettings
                        {
                            Host = "https://10.11.8.107",
                            Port = "51401"
                        }
                    }
                ]
            }
        };

        var state = new ApplicationState();
        state.TsPiotApiVersion("https://10.11.8.107:51401", protocolVersion, moduleVersion);
        state.TsPiotApiVersion("10.11.8.107:51401", protocolVersion, moduleVersion);

        var services = new ServiceCollection();
        services.AddSingleton<IParametersService>(new FakeParameters(parameters));
        services.AddSingleton<FmuApiDomain.State.Interfaces.IApplicationState>(state);
        services.AddSingleton<ITsPiotService>(tsPiot);
        services.AddSingleton<ILogger<CheckEanDocument>>(Microsoft.Extensions.Logging.Abstractions.NullLogger<CheckEanDocument>.Instance);

        return CheckEanDocument.Create(document, services.BuildServiceProvider());
    }

    private static RequestDocument EanDocument()
        => new()
        {
            Action = "check",
            Type = "receipt",
            Positions =
            [
                new Position
                {
                    Ean = EanBase64,
                    Organisation = new Organization { Inn = Inn, Kpp = "" },
                    TsPiot = new TsPiotConnectionSettings
                    {
                        Host = "10.11.8.107",
                        Port = "51401"
                    }
                }
            ]
        };

    private static TsPiotEanCheckResponse BlockedResponse(bool blocked, string? message)
        => new()
        {
            Eans =
            [
                new TsPiotEanItem
                {
                    Gtin = Ean,
                    EanBlocked = blocked,
                    Message = message
                }
            ]
        };

    private sealed class FakeParameters(Parameters parameters) : IParametersService
    {
        public Parameters Current() => parameters;
        public Task<Parameters> CurrentAsync() => Task.FromResult(parameters);
        public Task UpdateAsync(Parameters value) => Task.CompletedTask;
        public Task<Result> ApplyFromCentral(FmuApiDomain.CentralServiceExchange.Models.FmuApiSetting value) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeTsPiotService : ITsPiotService
    {
        public int CheckEanCalls { get; private set; }
        public string? LastEan { get; private set; }
        public TsPiotConnectionSettings? LastConnection { get; private set; }
        public TsPiotEanCheckResponse EanResponse { get; set; } = new();
        public string? Failure { get; set; }

        public Task<Result<CheckMarksDataTrueApi>> Check(string mark, TsPiotConnectionSettings connectionSettings)
            => Task.FromResult(Result.Failure<CheckMarksDataTrueApi>("Проверка марки в этом тесте не ожидается"));

        public Task<Result<TsPiotEanCheckResponse>> CheckEan(string ean, TsPiotConnectionSettings connectionSettings)
        {
            CheckEanCalls++;
            LastEan = ean;
            LastConnection = connectionSettings;

            if (Failure != null)
                return Task.FromResult(Result.Failure<TsPiotEanCheckResponse>(Failure));

            return Task.FromResult(Result.Success(EanResponse));
        }
    }
}
