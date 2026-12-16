using CSharpFunctionalExtensions;
using FmuApiDomain.TsPiot.Models;

namespace FmuApiDomain.TsPiot.Interfaces;

/// <summary>
/// Инициализация ЛМ ЧЗ через API ТС ПИоТ (с версии 1.6.4.3).
/// </summary>
public interface ITsPiotLmInitClient
{
    Task<Result<TsPiotLmConnectionSettings>> LmSettings(TsPiotConnectionSettings connection, string instanceId);

    Task<Result> InitializeLm(
        TsPiotConnectionSettings connection,
        string instanceId,
        TsPiotLmConnectionSettings settings);
}
