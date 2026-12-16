using FmuApiDomain.Configuration;
using FmuApiDomain.TrueApi.MarkData;

namespace ApplicationConfigurationService.Migrations;

/// <summary>
/// Дописывает отсутствующие товарные группы (в т.ч. 43 и 44) один раз при обновлении.
/// </summary>
public class MigrationTo12_5
{
    public static Parameters DoMigration(Parameters settings)
    {
        if (settings.GisMtProductMappings.Count == 0)
            settings.GisMtProductMappings = AtolToTrueApiGroupMap.CopyDefaults();
        else
            AtolToTrueApiGroupMap.AppendMissing(settings.GisMtProductMappings);

        settings.AppVersion = 12;
        settings.Assembly = 5;

        return settings;
    }
}
