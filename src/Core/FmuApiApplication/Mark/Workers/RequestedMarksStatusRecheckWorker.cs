using FmuApiApplication.Mark;
using FmuApiApplication.Mark.Interfaces;
using FmuApiDomain.Configuration.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.Mark.Workers;

/// <summary>
/// Раз в сутки повторно проверяет статус марок, запрошенных за последние 24 часа.
/// </summary>
public class RequestedMarksStatusRecheckWorker(
    ILogger<RequestedMarksStatusRecheckWorker> logger,
    IParametersService parametersService,
    IServiceScopeFactory scopeFactory) : BackgroundService
{
    private const int StartDelaySeconds = 20;
    private const int PollIntervalMinutes = 1;
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(10);

    private DateOnly? _lastSuccessDate;
    private DateTime? _lastFailureAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(StartDelaySeconds), stoppingToken).ConfigureAwait(false);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TryRun(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка worker повторной проверки марок");
                _lastFailureAt = DateTime.Now;
            }

            await Task.Delay(TimeSpan.FromMinutes(PollIntervalMinutes), stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task TryRun(CancellationToken stoppingToken)
    {
        var parameters = await parametersService.CurrentAsync();
        var settings = parameters.SaleControlConfig;

        if (!settings.RecheckRequestedMarksEnabled)
            return;

        var now = DateTime.Now;
        if (!RequestedMarksRecheckSchedule.ShouldStart(
                now,
                settings.RecheckRequestedMarksTime,
                _lastSuccessDate,
                _lastFailureAt,
                RetryInterval))
            return;

        if (!parameters.Statistics.SaveToDb)
        {
            logger.LogWarning("Повторная проверка марок пропущена: сохранение статистики выключено");
            _lastFailureAt = DateTime.Now;
            return;
        }

        logger.LogInformation("Запуск повторной проверки марок, запрошенных за последние 24 часа");

        using var scope = scopeFactory.CreateScope();
        var recheck = scope.ServiceProvider.GetRequiredService<IRequestedMarksStatusRecheckService>();
        var result = await recheck.Recheck(stoppingToken);

        if (result.IsFailure)
        {
            _lastFailureAt = DateTime.Now;
            logger.LogWarning("Повторная проверка марок завершилась ошибкой: {Error}", result.Error);
            return;
        }

        _lastSuccessDate = DateOnly.FromDateTime(DateTime.Now);
        _lastFailureAt = null;
    }
}
