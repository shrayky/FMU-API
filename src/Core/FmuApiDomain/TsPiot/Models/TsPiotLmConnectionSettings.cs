namespace FmuApiDomain.TsPiot.Models;

/// <summary>
/// Настройки подключения ЛМ ЧЗ в ТС ПИоТ (<c>/api/v1/settings/lm</c>).
/// </summary>
public record TsPiotLmConnectionSettings(
    string Address,
    int Port,
    string Login,
    string Password)
{
    public bool IsComplete()
        => !string.IsNullOrWhiteSpace(Address)
           && Port is > 0 and <= 65535
           && !string.IsNullOrWhiteSpace(Login)
           && !string.IsNullOrEmpty(Password);
}
