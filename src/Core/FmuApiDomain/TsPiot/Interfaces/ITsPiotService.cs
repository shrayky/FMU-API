using CSharpFunctionalExtensions;
using FmuApiDomain.TsPiot.Models;
using FmuApiDomain.TrueApi.MarkData.Check;

namespace FmuApiDomain.TsPiot.Interfaces;

/// <summary>
/// Клиент проверки кодов маркировки и EAN через ТС ПИоТ.
/// </summary>
public interface ITsPiotService
{
    Task<Result<CheckMarksDataTrueApi>> Check(string mark, TsPiotConnectionSettings connectionSettings);

    Task<Result<TsPiotEanCheckResponse>> CheckEan(string ean, TsPiotConnectionSettings connectionSettings);
}