using System.Text.Json.Serialization;

namespace TsPiotClinet.Models;

/// <summary>
/// Ответ <c>GET /api/v1/settings/lm/{id}</c> и тело <c>POST .../init/{id}</c>.
/// </summary>
public record TsPiotLmSettingsResponse
{
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("port")]
    public int Port { get; set; }

    [JsonPropertyName("login")]
    public string Login { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;
}
