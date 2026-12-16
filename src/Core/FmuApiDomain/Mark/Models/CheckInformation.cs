using FmuApiDomain.TrueApi.MarkData;
using System.Text.Json.Serialization;

namespace FmuApiDomain.Mark.Models;

public class CheckInformation
{
    public int Code { get; set; } = 0;

    public List<CodeDataTrueApi> Codes { get; set; } = [];

    [JsonPropertyName("inst")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Inst
    {
        get => string.IsNullOrEmpty(_inst) ? null : _inst;
        set => _inst = value;
    }

    [JsonPropertyName("isCheckedOffline")]
    public bool IsCheckedOffline => !string.IsNullOrWhiteSpace(Inst);

    [JsonPropertyName("reqId")]
    public string ReqId { get; set; } = string.Empty;

    [JsonPropertyName("reqTimestamp")]
    public long ReqTimestamp { get; set; } = 0;

    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version
    {
        get => string.IsNullOrEmpty(_version) ? null : _version;
        set => _version = value;
    }

    private string? _inst;
    private string? _version;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
}
