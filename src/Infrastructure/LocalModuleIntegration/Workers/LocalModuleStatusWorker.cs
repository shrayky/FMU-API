using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Interfaces;
using FmuApiDomain.LocalModule.Models;
using FmuApiDomain.State.Interfaces;
using LocalModuleIntegration.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LocalModuleIntegration.Workers;

/// <summary>
/// Опрашивает статусы ЛМ и при <c>sync_error</c> запускает автоинициализацию тем же путём, что кнопка в UI.
/// </summary>
public class LocalModuleStatusWorker : BackgroundService
{
    private readonly ILogger<LocalModuleStatusWorker> _logger;
    private readonly ILocalModuleService _localModuleService;
    private readonly IParametersService _parametersService;
    private readonly IApplicationState _applicationState;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Сколько ждать первый ответ info ТС ПИоТ, прежде чем снова разрешить автоинициализацию ЛМ.
    /// </summary>
    private readonly TimeSpan _tsPiotStartupGrace = TimeSpan.FromSeconds(60);

    private DateTime? _tsPiotStartupGraceUntil;

    public LocalModuleStatusWorker(
        ILogger<LocalModuleStatusWorker> logger,
        ILocalModuleService localModuleService,
        IParametersService parametersService,
        IApplicationState applicationState,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _localModuleService = localModuleService;
        _parametersService = parametersService;
        _applicationState = applicationState;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(_checkInterval, stoppingToken);
            await CheckLocalModuleStatuses(stoppingToken);
        }
    }

    private async Task CheckLocalModuleStatuses(CancellationToken stoppingToken)
    {
        var config = await _parametersService.CurrentAsync();

        foreach (var organization in config.OrganisationConfig.PrintGroups)
        {
            if (stoppingToken.IsCancellationRequested)
                return;

            if (!organization.LocalModuleConnection.Enable)
                continue;

            LocalModuleState state = new();
            LocalModuleStatus currentStatus;

            try
            {
                state = await _localModuleService.StateAsync(organization.LocalModuleConnection);
            }
            catch (Exception ex)
            {
                _logger.LogInformation("Ошибка проверки статуса локального модуля для организации {OrganizationId}, причина: {ErrorReason} ",
                                    organization.Id,
                                    ex.Message);
            }

            var lastStatus = _applicationState.OrganizationLocalModuleStatus(organization.Id);

            _applicationState.UpdateOrganizationLocalModuleInformation(organization.Id, state);

            currentStatus = state.Status;

            if (lastStatus != currentStatus)
            {
                if (currentStatus != LocalModuleStatus.Ready)
                    _logger.LogError("Изменение статуса ЛМ для организации {OrganizationId}: {OldStatus} -> {NewStatus}",
                        organization.Id,
                        lastStatus.ToString(),
                        currentStatus.ToString()
                    );
                else
                    _logger.LogInformation(
                            "Изменение статуса ЛМ для организации {OrganizationId}: {OldStatus} -> {NewStatus}",
                            organization.Id,
                            lastStatus.ToString(),
                            currentStatus.ToString()
                        );

                _applicationState.UpdateOrganizationLocalModuleStatus(organization.Id, currentStatus);
            }

            // На каждом цикле: автоинициализация может быть отложена до первого ответа info ТС ПИоТ.
            await TryAutoInitializeOnSyncError(organization, currentStatus, config);
        }
    }

    /// <summary>
    /// При sync_error вызывает тот же сценарий, что <c>POST /api/lm/init</c> (ПИоТ или прямой ЛМ).
    /// </summary>
    internal async Task TryAutoInitializeOnSyncError(PrintGroupData organization, LocalModuleStatus currentStatus, Parameters config)
    {
        if (currentStatus != LocalModuleStatus.SyncError)
            return;

        if (!config.ServerConfig.LocalModuleGeneral.AutoInitializeOnSyncError)
            return;

        // Пока info ТС ПИоТ не получен, неизвестны версия, tspiotId и привязка ЛМ.
        if (config.ServerConfig.TsPiotEnabled && IsTsPiotStateUnknown())
        {
            _logger.LogInformation(
                "Автоинициализация ЛМ для организации {OrganizationId} отложена: состояние ТС ПИоТ ещё не получено",
                organization.Id);
            return;
        }

        _logger.LogInformation("Автоинициализация ЛМ для организации {OrganizationId} из-за статуса sync_error", organization.Id);

        using var scope = _scopeFactory.CreateScope();
        var initService = scope.ServiceProvider.GetRequiredService<ILocalModuleInitService>();
        var result = await initService.Initialize(organization.Id);

        if (result.IsFailure)
        {
            _logger.LogInformation(
                "Автоинициализация ЛМ для организации {OrganizationId} не выполнена: {Error}",
                organization.Id,
                result.Error);
        }
    }

    /// <summary>
    /// Истина, пока не истекло окно ожидания первого ответа info ТС ПИоТ.
    /// </summary>
    private bool IsTsPiotStateUnknown()
    {
        _tsPiotStartupGraceUntil ??= DateTime.UtcNow.Add(_tsPiotStartupGrace);

        return DateTime.UtcNow < _tsPiotStartupGraceUntil.Value;
    }
}
