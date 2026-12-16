using CSharpFunctionalExtensions;
using FmuApiApplication.LocalModule;
using FmuApiApplication.State;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.LocalModule.Models;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using FmuApiDomain.TrueApi.MarkData.Check;
using LocalModuleIntegration.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Маршрутизация инициализации ЛМ: через ТС ПИоТ или напрямую.
/// </summary>
public class LocalModuleInitServiceTests
{
    [Fact]
    public async Task Без_credential_отказ()
    {
        var state = new ApplicationState();
        var tsPiot = new FakeTsPiotLmInitClient();
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "", expired: false), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsFailure);
        Assert.Contains("x-api-key", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, tsPiot.InitializeCalls);
        Assert.Equal(0, local.InitializeCalls);
    }

    [Fact]
    public async Task Через_ПИоТ_при_версии_и_подключении()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.3");
        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: true);

        var tsPiot = new FakeTsPiotLmInitClient
        {
            Settings = new TsPiotLmConnectionSettings("127.0.0.1", 50063, "admin", "admin")
        };
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "key-1"), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, tsPiot.InitializeCalls);
        Assert.Equal("0123456789", tsPiot.LastInstanceId);
        Assert.Equal(0, local.InitializeCalls);
    }

    [Fact]
    public async Task Через_ПИоТ_не_блокируется_токеном_ПИоТ()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.3");
        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: true);
        state.UpdateLocalModuleTsPiotCredential(1, "piot-token", DateTime.UtcNow.AddHours(1), "fn");

        var tsPiot = new FakeTsPiotLmInitClient
        {
            Settings = new TsPiotLmConnectionSettings("127.0.0.1", 50063, "admin", "admin")
        };
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "key-1"), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, tsPiot.InitializeCalls);
        Assert.Equal(0, local.InitializeCalls);
    }

    [Fact]
    public async Task Старая_версия_идёт_в_прямой_ЛМ()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.2");
        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: true);

        var tsPiot = new FakeTsPiotLmInitClient
        {
            Settings = new TsPiotLmConnectionSettings("127.0.0.1", 50063, "admin", "admin")
        };
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "key-1", lmEnabled: true), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, tsPiot.InitializeCalls);
        Assert.Equal(1, local.InitializeCalls);
        Assert.Equal("key-1", local.LastToken);
    }

    [Fact]
    public async Task Без_подключения_ЛМ_к_ПИоТ_идёт_прямой_ЛМ()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.3");
        state.UpdateTsPiotLmBinding(1, "0123456789", lmConnected: false);

        var tsPiot = new FakeTsPiotLmInitClient();
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "key-1", lmEnabled: true), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, tsPiot.InitializeCalls);
        Assert.Equal(1, local.InitializeCalls);
    }

    [Fact]
    public async Task Прямой_ЛМ_блокируется_если_инициализирован_ПИоТ()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.2");
        state.UpdateLocalModuleTsPiotCredential(1, "piot-token", DateTime.UtcNow.AddHours(1), "fn");

        var tsPiot = new FakeTsPiotLmInitClient();
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "key-1", lmEnabled: true), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsFailure);
        Assert.Contains("ТС ПИоТ", result.Error, StringComparison.Ordinal);
        Assert.Equal(0, local.InitializeCalls);
    }

    [Fact]
    public async Task Истёкший_xapikey_заменяется_uuid_токеном()
    {
        var state = new ApplicationState();
        state.UpdateTrueApiToken("2464122182", "uuid-token-1", DateTime.Now.AddHours(1));

        var tsPiot = new FakeTsPiotLmInitClient();
        var local = new FakeLocalModuleService();
        var service = Create(Org(xApiKey: "old", expired: true, lmEnabled: true), state, tsPiot, local);

        var result = await service.Initialize(1);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, local.InitializeCalls);
        Assert.Equal("uuid-token-1", local.LastToken);
    }

    private static LocalModuleInitService Create(
        PrintGroupData org,
        ApplicationState state,
        ITsPiotLmInitClient tsPiot,
        ILocalModuleService local)
    {
        var parameters = new Parameters
        {
            OrganisationConfig = new OrganizationConfiguration
            {
                PrintGroups = [org]
            }
        };

        return new LocalModuleInitService(
            NullLogger<LocalModuleInitService>.Instance,
            new FakeParameters(parameters),
            state,
            local,
            tsPiot);
    }

    private static PrintGroupData Org(
        string xApiKey,
        bool expired = false,
        bool lmEnabled = false)
    {
        return new PrintGroupData
        {
            Id = 1,
            INN = "2464122182",
            Name = "Тест",
            XAPIKEY = xApiKey,
            XApiKeyExpired = expired,
            LocalModuleConnection = new LocalModuleConnection
            {
                Enable = lmEnabled,
                ConnectionAddress = "http://localhost:5995",
                UserName = "admin",
                Password = "admin"
            },
            TsPiot = new TsPiotConnectionSettings
            {
                Host = "http://127.0.0.1",
                Port = "5995",
                InformationPort = 51077
            }
        };
    }

    private sealed class FakeTsPiotLmInitClient : ITsPiotLmInitClient
    {
        public TsPiotLmConnectionSettings? Settings { get; set; }
        public int InitializeCalls { get; private set; }
        public string? LastInstanceId { get; private set; }

        public Task<Result<TsPiotLmConnectionSettings>> LmSettings(
            TsPiotConnectionSettings connection,
            string instanceId)
        {
            if (Settings == null)
                return Task.FromResult(Result.Failure<TsPiotLmConnectionSettings>("нет настроек"));

            return Task.FromResult(Result.Success(Settings));
        }

        public Task<Result> InitializeLm(
            TsPiotConnectionSettings connection,
            string instanceId,
            TsPiotLmConnectionSettings settings)
        {
            InitializeCalls++;
            LastInstanceId = instanceId;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeLocalModuleService : ILocalModuleService
    {
        public int InitializeCalls { get; private set; }
        public string? LastToken { get; private set; }

        public Task<bool> InitializeAsync(LocalModuleConnection connection, string xApiKey)
        {
            InitializeCalls++;
            LastToken = xApiKey;
            return Task.FromResult(true);
        }

        public Task<LocalModuleState> StateAsync(LocalModuleConnection connection)
            => Task.FromResult(new LocalModuleState { StatusRaw = "ready" });

        public Task<CheckMarksDataTrueApi> OutCheckAsync(
            LocalModuleConnection connection,
            string cis,
            string xapiKey,
            int? pg = null,
            LocalModuleCheckAuthorization? authorization = null)
            => Task.FromResult(new CheckMarksDataTrueApi());
    }
}
