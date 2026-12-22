using CSharpFunctionalExtensions;
using FmuApiDomain.Documents;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace TsPiotClinet.Services;

public class TsPiotFabricService : ITsPiotService
{
    private readonly IServiceProvider _services;
    private readonly IApplicationState _applicationState;

    public TsPiotFabricService(IServiceProvider services, IApplicationState applicationState)
    {
        _services = services;
        _applicationState = applicationState;
    }

    public Task<Result<CheckMarksDataTrueApi>> Check(string mark, TsPiotConnectionSettings connectionSettings)
        => Service(connectionSettings).Check(mark, connectionSettings);

    public async Task<Result<TsPiotEanCheckResponse>> CheckEan(string ean, TsPiotConnectionSettings connectionSettings)
    {
        var protocol = KnownProtocolVersion(connectionSettings);
        if (protocol is 2 or 3)
            return await Service(protocol.Value).CheckEan(ean, connectionSettings);

        var v3 = await Service(3).CheckEan(ean, connectionSettings);
        if (v3.IsSuccess)
            return v3;

        return await Service(2).CheckEan(ean, connectionSettings);
    }

    private ITsPiotService Service(TsPiotConnectionSettings connectionSettings)
        => _services.GetRequiredKeyedService<ITsPiotService>(ProtocolVersion(connectionSettings));

    private int ProtocolVersion(TsPiotConnectionSettings connectionSettings)
        => KnownProtocolVersion(connectionSettings)
           ?? _applicationState.TsPiotApiVersion($"{connectionSettings.Host}:{connectionSettings.Port}");

    private int? KnownProtocolVersion(TsPiotConnectionSettings connectionSettings)
    {
        foreach (var key in FmuApiDomain.TsPiot.TsPiotConnectionNormalizer.LookupKeys(connectionSettings))
        {
            var version = _applicationState.TsPiotModuleVersion(key);
            if (!string.IsNullOrWhiteSpace(version) && version.Trim() != "-")
                return _applicationState.TsPiotApiVersion(key);
        }

        return null;
    }

    private ITsPiotService Service(int protocolVersion)
        => _services.GetRequiredKeyedService<ITsPiotService>(protocolVersion);
}
