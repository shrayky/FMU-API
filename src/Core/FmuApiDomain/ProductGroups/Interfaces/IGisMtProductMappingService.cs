using FmuApiDomain.Configuration.Options;

namespace FmuApiDomain.ProductGroups.Interfaces;

public interface IGisMtProductMappingService
{
    Task<List<GisMtProductMapping>> List();

    Task<List<GisMtProductMapping>> ListDefaults();

    Task<List<GisMtProductMapping>> FillDefaults();

    Task<bool> Save(GisMtProductMapping mapping);

    Task<bool> Delete(int atolCode);
}
