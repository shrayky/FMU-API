using FmuApiDomain.Configuration.Options;
using System.Text.Json.Serialization;

namespace FmuApiDomain.CentralServiceExchange.Models;

public record FmuApiSetting
{
    [JsonPropertyName("version")]
    public int Version { get; init; } = 0;

    [JsonPropertyName("assembly")]
    public int Assembly { get; init; } = 0;

    [JsonPropertyName("server")]
    public ServerConfiguration ServerConfiguration { get; init; } = new();

    [JsonPropertyName("hostsToPing")]
    public List<StringValue> HostsToPing { get; init; } = [];

    [JsonPropertyName("minimalPrices")]
    public MinimalPrices MinimalPrices { get; init; } = new();

    [JsonPropertyName("SalesControl")]
    public SaleControl SaleControl { get; init; } = new();

    [JsonPropertyName("Organizations")]
    public List<Organization> Organizations { get; init; } = [];

    [JsonPropertyName("Database")]
    public Database Database { get; init; } = new();

    [JsonPropertyName("timeOut")]
    public TimeOutConfiguration TimeOut { get; init; } = new();

    [JsonPropertyName("logging")]
    public Logging Logging { get; init; } = new();

    [JsonPropertyName("gisMtProductMappings")]
    public List<GisMtProductMapping> GisMtProductMappings { get; init; } = [];

    [Obsolete]
    [JsonPropertyName("TokenService")]
    public TokenService TokenService { get; init; } = new();
}

public record ServerConfiguration
{
    [JsonPropertyName("apiIpPort")]
    public int ApiIpPort { get; init; } = 0;
    public bool TsPiotEnabled { get; set; } = false;
    public LocalModuleGeneral LocalModuleGeneral { get; set; } = new();
    public int LocalModuleVersion { get; set; } = 0;
}

public record MinimalPrices
{
    [JsonPropertyName("tabaco")]
    public int Tabaco { get; init; }
}

public record Organization
{
    [JsonPropertyName("id")]
    public int Id { get; init; } = 0;

    [JsonPropertyName("INN")]
    public string Inn { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("xApiKey")]
    public string XApiKey { get; init; } = string.Empty;
}

public record Database
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; } = false;
}

public record TokenService
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; } = false;

    [JsonPropertyName("address")]
    public string Address { get; init; } = string.Empty;
}

public record TimeOutConfiguration
{
    [JsonPropertyName("cdnRequest")]
    public int CdnRequest { get; init; } = 15;

    [JsonPropertyName("trueSignCheckRequest")]
    public int TrueSignCheckRequest { get; init; } = 2;

    [JsonPropertyName("internetConnectionCheck")]
    public int InternetConnectionCheck { get; init; } = 15;

    [JsonPropertyName("syncWithTsPiot")]
    public bool SyncWithTsPiot { get; init; } = true;
}

public record Logging
{
    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; init; }

    [JsonPropertyName("logLevel")]
    public string LogLevel { get; init; } = string.Empty;

    [JsonPropertyName("logDepth")]
    public int LogDepth { get; init; }
}

public record SaleControl
{
    [JsonPropertyName("banSalesReturnedWares")]
    public bool BanSalesReturnedWares { get; init; }

    [JsonPropertyName("ignoreVerificationErrorForTrueApiGroups")]
    public string IgnoreVerificationErrorForTrueApiGroups { get; init; } = string.Empty;

    [JsonPropertyName("checkReceiptReturn")]
    public bool CheckReceiptReturn { get; init; }

    [JsonPropertyName("correctExpireDateInSaleReturn")]
    public bool CorrectExpireDateInSaleReturn { get; init; }

    [JsonPropertyName("checkIsOwnerField")]
    public bool CheckIsOwnerField { get; init; }

    [JsonPropertyName("sendLocalModuleInformationalInRequestId")]
    public bool SendLocalModuleInformationalInRequestId { get; init; }

    [JsonPropertyName("resetSoldStatusForReturn")]
    public bool ResetSoldStatusForReturn { get; init; }

    [JsonPropertyName("useBeerTaps")]
    public bool UseBeUseBeerTaps { get; init; }

    [JsonPropertyName("checkMarkingRequiredByEan")]
    public bool? CheckMarkingRequiredByEan { get; init; }

    [JsonPropertyName("recheckRequestedMarksEnabled")]
    public bool? RecheckRequestedMarksEnabled { get; init; }

    [JsonPropertyName("recheckRequestedMarksTime")]
    public TimeOnly? RecheckRequestedMarksTime { get; init; }
}