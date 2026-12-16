using CSharpFunctionalExtensions;
using FmuApiDomain.Attributes;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Interfaces;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApiIntegration;
using FmuApiDomain.TsPiot;
using FmuApiDomain.TsPiot.Interfaces;
using LocalModuleIntegration.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.LocalModule;

/// <summary>
/// Выбирает путь инициализации ЛМ: ТС ПИоТ (≥ 1.6.4.3 и ЛМ подключён) или прямой запрос в ЛМ.
/// </summary>
[AutoRegisterService(ServiceLifetime.Scoped)]
public class LocalModuleInitService(
    ILogger<LocalModuleInitService> logger,
    IParametersService parametersService,
    IApplicationState applicationState,
    ILocalModuleService localModuleService,
    ITsPiotLmInitClient tsPiotLmInitClient) : ILocalModuleInitService
{
    private readonly ILogger<LocalModuleInitService> _logger = logger;
    private readonly IParametersService _parametersService = parametersService;
    private readonly IApplicationState _applicationState = applicationState;
    private readonly ILocalModuleService _localModuleService = localModuleService;
    private readonly ITsPiotLmInitClient _tsPiotLmInitClient = tsPiotLmInitClient;

    public async Task<Result> Initialize(int organizationId)
    {
        var parameters = await _parametersService.CurrentAsync();
        var printGroup = parameters.OrganisationConfig.PrintGroups
            .FirstOrDefault(p => p.Id == organizationId);

        if (printGroup == null)
            return Result.Failure("Организация не найдена");

        var credential = XApiKeyCredential.Resolve(
            printGroup,
            _applicationState.TrueApiToken(printGroup.INN).Token);

        if (string.IsNullOrEmpty(credential))
            return Result.Failure("Нет действующего x-api-key и токена True API");

        if (await TryInitializeViaTsPiot(printGroup))
            return Result.Success();

        return await InitializeDirect(printGroup, credential);
    }

    private async Task<bool> TryInitializeViaTsPiot(PrintGroupData printGroup)
    {
        if (!CanUseTsPiotPath(printGroup, out var instanceId))
            return false;

        var settingsResult = await _tsPiotLmInitClient.LmSettings(printGroup.TsPiot, instanceId);
        if (settingsResult.IsFailure || !settingsResult.Value.IsComplete())
        {
            _logger.LogWarning(
                "ТС ПИоТ организации {OrganizationId}: настройки ЛМ недоступны, пробуем прямой init",
                printGroup.Id);
            return false;
        }

        var initResult = await _tsPiotLmInitClient.InitializeLm(
            printGroup.TsPiot,
            instanceId,
            settingsResult.Value);

        if (initResult.IsFailure)
        {
            _logger.LogWarning(
                "Инициализация ЛМ через ТС ПИоТ для организации {OrganizationId} не удалась: {Error}",
                printGroup.Id,
                initResult.Error);
            return false;
        }

        _applicationState.UpdateOrganizationLocalModuleStatus(printGroup.Id, LocalModuleStatus.Initialization);
        _logger.LogInformation(
            "Инициализация ЛМ организации {OrganizationId} запущена через ТС ПИоТ {InstanceId}",
            printGroup.Id,
            instanceId);

        return true;
    }

    private bool CanUseTsPiotPath(PrintGroupData printGroup, out string instanceId)
    {
        instanceId = string.Empty;

        var tsPiot = printGroup.TsPiot;
        if (string.IsNullOrEmpty(tsPiot.Host) || string.IsNullOrEmpty(tsPiot.Port) || tsPiot.InformationPort <= 0)
            return false;

        var address = $"{tsPiot.Host}:{tsPiot.Port}";
        if (!TsPiotModuleVersion.SupportsLmInit(_applicationState.TsPiotModuleVersion(address)))
            return false;

        if (!_applicationState.TsPiotLmConnected(printGroup.Id))
            return false;

        instanceId = _applicationState.TsPiotInstanceId(printGroup.Id) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(instanceId);
    }

    private async Task<Result> InitializeDirect(PrintGroupData printGroup, string credential)
    {
        if (_applicationState.LocalModuleTsPiotCredential(printGroup.Id) != null)
            return Result.Failure("Локальный модуль инициализирован ТС ПИоТ");

        if (!printGroup.LocalModuleConnection.Enable)
            return Result.Failure("Локальный модуль не включён");

        if (string.IsNullOrWhiteSpace(printGroup.LocalModuleConnection.ConnectionAddress)
            || !printGroup.LocalModuleConnection.HasCredentials())
            return Result.Failure("Не заданы параметры подключения к локальному модулю");

        try
        {
            var initResult = await _localModuleService.InitializeAsync(
                printGroup.LocalModuleConnection,
                credential);

            if (!initResult)
                return Result.Failure("Ошибка инициализации локального модуля");

            _applicationState.UpdateOrganizationLocalModuleStatus(
                printGroup.Id,
                LocalModuleStatus.Initialization);

            var state = await _localModuleService.StateAsync(printGroup.LocalModuleConnection);
            _applicationState.UpdateOrganizationLocalModuleStatus(printGroup.Id, state.Status);

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при инициализации ЛМ для организации {OrganizationId}", printGroup.Id);
            return Result.Failure("Ошибка при инициализации локального модуля");
        }
    }
}
