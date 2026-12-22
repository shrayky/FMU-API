using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiDomain.Attributes;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.Statistics.Interfaces;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TrueApiIntegration;
using FmuApiDomain.TsPiot;
using FmuApiDomain.TsPiot.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.Mark.Services;

/// <summary>
/// Повторно запрашивает статус марок из статистики продаж: через ТС ПИоТ или онлайн True API.
/// </summary>
[AutoRegisterService(ServiceLifetime.Scoped)]
public class RequestedMarksStatusRecheckService(
    ILogger<RequestedMarksStatusRecheckService> logger,
    IParametersService parametersService,
    IApplicationState applicationState,
    ICheckStatisticRepository statistics,
    ITsPiotService tsPiotService,
    IOnLineMarkCheckService onlineMarkCheck,
    IMarkStateManager markStateManager) : IRequestedMarksStatusRecheckService
{
    private static readonly TimeSpan PauseBetweenMarks = TimeSpan.FromMilliseconds(100);

    public async Task<Result> Recheck(CancellationToken cancellationToken)
    {
        var parameters = await parametersService.CurrentAsync();

        if (!parameters.SaleControlConfig.RecheckRequestedMarksEnabled)
            return Result.Success();

        if (!parameters.Statistics.SaveToDb)
        {
            logger.LogWarning("Повторная проверка марок пропущена: сохранение статистики выключено");
            return Result.Failure("Сохранение статистики выключено");
        }

        var now = DateTime.Now;
        var checks = await statistics.ChecksBetween(now.AddHours(-24), now);
        var marks = RequestedMarksFromStatistics.Select(checks, now);

        logger.LogInformation("Повторная проверка марок: к проверке {Count}", marks.Count);

        var checkedCount = 0;

        for (var index = 0; index < marks.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var mark = marks[index];
            var group = parameters.OrganisationConfig.PrintGroupByInn(mark.Inn);

            if (group == null)
            {
                logger.LogWarning("Повторная проверка марки {SGtin}: организация с ИНН {Inn} не найдена", mark.SGtin, mark.Inn);
                continue;
            }

            var checkResult = parameters.ServerConfig.TsPiotEnabled
                ? await CheckByTsPiot(mark, group)
                : await CheckOnline(mark, group);

            if (checkResult.IsFailure)
            {
                if (parameters.ServerConfig.TsPiotEnabled && index == 0)
                {
                    logger.LogWarning(
                        "Повторная проверка марок остановлена: ТС ПИоТ не ответил по первой марке {SGtin}: {Error}",
                        mark.SGtin,
                        checkResult.Error);
                    return Result.Failure(checkResult.Error);
                }

                logger.LogWarning("Повторная проверка марки {SGtin} не удалась: {Error}", mark.SGtin, checkResult.Error);
            }
            else
            {
                var saveResult = await markStateManager.Save(mark.SGtin, checkResult.Value);
                if (saveResult.IsFailure)
                    logger.LogWarning("Не удалось сохранить статус марки {SGtin} после повторной проверки", mark.SGtin);
                else
                    checkedCount++;
            }

            if (index < marks.Count - 1)
                await Task.Delay(PauseBetweenMarks, cancellationToken);
        }

        logger.LogInformation("Повторная проверка марок завершена: обновлено {Count} из {Total}", checkedCount, marks.Count);
        return Result.Success();
    }

    private async Task<Result<CheckMarksDataTrueApi>> CheckByTsPiot(RequestedMark mark, PrintGroupData group)
    {
        if (string.IsNullOrWhiteSpace(group.TsPiot.Host) || string.IsNullOrWhiteSpace(group.TsPiot.Port))
            return Result.Failure<CheckMarksDataTrueApi>($"Не задан адрес ТС ПИоТ для организации {group.Id}");

        var connection = TsPiotConnectionNormalizer.Normalize(group.TsPiot);
        var result = await tsPiotService.Check(mark.Code, connection);

        if (result.IsFailure)
            return result;

        if (result.Value.Codes.Count == 0)
            return Result.Failure<CheckMarksDataTrueApi>($"Пустой результат проверки по коду марки {mark.Code}");

        return result;
    }

    private async Task<Result<CheckMarksDataTrueApi>> CheckOnline(RequestedMark mark, PrintGroupData group)
    {
        var token = applicationState.TrueApiToken(group.INN).Token;
        if (string.IsNullOrEmpty(XApiKeyCredential.Resolve(group, token)))
        {
            logger.LogWarning(
                "Повторная проверка марки {SGtin}: нет xApiKey и UUID-токена для организации {OrganizationId}",
                mark.SGtin,
                group.Id);
            return Result.Failure<CheckMarksDataTrueApi>("Нет xApiKey и UUID-токена");
        }

        var result = await onlineMarkCheck.RequestMarkState(new CheckMarksRequestData(mark.Code), group);

        if (result.IsFailure)
            return result;

        if (result.Value.Codes.Count == 0)
            return Result.Failure<CheckMarksDataTrueApi>($"Пустой результат проверки по коду марки {mark.Code}");

        return result;
    }
}
