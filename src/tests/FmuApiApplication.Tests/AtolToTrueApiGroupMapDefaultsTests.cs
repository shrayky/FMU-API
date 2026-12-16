using FmuApiDomain.TrueApi.MarkData;
using Xunit;

namespace FmuApiApplication.Tests;

public class AtolToTrueApiGroupMapDefaultsTests
{
    [Fact]
    public void Defaults_содержит_радиоэлектронику_и_ноутбуки()
    {
        Assert.True(AtolToTrueApiGroupMap.Defaults.TryGetValue(43, out var radio));
        Assert.Equal(TrueApiGroup.Radio, radio.TrueApiGroupId);
        Assert.Equal("Радиоэлектронная продукция", radio.Name);

        Assert.True(AtolToTrueApiGroupMap.Defaults.TryGetValue(44, out var gadgets));
        Assert.Equal(TrueApiGroup.Gadgets, gadgets.TrueApiGroupId);
        Assert.Equal("Радиоэлектронная продукция. Ноутбуки и смартфоны", gadgets.Name);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(12, true)]
    [InlineData(16, true)]
    [InlineData(8, false)]
    public void DefaultCheckSmp_для_табака_otp_и_ncp(int trueApiGroupId, bool expected)
    {
        Assert.Equal(expected, AtolToTrueApiGroupMap.DefaultCheckSmp(trueApiGroupId));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(12, false)]
    [InlineData(16, false)]
    public void DefaultCheckMrp_только_для_табака(int trueApiGroupId, bool expected)
    {
        Assert.Equal(expected, AtolToTrueApiGroupMap.DefaultCheckMrp(trueApiGroupId));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(21)]
    [InlineData(25)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(37)]
    [InlineData(45)]
    public void Defaults_срок_годности_и_запрет_для_перечисленных_групп(int trueApiGroupId)
    {
        Assert.True(AtolToTrueApiGroupMap.DefaultHaveExpireDate(trueApiGroupId));
        Assert.True(AtolToTrueApiGroupMap.DefaultForbidSaleByExpireDate(trueApiGroupId));

        var rows = AtolToTrueApiGroupMap.CopyDefaults()
            .Where(item => item.TrueApiGroupId == trueApiGroupId)
            .ToList();

        Assert.NotEmpty(rows);
        Assert.All(rows, item =>
        {
            Assert.True(item.HaveExpireDate);
            Assert.True(item.ForbidSaleByExpireDate);
        });
    }

    [Fact]
    public void Defaults_otp_и_ncp_с_одинаковыми_флагами()
    {
        var otp = AtolToTrueApiGroupMap.Defaults[12];
        var ncp = AtolToTrueApiGroupMap.Defaults[16];

        Assert.Equal(otp.CheckSmp, ncp.CheckSmp);
        Assert.Equal(otp.CheckMrp, ncp.CheckMrp);
        Assert.Equal(otp.CheckExpireDate, ncp.CheckExpireDate);
        Assert.Equal(otp.HaveExpireDate, ncp.HaveExpireDate);
        Assert.Equal(otp.ForbidSaleByExpireDate, ncp.ForbidSaleByExpireDate);
        Assert.True(otp.CheckSmp);
        Assert.False(otp.CheckMrp);
    }

    [Fact]
    public void AppendMissing_дописывает_отсутствующие_коды_без_перезаписи()
    {
        var mappings = new List<FmuApiDomain.Configuration.Options.GisMtProductMapping>
        {
            new()
            {
                AtolCode = 4,
                TrueApiGroupId = TrueApiGroup.Tobaco,
                Name = "Кастомный табак",
                CheckSmp = false,
                CheckMrp = false
            }
        };

        var added = AtolToTrueApiGroupMap.AppendMissing(mappings);

        Assert.True(added);
        var tobacco = mappings.Single(item => item.AtolCode == 4);
        Assert.Equal("Кастомный табак", tobacco.Name);
        Assert.False(tobacco.CheckSmp);

        Assert.Contains(mappings, item => item.AtolCode == 43);
        Assert.Contains(mappings, item => item.AtolCode == 44);
    }
}
