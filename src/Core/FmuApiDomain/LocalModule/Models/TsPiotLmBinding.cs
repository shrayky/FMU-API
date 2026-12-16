namespace FmuApiDomain.LocalModule.Models;

/// <summary>
/// Привязка организации к экземпляру ТС ПИоТ и признак подключённого ЛМ.
/// </summary>
public record TsPiotLmBinding(string InstanceId, bool LmConnected);
