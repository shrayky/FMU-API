using FmuApiApplication.LocalModule;
using FmuApiApplication.State;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.TsPiot.Models;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Доступность кнопки инициализации ЛМ.
/// </summary>
public class LocalModuleInitAvailabilityTests
{
    [Fact]
    public void Через_ПИоТ_доступно_при_credential_и_привязке()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.3");
        state.UpdateTsPiotLmBinding(1, "kkt-1", lmConnected: true);

        var org = Org(xApiKey: "key", lmEnabled: false);

        Assert.True(LocalModuleInitAvailability.CanInitialize(state, org));
        Assert.True(LocalModuleInitAvailability.CanInitializeViaTsPiot(state, org));
    }

    [Fact]
    public void Без_credential_кнопка_недоступна()
    {
        var state = new ApplicationState();
        state.TsPiotApiVersion("http://127.0.0.1:5995", 3, "1.6.4.3");
        state.UpdateTsPiotLmBinding(1, "kkt-1", lmConnected: true);

        Assert.False(LocalModuleInitAvailability.CanInitialize(state, Org(xApiKey: "", lmEnabled: true)));
    }

    [Fact]
    public void Прямой_путь_закрыт_токеном_ПИоТ()
    {
        var state = new ApplicationState();
        state.UpdateLocalModuleTsPiotCredential(1, "token", DateTime.UtcNow.AddHours(1), "fn");

        var org = Org(xApiKey: "key", lmEnabled: true);

        Assert.False(LocalModuleInitAvailability.CanInitializeDirect(state, org));
        Assert.False(LocalModuleInitAvailability.CanInitialize(state, org));
    }

    private static PrintGroupData Org(string xApiKey, bool lmEnabled)
    {
        return new PrintGroupData
        {
            Id = 1,
            INN = "2464122182",
            XAPIKEY = xApiKey,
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
}
