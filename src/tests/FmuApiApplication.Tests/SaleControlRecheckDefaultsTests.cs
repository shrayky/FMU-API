using FmuApiDomain.Configuration.Options;
using System.Text.Json;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Значения по умолчанию повторной проверки запрошенных марок.
/// </summary>
public class SaleControlRecheckDefaultsTests
{
    [Fact]
    public void Повторная_проверка_по_умолчанию_выключена_время_10_00()
    {
        var settings = new SaleControlConfig();

        Assert.False(settings.RecheckRequestedMarksEnabled);
        Assert.Equal(new TimeOnly(10, 0), settings.RecheckRequestedMarksTime);
    }

    [Fact]
    public void Пустой_json_оставляет_значения_по_умолчанию()
    {
        var loaded = JsonSerializer.Deserialize<SaleControlConfig>("{}");

        Assert.NotNull(loaded);
        Assert.False(loaded!.RecheckRequestedMarksEnabled);
        Assert.Equal(new TimeOnly(10, 0), loaded.RecheckRequestedMarksTime);
    }
}
