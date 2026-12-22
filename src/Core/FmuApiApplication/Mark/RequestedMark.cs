namespace FmuApiApplication.Mark;

/// <summary>
/// Марка из статистики проверки продажи: код, SGTIN, ИНН организации и время запроса.
/// </summary>
public sealed record RequestedMark(string SGtin, string Code, string Inn, DateTime CheckDate);
