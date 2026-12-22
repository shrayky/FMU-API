using FmuApiDomain.TsPiot;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Границы сравнения версии модуля ТС ПИоТ с порогом инициализации ЛМ.
/// </summary>
public class TsPiotModuleVersionTests
{
    [Theory]
    [InlineData("1.6.4.3", true)]
    [InlineData("1.6.4.4", true)]
    [InlineData("1.7.0.0", true)]
    [InlineData("2.0.0", true)]
    [InlineData("1.6.4.2", false)]
    [InlineData("1.6.3.9", false)]
    [InlineData("1.5.0.0", false)]
    [InlineData("", false)]
    [InlineData("-", false)]
    [InlineData("abc", false)]
    public void IsAtLeast_порог_инициализации_ЛМ(string version, bool expected)
    {
        Assert.Equal(expected, TsPiotModuleVersion.SupportsLmInit(version));
    }

    [Theory]
    [InlineData("1.7.0.3", true)]
    [InlineData("1.7.0.4", true)]
    [InlineData("1.7.1.0", true)]
    [InlineData("2.0.0.0", true)]
    [InlineData("1.7.0.2", false)]
    [InlineData("1.6.4.3", false)]
    [InlineData("", false)]
    [InlineData("-", false)]
    public void SupportsEanCheck_порог_проверки_EAN(string version, bool expected)
    {
        Assert.Equal(expected, TsPiotModuleVersion.SupportsEanCheck(version));
    }
}
