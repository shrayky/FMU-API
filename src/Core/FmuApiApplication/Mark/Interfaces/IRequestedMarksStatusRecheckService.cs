using CSharpFunctionalExtensions;

namespace FmuApiApplication.Mark.Interfaces;

/// <summary>
/// Повторно проверяет статус марок, запрошенных кассой за последние 24 часа.
/// </summary>
public interface IRequestedMarksStatusRecheckService
{
    Task<Result> Recheck(CancellationToken cancellationToken);
}
