using FmuApiDomain.Constants;
using FmuApiDomain.Mark.Models;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Models;
using System.Text.Json.Serialization;

namespace FmuApiDomain.Documents;

public class FmuAnswer

{
    public int Code { get; set; } = 0;

    public string Error { get; set; } = string.Empty;

    public List<string> Stamps { get; set; } = [];

    public List<string> Marking_codes { get; set; } = [];

    [JsonPropertyName("eans")]
    public List<TsPiotEanItem> Eans { get; set; } = [];

    [JsonPropertyName("organisations")]
    public List<object> Organisations { get; set; } = [];

    [JsonPropertyName("ean_response")]
    public TsPiotEanCheckResponse EanResponse { get; set; } = new();

    [JsonPropertyName("truemark_response")]
    [JsonConverter(typeof(CheckMarksDataTrueApiJsonConverter))]
    public CheckMarksDataTrueApi Truemark_response { get; set; } = new();

    [JsonPropertyName("truemark_responses")]
    public List<OnlineCheckResult> TrueMarkResponses { get; set; } = [];

    [JsonPropertyName("offline_truemark_response")]
    public List<OfflineCheckResult> OffLineTrueMarkResponses { get; set; } = [];

    [JsonPropertyName("esm_response")]
    public TsPiotMarkCheckResponse EsmResponse { get; set; } = new();

    [JsonPropertyName("dmdk_responses")]
    public List<CheckMarksDataTrueApi> DmdkResponses { get; set; } = [];

    [JsonPropertyName("lmodule_response")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CheckInformation>? LocalModuleResponse { get; set; }

    [JsonPropertyName("fmu-api-offline")]
    public bool Offline { get; set; } = false;

    [JsonPropertyName("fmu-api-local-Module")]
    public bool OfflineRegime { get; set; } = false;

    [JsonPropertyName("fmu-api-print-group")]
    public int PrintGroupCode { get; set; } = 0;

    [JsonPropertyName("shouldHaveExpireDate")]
    public bool ShouldHaveExpireDate { get; set; }

    [JsonPropertyName("fmu-api-version")]
    public string FmuApiVersion { get; set; } = $"{ApplicationInformation.AppVersion}.{ApplicationInformation.Assembly}";

    [JsonPropertyName("fmu-api-packet-trapper-file-name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PacketFileNameForEcr { get; set; }

    [JsonIgnore]
    public bool IsEmpty => Stamps.Count == 0 && Marking_codes.Count == 0;


    public bool AllMarksIsSold() => Truemark_response.AllMarksIsSold();

    public bool AllMarksIsExpire() => Truemark_response.AllMarksIsExpire();

    public string SGtin()
    {
        return Truemark_response.SGtin();
    }

    public void FillFieldsForFrontol_6_25_5(string Inn)
    {
        CheckInformation checkInformation = new();
        
        checkInformation.Codes = Truemark_response.Codes;

        CheckMarkResults checkMarkResults = new();
        checkMarkResults.Results = [];
        checkMarkResults.Results.Add(checkInformation);

        OnlineCheckResult onlineCheckResult = new OnlineCheckResult()
        {
            Inn = Inn,
            Kpp = "",
            Response = checkInformation
        };

        OfflineCheckResult offlineCheckResult = new()
        {
            Inn = Inn,
            Kpp = "",
            Response = checkMarkResults
        };

        var clearedReqId = Truemark_response.ReqId.Split("&")[0];

        checkInformation.Description = Truemark_response.Description;
        checkInformation.ReqId = clearedReqId;
        checkInformation.ReqTimestamp = Truemark_response.ReqTimestamp;
        checkInformation.Version = Truemark_response.Version;
        checkInformation.Inst = Truemark_response.Inst;

        if (string.IsNullOrEmpty(checkInformation.Inst) || !ShouldHaveExpireDate)
            TrueMarkResponses.Add(onlineCheckResult);
        else
            OffLineTrueMarkResponses.Add(offlineCheckResult);
    }

    public void FillFieldsForIMark(string requestFromAppId)
    {
        if (requestFromAppId != "itida-i-mark")
            return;

        if (OfflineRegime)
        {
            CheckInformation checkInformation = new();

            var clearedReqId = Truemark_response.ReqId.Split("&")[0];

            checkInformation.Description = Truemark_response.Description;
            checkInformation.ReqId = clearedReqId;
            checkInformation.ReqTimestamp = Truemark_response.ReqTimestamp;
            checkInformation.Version = Truemark_response.Version;
            checkInformation.Inst = Truemark_response.Inst;
            checkInformation.Codes = Truemark_response.Codes;

            LocalModuleResponse = [checkInformation];

            TrueMarkResponses = new();
            Truemark_response = new();
        }
    }

    public bool IsCheckedTsPiotOffline()
    {
        var answer = false;

        foreach (var check in TrueMarkResponses)
        {
            if (check.Response == null)
                continue;

            answer = check.Response.IsCheckedOffline;
        }

        return answer;
    }

    public FmuAnswer()
    {
    }

}
