using CSharpFunctionalExtensions;

namespace FmuApiDomain.LocalModule.Interfaces;

/// <summary>
/// Инициализация ЛМ ЧЗ: через ТС ПИоТ при поддержке или напрямую.
/// </summary>
public interface ILocalModuleInitService
{
    Task<Result> Initialize(int organizationId);
}
