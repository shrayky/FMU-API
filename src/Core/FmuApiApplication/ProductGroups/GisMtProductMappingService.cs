using FmuApiDomain.Attributes;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.ProductGroups.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using Microsoft.Extensions.DependencyInjection;

namespace FmuApiApplication.ProductGroups;

/// <summary>
/// CRUD маппинга Атол → Честный знак в файле конфигурации.
/// </summary>
[AutoRegisterService(ServiceLifetime.Scoped)]
public class GisMtProductMappingService(
    IParametersService parametersService) : IGisMtProductMappingService
{
    private readonly IParametersService _parametersService = parametersService;

    public async Task<List<GisMtProductMapping>> List()
    {
        var parameters = await _parametersService.CurrentAsync();
        var changed = EnsureSeeded(parameters);

        if (changed)
            await _parametersService.UpdateAsync(parameters);

        return parameters.GisMtProductMappings
            .OrderBy(item => item.AtolCode)
            .ToList();
    }

    public Task<List<GisMtProductMapping>> ListDefaults()
        => Task.FromResult(AtolToTrueApiGroupMap.CopyDefaults()
            .OrderBy(item => item.AtolCode)
            .ToList());

    public async Task<List<GisMtProductMapping>> FillDefaults()
    {
        var parameters = await _parametersService.CurrentAsync();
        parameters.GisMtProductMappings = AtolToTrueApiGroupMap.CopyDefaults();
        await _parametersService.UpdateAsync(parameters);

        return parameters.GisMtProductMappings
            .OrderBy(item => item.AtolCode)
            .ToList();
    }

    public async Task<bool> Save(GisMtProductMapping mapping)
    {
        if (mapping.AtolCode <= 0 || mapping.TrueApiGroupId <= 0)
            return false;

        mapping.Name ??= string.Empty;

        var parameters = await _parametersService.CurrentAsync();
        EnsureSeeded(parameters);

        var existing = parameters.GisMtProductMappings
            .FirstOrDefault(item => item.AtolCode == mapping.AtolCode);

        if (existing == null)
        {
            parameters.GisMtProductMappings.Add(mapping);
        }
        else
        {
            existing.TrueApiGroupId = mapping.TrueApiGroupId;
            existing.Name = mapping.Name;
            existing.CheckSmp = mapping.CheckSmp;
            existing.CheckMrp = mapping.CheckMrp;
            existing.CheckExpireDate = mapping.CheckExpireDate;
            existing.HaveExpireDate = mapping.HaveExpireDate;
            existing.ForbidSaleByExpireDate = mapping.ForbidSaleByExpireDate;
        }

        await _parametersService.UpdateAsync(parameters);
        return true;
    }

    public async Task<bool> Delete(int atolCode)
    {
        if (atolCode <= 0)
            return false;

        var parameters = await _parametersService.CurrentAsync();
        EnsureSeeded(parameters);

        var removed = parameters.GisMtProductMappings.RemoveAll(item => item.AtolCode == atolCode);
        if (removed == 0)
            return false;

        await _parametersService.UpdateAsync(parameters);
        return true;
    }

    /// <summary>
    /// Пустой список — полные дефолты. Удалённые строки не возвращаются (см. миграцию 12.5).
    /// </summary>
    private static bool EnsureSeeded(Parameters parameters)
    {
        if (parameters.GisMtProductMappings.Count > 0)
            return false;

        parameters.GisMtProductMappings = AtolToTrueApiGroupMap.CopyDefaults();
        return true;
    }
}
