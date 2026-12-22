using CSharpFunctionalExtensions;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.Documents;
using FmuApiDomain.Documents.Interfaces;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TsPiot;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.Documents;

/// <summary>
/// Проверяет признак обязательной маркировки по EAN через ТС ПИоТ для запроса Frontol.
/// </summary>
public class CheckEanDocument : IFrontolDocumentService
{
    private readonly RequestDocument _document;
    private readonly IParametersService _parametersService;
    private readonly IApplicationState _applicationState;
    private readonly ITsPiotService _tsPiotService;
    private readonly ILogger<CheckEanDocument> _logger;
    private readonly Parameters _configuration;

    private CheckEanDocument(RequestDocument requestDocument, IServiceProvider provider)
    {
        _document = requestDocument;
        _parametersService = provider.GetRequiredService<IParametersService>();
        _applicationState = provider.GetRequiredService<IApplicationState>();
        _tsPiotService = provider.GetRequiredService<ITsPiotService>();
        _logger = provider.GetRequiredService<ILogger<CheckEanDocument>>();
        _configuration = _parametersService.Current();
    }

    public static IFrontolDocumentService Create(RequestDocument requestDocument, IServiceProvider provider)
        => new CheckEanDocument(requestDocument, provider);

    public async Task<Result<FmuAnswer>> ActionAsync()
    {
        List<string> eans;

        try
        {
            eans = _document.DecodedEans();
        }
        catch (FormatException)
        {
            return Result.Failure<FmuAnswer>("Не удалось декодировать EAN из Base64");
        }

        if (eans.Count == 0)
            return Result.Failure<FmuAnswer>("В запросе нет EAN для проверки");

        if (!_configuration.SaleControlConfig.CheckMarkingRequiredByEan)
            return Result.Success(AllowBarcodeSale(eans));

        if (!_configuration.ServerConfig.TsPiotEnabled)
            return Result.Failure<FmuAnswer>("Проверка EAN доступна только при работе через ТС ПИоТ");

        var connection = ResolveConnection();
        if (connection == null)
            return Result.Failure<FmuAnswer>("Не задан адрес ТС ПИоТ для проверки EAN");

        var moduleVersion = ModuleVersion(connection);
        if (IsKnownVersion(moduleVersion) && !TsPiotModuleVersion.SupportsEanCheck(moduleVersion))
            return Result.Success(AllowBarcodeSale(eans));

        var protocolVersion = ProtocolVersion(connection);
        if (protocolVersion == 1)
            return Result.Success(AllowBarcodeSale(eans));

        TsPiotEanCheckResponse combined = new();

        foreach (var ean in eans)
        {
            _logger.LogInformation("Проверка признака маркированности EAN {Ean} через ТС ПИоТ", ean);

            var checkResult = await _tsPiotService.CheckEan(ean, connection);
            if (checkResult.IsFailure)
                return Result.Failure<FmuAnswer>(checkResult.Error);

            combined.Eans.AddRange(checkResult.Value.Eans);
        }

        return Result.Success(FrontolEanAnswer(combined.Eans));
    }

    private static FmuAnswer AllowBarcodeSale(List<string> eans)
    {
        var items = eans.Select(ean => new TsPiotEanItem
        {
            Gtin = ean,
            EanBlocked = false
        }).ToList();

        return FrontolEanAnswer(items);
    }

    private static FmuAnswer FrontolEanAnswer(List<TsPiotEanItem> items)
        => new()
        {
            Code = 0,
            Error = string.Empty,
            EanResponse = new TsPiotEanCheckResponse { Eans = items }
        };

    private TsPiotConnectionSettings? ResolveConnection()
    {
        var position = _document.Positions.FirstOrDefault();
        if (position != null
            && !string.IsNullOrEmpty(position.TsPiot.Host)
            && !string.IsNullOrEmpty(position.TsPiot.Port))
        {
            return TsPiotConnectionNormalizer.Normalize(position.TsPiot);
        }

        PrintGroupData? printGroup = null;
        if (!string.IsNullOrEmpty(_document.Inn))
            printGroup = _configuration.OrganisationConfig.PrintGroupByInn(_document.Inn);

        printGroup ??= _configuration.OrganisationConfig.PrintGroups.Count == 1
            ? _configuration.OrganisationConfig.PrintGroups[0]
            : null;

        if (printGroup == null)
            return null;

        if (string.IsNullOrEmpty(printGroup.TsPiot.Host) || string.IsNullOrEmpty(printGroup.TsPiot.Port))
            return null;

        return TsPiotConnectionNormalizer.Normalize(printGroup.TsPiot);
    }

    private string ModuleVersion(TsPiotConnectionSettings connection)
    {
        foreach (var key in TsPiotConnectionNormalizer.LookupKeys(connection))
        {
            var version = _applicationState.TsPiotModuleVersion(key);
            if (IsKnownVersion(version))
                return version;
        }

        foreach (var printGroup in _configuration.OrganisationConfig.PrintGroups)
        {
            if (string.IsNullOrEmpty(printGroup.TsPiot.Host) || string.IsNullOrEmpty(printGroup.TsPiot.Port))
                continue;

            var version = _applicationState.TsPiotModuleVersion($"{printGroup.TsPiot.Host}:{printGroup.TsPiot.Port}");
            if (IsKnownVersion(version))
                return version;
        }

        return "-";
    }

    private int? ProtocolVersion(TsPiotConnectionSettings connection)
    {
        foreach (var key in TsPiotConnectionNormalizer.LookupKeys(connection))
        {
            if (IsKnownVersion(_applicationState.TsPiotModuleVersion(key)))
                return _applicationState.TsPiotApiVersion(key);
        }

        foreach (var printGroup in _configuration.OrganisationConfig.PrintGroups)
        {
            if (string.IsNullOrEmpty(printGroup.TsPiot.Host) || string.IsNullOrEmpty(printGroup.TsPiot.Port))
                continue;

            var key = $"{printGroup.TsPiot.Host}:{printGroup.TsPiot.Port}";
            if (IsKnownVersion(_applicationState.TsPiotModuleVersion(key)))
                return _applicationState.TsPiotApiVersion(key);
        }

        return null;
    }

    private static bool IsKnownVersion(string? version)
        => !string.IsNullOrWhiteSpace(version) && version.Trim() != "-";
}
