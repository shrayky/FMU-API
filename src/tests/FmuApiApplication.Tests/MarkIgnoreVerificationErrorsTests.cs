using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiApplication.Mark.Models;
using FmuApiDomain.Configuration;
using FmuApiDomain.Documents.Enums;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Enums;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.Mark.Models;
using FmuApiDomain.ProductGroups.Entities;
using FmuApiDomain.ProductGroups.Interfaces;
using FmuApiDomain.ProductGroups.Models;
using FmuApiDomain.TrueApi.MarkData;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FmuApiApplication.Tests;

public class MarkIgnoreVerificationErrorsTests
{
    private const string Sgtin = "0104650072583993215)EEEE";
    private const string Cis = "0104650072583993215)EEE";

    [Fact]
    public async Task Оффлайн_проверка_игнорирует_ошибки_по_группе_товара_из_базы()
    {
        var mark = CreateMark(ignoredGroups: "3", DatabaseMark(groupId: null), trueApiGroupId: TrueApiGroup.Tobaco);

        var result = await mark.PerformCheckAsync(OperationType.Sale);

        AssertErrorsIgnored(result);
    }

    [Fact]
    public async Task Оффлайн_проверка_не_игнорирует_ошибки_чужой_группы()
    {
        var mark = CreateMark(ignoredGroups: "1", DatabaseMark(groupId: null), trueApiGroupId: TrueApiGroup.Tobaco);

        var result = await mark.PerformCheckAsync(OperationType.Sale);

        AssertErrorsNotIgnored(result);
    }

    [Fact]
    public async Task Коды_групп_из_данных_марки_важнее_группы_товара_из_базы()
    {
        var mark = CreateMark(ignoredGroups: "3", DatabaseMark(groupId: TrueApiGroup.Lp), trueApiGroupId: TrueApiGroup.Tobaco);

        var result = await mark.PerformCheckAsync(OperationType.Sale);

        AssertErrorsNotIgnored(result);
    }

    [Fact]
    public async Task Оффлайн_проверка_игнорирует_ошибки_по_группе_из_данных_марки()
    {
        var mark = CreateMark(ignoredGroups: "1", DatabaseMark(groupId: TrueApiGroup.Lp), trueApiGroupId: TrueApiGroup.Tobaco);

        var result = await mark.PerformCheckAsync(OperationType.Sale);

        AssertErrorsIgnored(result);
    }

    private static void AssertErrorsIgnored(Result<FmuApiDomain.Documents.FmuAnswer> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Code);
    }

    private static void AssertErrorsNotIgnored(Result<FmuApiDomain.Documents.FmuAnswer> result)
    {
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Code);
        Assert.Contains("Марка продана", result.Value.Error);
    }

    private static FmuApiApplication.Mark.Mark CreateMark(string ignoredGroups, MarkEntity markInfo, int trueApiGroupId)
    {
        var parameters = GisMtTestData.Parameters();
        parameters.SaleControlConfig.IgnoreVerificationErrorForTrueApiGroups = ignoredGroups;

        var trueMarkData = new CheckMarksDataTrueApi
        {
            Code = 0,
            Description = "Данные получены в offline режиме",
            ReqId = "req-1",
            Codes = [markInfo.TrueApiCisData]
        };

        var databaseCheck = MarkCheckResult.Success(
            trueMarkData,
            markInfo,
            new FmuApiDomain.Documents.FmuAnswer
            {
                Code = 0,
                Error = "Данные получены в offline режиме",
                Truemark_response = trueMarkData,
                Offline = true
            });

        var mark = new FmuApiApplication.Mark.Mark(
            Sgtin,
            GisMtTestData.MarkParser(),
            new FakeMarkChecker(databaseCheck),
            new FakeMarkStateManager(markInfo),
            new FakeGtinCatalogService(),
            new FakeProductGroupResolver(),
            new FakeParameters(parameters),
            NullLogger<FmuApiApplication.Mark.Mark>.Instance);

        mark.SetPositionData(4, "Сигареты", trueApiGroupId);

        return mark;
    }

    private static MarkEntity DatabaseMark(int? groupId)
    {
        return new MarkEntity
        {
            Id = Sgtin,
            MarkId = Sgtin,
            State = MarkState.Sold,
            TrueApiCisData = new CodeDataTrueApi
            {
                Cis = Cis,
                Gtin = "04650072583993",
                Found = true,
                Valid = true,
                Verified = false,
                Realizable = false,
                Sold = true,
                GroupIds = groupId.HasValue ? [groupId.Value] : null
            },
            TrueApiAnswerProperties = new FmuApiDomain.Mark.Models.TrueApiAnswerData
            {
                Code = 0,
                Description = "Данные получены в offline режиме",
                ReqId = "req-1"
            }
        };
    }

    private sealed class FakeMarkChecker(MarkCheckResult databaseCheck) : IMarkChecker
    {
        public MarkCheckResult FmuApiDatabaseCheck(string sgtin, MarkEntity markInfo) => databaseCheck;

        public Task<MarkCheckResult> OnlineCheck(string code, string sgtin, bool codeIsSgtin, int printGroupCode) =>
            Task.FromResult(MarkCheckResult.Failure("Нет интернета"));

        public Task<MarkCheckResult> OfflineCheck(string code, int printGroupCode, int trueApiGroupId) =>
            Task.FromResult(MarkCheckResult.Failure("Локальный модуль отключен"));

        public Task<MarkCheckResult> TsPiotCheck(string code, TsPiotConnectionSettings tsPiotConnectionSettings) =>
            throw new NotSupportedException();
    }

    private sealed class FakeMarkStateManager(MarkEntity markInfo) : IMarkStateManager
    {
        public Task<MarkEntity> Information(string sGtin) => Task.FromResult(markInfo);

        public Task<List<MarkEntity>> InformationBulk(List<string> sGtins) =>
            Task.FromResult(new List<MarkEntity> { markInfo });

        public Task<Result> Save(string sGtin, CheckMarksDataTrueApi trueMarkData) => Task.FromResult(Result.Success());

        public Task<Result> UpdateMarkState(string sgtin, string newState) => Task.FromResult(Result.Success());

        public Task<MarkEntity> ChangeState(string sGtin, string newState, FmuApiDomain.Mark.Models.SaleData saleData, int atolItemType = 0) =>
            throw new NotSupportedException();

        public Task<DateTime?> ExpireDateFromGisMtStock(string sGtin) => Task.FromResult<DateTime?>(null);

        public Task<int> KegVolume(string sGtin) => Task.FromResult(0);

        public Task<MarkLocalStatus> LocalStatus(string markCode) =>
            Task.FromResult(new MarkLocalStatus { Available = true, State = markInfo.State });

        public Task<Result> ReturnToSale(string inn, string markCode) =>
            throw new NotSupportedException();
    }

    private sealed class FakeGtinCatalogService : IGtinCatalogService
    {
        public Task<GtinCatalogEntity?> Get(string gtin) => Task.FromResult<GtinCatalogEntity?>(null);

        public Task SaveFromOnlineCheck(string gtin, int trueApiGroupId) => Task.CompletedTask;

        public Task<GtinCatalogSearchResult> Search(string searchTerm, int page, int pageSize) =>
            Task.FromResult(new GtinCatalogSearchResult());
    }

    private sealed class FakeProductGroupResolver : IProductGroupResolver
    {
        public Task<int?> Resolve(int atolItemType, string gtin) => Task.FromResult<int?>(null);

        public bool ShouldCheckSmp(int atolItemType, int trueApiGroupId) => false;

        public bool ShouldCheckMrp(int atolItemType, int trueApiGroupId) => false;

        public bool ShouldCheckExpireDate(int atolItemType, int trueApiGroupId) => false;

        public bool ShouldHaveExpireDate(int atolItemType, int trueApiGroupId) => false;

        public bool ShouldForbidSaleByExpireDate(int atolItemType, int trueApiGroupId) => false;
    }
}
