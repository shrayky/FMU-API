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

    private static Parameters Local(bool checkMarkingRequiredByEan)
        => new()
        {
            SaleControlConfig = new SaleControlConfig { CheckMarkingRequiredByEan = checkMarkingRequiredByEan }
        };

    private static FmuApiSetting Deserialize(string json)
        => JsonSerializer.Deserialize<FmuApiSetting>(json, JsonSerializeOptionsProvider.Default())!;
}
