namespace FmuApiDomain.Mark.Models;

/// <summary>
/// Запрос на возврат марки в продажу после исправления кода поставщиком в ГИС МТ.
/// </summary>
public class MarkReturnToSaleRequest
{
    public string Inn { get; set; } = string.Empty;
    public string MarkCode { get; set; } = string.Empty;
}
