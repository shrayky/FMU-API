using CSharpFunctionalExtensions;
using FmuApiApplication.Documents;
using FmuApiApplication.State;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Configuration.Options;
using FmuApiDomain.Documents;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.Mark.Models;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FmuApiApplication.Tests;

/// <summary>
/// Маршрутизация check-запроса Frontol с EAN на сценарий проверки маркированности.
/// </summary>
public class FrontolDocumentServiceFactoryEanTests
{
    [Fact]
    public void Check_только_с_EAN_идёт_в_проверку_маркированности()
    {
        var factory = CreateFactory();
        var document = new RequestDocument
        {
            Action = "check",
            Type = "receipt",
            Positions =
            [
                new Position { Ean = "NDYwNzA1MzQ3MzU0NA==" }
            ]
        };

        var service = factory.GetInstance(document);

        Assert.IsType<CheckEanDocument>(service);
    }

    [Fact]
    public void Check_без_марки_и_без_EAN_остаётся_на_старом_сценарии()
    {
        var factory = CreateFactory();
        var document = new RequestDocument
        {
            Action = "check",
            Type = "receipt",
            Positions = [new Position()]
        };

        var service = factory.GetInstance(document);

        Assert.IsType<CheckFrontolDocumentWithMarks>(service);
    }

    private static FrontolDocumentServiceFactory CreateFactory()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IParametersService>(new FakeParameters(new Parameters
        {
            SaleControlConfig = new SaleControlConfig()
        }));
        services.AddSingleton<FmuApiDomain.State.Interfaces.IApplicationState>(new ApplicationState());
        services.AddSingleton<ITsPiotService>(new FakeTsPiotService());
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<CheckEanDocument>>(
            NullLogger<CheckEanDocument>.Instance);
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<CheckFrontolDocumentWithMarks>>(
            NullLogger<CheckFrontolDocumentWithMarks>.Instance);
        services.AddSingleton<IMarkStateManager>(new FakeMarkStateManager());

        var provider = services.BuildServiceProvider();
        return new FrontolDocumentServiceFactory(
            NullLogger<FrontolDocumentServiceFactory>.Instance,
            provider);
    }

    private sealed class FakeParameters(Parameters parameters) : IParametersService
    {
        public Parameters Current() => parameters;
        public Task<Parameters> CurrentAsync() => Task.FromResult(parameters);
        public Task UpdateAsync(Parameters value) => Task.CompletedTask;
        public Task<Result> ApplyFromCentral(FmuApiDomain.CentralServiceExchange.Models.FmuApiSetting value) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeTsPiotService : ITsPiotService
    {
        public Task<Result<CheckMarksDataTrueApi>> Check(string mark, TsPiotConnectionSettings connectionSettings)
            => Task.FromResult(Result.Success(new CheckMarksDataTrueApi()));

        public Task<Result<TsPiotEanCheckResponse>> CheckEan(string ean, TsPiotConnectionSettings connectionSettings)
            => Task.FromResult(Result.Success(new TsPiotEanCheckResponse()));
    }

    private sealed class FakeMarkStateManager : IMarkStateManager
    {
        public Task<MarkEntity> Information(string sGtin) => Task.FromResult(new MarkEntity());
        public Task<List<MarkEntity>> InformationBulk(List<string> sGtins) => Task.FromResult(new List<MarkEntity>());
        public Task<Result> Save(string sGtin, CheckMarksDataTrueApi trueMarkData) => Task.FromResult(Result.Success());
        public Task<Result> UpdateMarkState(string sgtin, string newState) => Task.FromResult(Result.Success());
        public Task<MarkEntity> ChangeState(string sGtin, string newState, SaleData saleData, int atolItemType = 0)
            => Task.FromResult(new MarkEntity());
        public Task<DateTime?> ExpireDateFromGisMtStock(string sGtin) => Task.FromResult<DateTime?>(null);
        public Task<int> KegVolume(string sGtin) => Task.FromResult(0);
        public Task<MarkLocalStatus> LocalStatus(string markCode) => Task.FromResult(new MarkLocalStatus());
        public Task<Result> ReturnToSale(string inn, string markCode) => Task.FromResult(Result.Success());
    }
}
