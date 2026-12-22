using System.Text.Json.Serialization;

using FmuApiDomain.TsPiot.Models;

namespace FmuApiDomain.Documents
{
    public class Position
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public List<string> Stamps { get; set; } = [];

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public List<string> Marking_codes { get; set; } = [];

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double Total_price { get; set; } = 0;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Id { get; set; } = string.Empty;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Text { get; set; } = string.Empty;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double Quantity { get; set; } = 0;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double Volume { get; set; } = 0;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public Organization Organisation { get; set; } = new();

        [JsonPropertyName("item_type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int ItemType { get; set; } = 0;

        [JsonPropertyName("ean")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Ean { get; set; } = string.Empty;

        [JsonPropertyName("esm")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TsPiotConnectionSettings TsPiot { get; set; } = new();

        [JsonPropertyName("product_price")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double ProductPrice { get; set; } = 0;

    }
}
