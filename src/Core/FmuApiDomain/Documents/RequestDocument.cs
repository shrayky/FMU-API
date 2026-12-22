using System.Text.Json.Serialization;

namespace FmuApiDomain.Documents;

public class RequestDocument
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Action { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Uid { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Type { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Pos { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Shift { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Number { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string User { get; set; } = string.Empty;

    public List<Position> Positions { get; set; } = new();

    public string RequestFromAppId { get; set; } = "fmu";

    [JsonIgnore]
    public string Inn => Positions.Count != 1 ? "" : Positions[0].Organisation.Inn;

    [JsonIgnore]
    public string Mark => ExtractMark();

    public bool IsEanCheck()
    {
        if (MarksCount() > 0)
            return false;

        foreach (var position in Positions)
        {
            if (!string.IsNullOrWhiteSpace(position.Ean))
                return true;
        }

        return false;
    }

    public string DecodedEan()
    {
        foreach (var position in Positions)
        {
            if (string.IsNullOrWhiteSpace(position.Ean))
                continue;

            return DecodeEan(position.Ean);
        }

        return string.Empty;
    }

    public List<string> DecodedEans()
    {
        List<string> eans = [];

        foreach (var position in Positions)
        {
            if (string.IsNullOrWhiteSpace(position.Ean))
                continue;

            eans.Add(DecodeEan(position.Ean));
        }

        return eans;
    }

    private static string DecodeEan(string eanBase64)
        => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(eanBase64));

    public Dictionary<string, string> MarkDictionary()
    {
        Dictionary<string, string> mark = [];

        foreach (var positon in Positions)
        {
            foreach (var requestedMark in positon.Marking_codes)
            {
                mark.Add(requestedMark, System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(requestedMark)));
            }
        }

        return mark;
    }

    public List<string> DecodedMarksList()
    {
        List<string> marks = [];

        foreach (var positon in Positions)
        {
            foreach (var requestedMark in positon.Marking_codes)
            {
                marks.Add(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(requestedMark)));
            }
        }

        return marks;
    }

    public int MarksCount()
    {
        var count = 0;

        foreach (var positon in Positions)
            count += positon.Marking_codes.Count;

        return count;
    }

    public bool IsAlcoholCheck()
    {
        var alcoholCheck = false;

        foreach (var position in Positions)
        {
            if (position.Stamps.Count > 0)
            {
                alcoholCheck = true;
                break;
            }
        }

        return alcoholCheck;
    }

    private string ExtractMark()
    {
        if (Positions.Count != 1)
            return "";

        if (Positions[0].Marking_codes.Count != 1)
            return "";

        return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(Positions[0].Marking_codes[0]));
    }

}
