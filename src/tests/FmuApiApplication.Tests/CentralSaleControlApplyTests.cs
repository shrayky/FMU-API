using FmuApiDomain.CentralServiceExchange;
using FmuApiDomain.CentralServiceExchange.Models;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Options;
using Shared.Json;
using System.Text.Json;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Синхронизация проверки обязательности маркировки по EAN из пакета fmu-api-central.
/// </summary>
public class CentralSaleControlApplyTests
{
    [Fact]
    public void Пакет_с_true_включает_проверку_EAN()
    {
        var settings = Local(false);
        var packet = Deserialize("""{ "SalesControl": { "checkMarkingRequiredByEan": true } }""");

        CentralSaleControlApply.ApplyCheckMarkingRequiredByEan(settings, packet);

        Assert.True(settings.SaleControlConfig.CheckMarkingRequiredByEan);
    }

    [Fact]
    public void Пакет_с_false_выключает_проверку_EAN()
    {
        var settings = Local(true);
        var packet = Deserialize("""{ "SalesControl": { "checkMarkingRequiredByEan": false } }""");

        CentralSaleControlApply.ApplyCheckMarkingRequiredByEan(settings, packet);

        Assert.False(settings.SaleControlConfig.CheckMarkingRequiredByEan);
    }

    [Fact]
    public void Пакет_без_поля_не_меняет_локальную_проверку_EAN()
    {
        var settings = Local(false);
        var packet = Deserialize("""{ "SalesControl": { "useBeerTaps": true } }""");

        Assert.Null(packet.SaleControl.CheckMarkingRequiredByEan);

        CentralSaleControlApply.ApplyCheckMarkingRequiredByEan(settings, packet);

        Assert.False(settings.SaleControlConfig.CheckMarkingRequiredByEan);
    }

    [Fact]
    public void Пакет_без_блока_SalesControl_не_меняет_локальную_проверку_EAN()
    {
        var settings = Local(false);
        var packet = Deserialize("""{ "hostsToPing": [] }""");

        Assert.Null(packet.SaleControl.CheckMarkingRequiredByEan);

        CentralSaleControlApply.ApplyCheckMarkingRequiredByEan(settings, packet);

        Assert.False(settings.SaleControlConfig.CheckMarkingRequiredByEan);
    }

    [Fact]
    public void Пакет_включает_повторную_проверку_и_ставит_время()
    {
        var settings = LocalRecheck(false, new TimeOnly(10, 0));
        var packet = Deserialize("""{ "SalesControl": { "recheckRequestedMarksEnabled": true, "recheckRequestedMarksTime": "11:30:00" } }""");

        CentralSaleControlApply.ApplyRecheckRequestedMarks(settings, packet);

        Assert.True(settings.SaleControlConfig.RecheckRequestedMarksEnabled);
        Assert.Equal(new TimeOnly(11, 30), settings.SaleControlConfig.RecheckRequestedMarksTime);
    }

    [Fact]
    public void Пакет_выключает_повторную_проверку()
    {
        var settings = LocalRecheck(true, new TimeOnly(10, 0));
        var packet = Deserialize("""{ "SalesControl": { "recheckRequestedMarksEnabled": false } }""");

        CentralSaleControlApply.ApplyRecheckRequestedMarks(settings, packet);

        Assert.False(settings.SaleControlConfig.RecheckRequestedMarksEnabled);
        Assert.Equal(new TimeOnly(10, 0), settings.SaleControlConfig.RecheckRequestedMarksTime);
    }

    [Fact]
    public void Пакет_без_полей_повторной_проверки_не_меняет_локальные_значения()
    {
        var settings = LocalRecheck(true, new TimeOnly(9, 15));
        var packet = Deserialize("""{ "SalesControl": { "useBeerTaps": true } }""");

        Assert.Null(packet.SaleControl.RecheckRequestedMarksEnabled);
        Assert.Null(packet.SaleControl.RecheckRequestedMarksTime);

        CentralSaleControlApply.ApplyRecheckRequestedMarks(settings, packet);

        Assert.True(settings.SaleControlConfig.RecheckRequestedMarksEnabled);
        Assert.Equal(new TimeOnly(9, 15), settings.SaleControlConfig.RecheckRequestedMarksTime);
    }

    private static Parameters Local(bool checkMarkingRequiredByEan)
        => new()
        {
            SaleControlConfig = new SaleControlConfig { CheckMarkingRequiredByEan = checkMarkingRequiredByEan }
        };

    private static Parameters LocalRecheck(bool enabled, TimeOnly time)
        => new()
        {
            SaleControlConfig = new SaleControlConfig
            {
                RecheckRequestedMarksEnabled = enabled,
                RecheckRequestedMarksTime = time
            }
        };

    private static FmuApiSetting Deserialize(string json)
        => JsonSerializer.Deserialize<FmuApiSetting>(json, JsonSerializeOptionsProvider.Default())!;
}
