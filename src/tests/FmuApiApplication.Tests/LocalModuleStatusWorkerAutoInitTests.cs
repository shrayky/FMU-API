using CSharpFunctionalExtensions;
using FmuApiApplication.State;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Interfaces;
using FmuApiDomain.LocalModule.Models;
using FmuApiDomain.TrueApi.MarkData.Check;
using LocalModuleIntegration.Interfaces;
using LocalModuleIntegration.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Автоинициализация при sync_error идёт через ILocalModuleInitService.
/// </summary>
public class LocalModuleStatusWorkerAutoInitTests
{
    [Fact]
    public async Task SyncError_вызывает_LocalModuleInitService()
    {
        var init = new FakeLocalModuleInitService();
        var worker = Worker(init, tsPiotEnabled: false);

        await worker.TryAutoInitializeOnSyncError(
            Org(),
            LocalModuleStatus.SyncError,
            Config(autoInit: true, tsPiotEnabled: false));

        Assert.Equal(1, init.InitializeCalls);
        Assert.Equal(1, init.LastOrganizationId);
    }

    [Fact]
    public async Task Выключенный_флаг_не_вызывает_init()
    {
        var init = new FakeLocalModuleInitService();
        var worker = Worker(init, tsPiotEnabled: false);

        await worker.TryAutoInitializeOnSyncError(
            Org(),
            LocalModuleStatus.SyncError,
            Config(autoInit: false, tsPiotEnabled: false));

        Assert.Equal(0, init.InitializeCalls);
    }

    [Fact]
    public async Task Не_sync_error_не_вызывает_init()
    {
        var init = new FakeLocalModuleInitService();
        var worker = Worker(init, tsPiotEnabled: false);

        await worker.TryAutoInitializeOnSyncError(
            Org(),
            LocalModuleStatus.Ready,
            Config(autoInit: true, tsPiotEnabled: false));

        Assert.Equal(0, init.InitializeCalls);
    }

    [Fact]
    public async Task С_токеном_ПИоТ_всё_равно_вызывает_сервис()
    {
        var state = new ApplicationState();
        state.UpdateLocalModuleTsPiotCredential(1, "piot-token", DateTime.UtcNow.AddHours(1), "fn");

        var init = new FakeLocalModuleInitService();
        var worker = Worker(init, tsPiotEnabled: false, state);

        await worker.TryAutoInitializeOnSyncError(
            Org(),
            LocalModuleStatus.SyncError,
            Config(autoInit: true, tsPiotEnabled: false));

        Assert.Equal(1, init.InitializeCalls);
    }

    private static LocalModuleStatusWorker Worker(
        FakeLocalModuleInitService init,
        bool tsPiotEnabled,
        ApplicationState? state = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILocalModuleInitService>(init);
        var provider = services.BuildServiceProvider();

        return new LocalModuleStatusWorker(
            NullLogger<LocalModuleStatusWorker>.Instance,
            new FakeLocalModuleService(),
            new FakeParameters(Config(autoInit: true, tsPiotEnabled: tsPiotEnabled)),
            state ?? new ApplicationState(),
            provider.GetRequiredService<IServiceScopeFactory>());
    }

    private static Parameters Config(bool autoInit, bool tsPiotEnabled)
    {
        var parameters = new Parameters();
        parameters.ServerConfig.LocalModuleGeneral.AutoInitializeOnSyncError = autoInit;
        parameters.ServerConfig.TsPiotEnabled = tsPiotEnabled;
        return parameters;
    }

    private static PrintGroupData Org()
    {
        return new PrintGroupData
        {
            Id = 1,
            INN = "2464122182",
            XAPIKEY = "key",
            LocalModuleConnection = new LocalModuleConnection
            {
                Enable = true,
                ConnectionAddress = "http://localhost:5995",
                UserName = "admin",
                Password = "admin"
            }
        };
    }

    private sealed class FakeLocalModuleInitService : ILocalModuleInitService
    {
        public int InitializeCalls { get; private set; }
        public int LastOrganizationId { get; private set; }

        public Task<Result> Initialize(int organizationId)
        {
            InitializeCalls++;
            LastOrganizationId = organizationId;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeLocalModuleService : ILocalModuleService
    {
        public Task<bool> InitializeAsync(LocalModuleConnection connection, string xApiKey)
            => Task.FromResult(true);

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
