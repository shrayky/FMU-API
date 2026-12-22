using System.Text.Json.Serialization;

namespace FmuApiDomain.TsPiot.Models;

/// <summary>
/// Результат проверки признака маркированности одного EAN/GTIN в ответе ТС ПИоТ.
/// </summary>
public class TsPiotEanItem
{
    [JsonPropertyName("gtin")]
    public string Gtin { get; set; } = string.Empty;

    [JsonPropertyName("EANblocked")]
    public bool EanBlocked { get; set; }

    [JsonPropertyName("message")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; set; }
}
