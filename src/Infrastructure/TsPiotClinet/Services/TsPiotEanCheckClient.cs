using CSharpFunctionalExtensions;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.Logging;
using Shared.Json;
using System.Net.Http.Json;
using System.Text.Json;
using TsPiotClinet.Models;

namespace TsPiotClinet.Services;

/// <summary>
/// Отправляет EAN в codes/check ТС ПИоТ и разбирает массив eans из ответа.
/// </summary>
internal static class TsPiotEanCheckClient
{
    public static async Task<Result<TsPiotEanCheckResponse>> Check(
        IHttpClientFactory httpClientFactory,
        IApplicationState applicationState,
        ILogger logger,
        string checkAddress,
        object requestData,
        TsPiotConnectionSettings connectionSettings)
    {
        using var httpClient = httpClientFactory.CreateClient("TsPiot");
        httpClient.BaseAddress = new Uri($"{connectionSettings.Host}:{connectionSettings.Port}");

        try
        {
            var response = await httpClient.PostAsJsonAsync(checkAddress, requestData);
            TsPiotLastCheckStatusWriter.Save(applicationState, connectionSettings, (int)response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                logger.LogWarning("Ошибка проверки EAN в ТС ПИоТ: {StatusCode}, {Error}", response.StatusCode, errorContent);
                return Result.Failure<TsPiotEanCheckResponse>($"Ошибка HTTP: {response.StatusCode} {errorContent}");
            }

            var content = await response.Content.ReadAsStringAsync();
            logger.LogDebug("Ответ ТС ПИоТ на проверку EAN: {Content}", content);

            var parsed = await JsonHelpers.DeserializeAsync<TsPiotEanCheckResponse>(content, JsonOptions());
            if (parsed == null)
                return Result.Failure<TsPiotEanCheckResponse>("Пустой ответ от сервера");

            if (parsed.Eans.Count == 0)
                return Result.Failure<TsPiotEanCheckResponse>("Пустой ответ от сервера: отсутствуют элементы eans");

            parsed.RawJson = content;
            return Result.Success(parsed);
        }
        catch (Exception ex)
        {
            TsPiotLastCheckStatusWriter.Save(applicationState, connectionSettings, 0);
            logger.LogError("Ошибка запроса проверки EAN в ТС ПИоТ: {Exception}", ex);
            return Result.Failure<TsPiotEanCheckResponse>(ex.Message);
        }
    }

    public static string ToBase64(string ean)
        => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(ean));

    public static TsPiotCheckMarkRequest V2Request(string ean)
        => new()
        {
            ClientInfo = new(),
            Codes = [ToBase64(ean)]
        };

    public static TsPiotCheckMarkRequestV3 V3Request(string ean)
        => new()
        {
            ClientInfo = new(),
            Codes = [new(ToBase64(ean))]
        };

    private static JsonSerializerOptions JsonOptions()
        => new(JsonSerializeOptionsProvider.Default())
        {
            Converters =
            {
                new JsonStringOrLongConverter(),
                new JsonDateTimeStringConverter()
            }
        };
}
