namespace FmuApiDomain.Mark.Models;

/// <summary>
/// Локальный статус марки в БД для страницы проверки.
/// </summary>
public class MarkLocalStatus
{
    public bool Available { get; set; }
    public string State { get; set; } = string.Empty;
    public string StateLabel { get; set; } = string.Empty;
}
