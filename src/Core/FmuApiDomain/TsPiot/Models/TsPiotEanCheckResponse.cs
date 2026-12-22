using System.Text.Json;
using System.Text.Json.Serialization;

namespace FmuApiDomain.TsPiot.Models;

/// <summary>
/// Ответ ТС ПИоТ на проверку EAN/GTIN: массив eans и исходное тело для Frontol.
/// </summary>
public class TsPiotEanCheckResponse
{
    [JsonPropertyName("eans")]
    public List<TsPiotEanItem> Eans { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Additional { get; set; }

    [JsonIgnore]
    public string RawJson { get; set; } = string.Empty;
}
