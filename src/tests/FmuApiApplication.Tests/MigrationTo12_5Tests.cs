using ApplicationConfigurationService.Migrations;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.TrueApi.MarkData;
using Xunit;

namespace FmuApiApplication.Tests;

public class MigrationTo12_5Tests
{
    [Fact]
    public void DoMigration_дописывает_отсутствующие_группы()
    {
        var settings = new Parameters
        {
            GisMtProductMappings =
            [
                new GisMtProductMapping
                {
                    AtolCode = 4,
                    TrueApiGroupId = TrueApiGroup.Tobaco,
                    Name = "Табак",
                    CheckSmp = true
                }
            ]
        };

        MigrationTo12_5.DoMigration(settings);

        Assert.Contains(settings.GisMtProductMappings, item => item.AtolCode == 43);
        Assert.Contains(settings.GisMtProductMappings, item => item.AtolCode == 44);
        Assert.Equal("Табак", settings.GisMtProductMappings.Single(item => item.AtolCode == 4).Name);
        Assert.Equal(5, settings.Assembly);
    }
}
