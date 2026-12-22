using FmuApiApplication.State;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;
using TsPiotClinet.Services;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Клиент ТС ПИоТ отправляет EAN в том же формате codes/check, что и марки, и читает массив eans.
/// </summary>
public class TsPiotEanCheckClientTests
{
    private const string Ean = "4607053473544";
    private const string EanBase64 = "NDYwNzA1MzQ3MzU0NA==";

    private const string EanOnlyResponse = """
        {"eans":[{"gtin":"4607053473544","EANblocked":true,"message":"Нужен DataMatrix"}]}
        """;

    [Fact]
    public async Task V2_отправляет_EAN_строкой_Base64_без_добивки()
    {
        var handler = new StubHandler(EanOnlyResponse);
        var service = new TsPiotServiceV2(
            NullLogger<TsPiotServiceV2>.Instance,
            new StubHttpClientFactory(handler),
            new ApplicationState());

        var result = await service.CheckEan(Ean, Connection());

        Assert.True(result.IsSuccess);
        Assert.Contains($"\"{EanBase64}\"", handler.LastBody);
        Assert.DoesNotContain("04607053473544", handler.LastBody);
        Assert.Equal("/api/v2/codes/check", handler.LastPath);
        Assert.True(result.Value.Eans[0].EanBlocked);
        Assert.Equal(Ean, result.Value.Eans[0].Gtin);
    }

    [Fact]
    public async Task V3_отправляет_EAN_объектом_cis()
    {
        var handler = new StubHandler(EanOnlyResponse);
        var service = new TsPiotServiceV3(
            NullLogger<TsPiotServiceV3>.Instance,
            new StubHttpClientFactory(handler),
            new ApplicationState());

        var result = await service.CheckEan(Ean, Connection());

        Assert.True(result.IsSuccess);
        Assert.Contains("\"cis\"", handler.LastBody);
        Assert.Contains(EanBase64, handler.LastBody);
        Assert.Equal("/api/v3/codes/check", handler.LastPath);
        Assert.Equal("Нужен DataMatrix", result.Value.Eans[0].Message);
    }

    [Fact]
    public async Task Ответ_только_с_eans_без_codesResponse_считается_успешным()
    {
        var handler = new StubHandler(EanOnlyResponse);
        var service = new TsPiotServiceV2(
            NullLogger<TsPiotServiceV2>.Instance,
            new StubHttpClientFactory(handler),
            new ApplicationState());

        var result = await service.CheckEan(Ean, Connection());

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Eans);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.RawJson));
    }

    [Fact]
    public async Task V1_не_поддерживает_проверку_EAN()
    {
        var handler = new StubHandler(EanOnlyResponse);
        var service = new TsPiotServiceV1(
            NullLogger<TsPiotServiceV1>.Instance,
            new StubHttpClientFactory(handler),
            new ApplicationState());

        var result = await service.CheckEan(Ean, Connection());

        Assert.True(result.IsFailure);
        Assert.Equal(0, handler.Calls);
    }

    private static TsPiotConnectionSettings Connection()
        => new()
        {
            Host = "https://127.0.0.1",
            Port = "51401"
        };

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
            => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler(string responseJson) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string LastBody { get; private set; } = string.Empty;
        public string LastPath { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            LastBody = request.Content == null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        }
    }
}
