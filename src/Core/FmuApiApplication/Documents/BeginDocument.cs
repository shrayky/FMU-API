using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Documents;
using FmuApiDomain.Documents.Interfaces;
using FmuApiDomain.ProductGroups.Interfaces;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using Microsoft.Extensions.DependencyInjection;

namespace FmuApiApplication.Documents;

public class BeginDocument : IFrontolDocumentService
{
    private RequestDocument Document { get; set; }

    private Lazy<IDocumentRepository> TemporaryDocumentsService { get; set; }
    private Lazy<IOfflineDocumentStore> OfflineDocumentStore { get; set; }

    private IMarkFabric MarkFabric { get; set; }
    private IParametersService ParametersService { get; set; }
    private IApplicationState AppState { get; set; }
    private IProductGroupResolver ProductGroupResolver { get; set; }
    
    private readonly Parameters _configuration;

    private BeginDocument(RequestDocument requestDocument, IServiceProvider provider)
    {
        Document = requestDocument;

        TemporaryDocumentsService = new Lazy<IDocumentRepository>(provider.GetRequiredService<IDocumentRepository>);
        OfflineDocumentStore = new Lazy<IOfflineDocumentStore>(provider.GetRequiredService<IOfflineDocumentStore>);
        
        MarkFabric = provider.GetRequiredService<IMarkFabric>();

        ParametersService = provider.GetRequiredService<IParametersService>();
        AppState = provider.GetRequiredService<IApplicationState>();
        ProductGroupResolver = provider.GetRequiredService<IProductGroupResolver>();
        _configuration = ParametersService.Current();
    }

    private static BeginDocument CreateObject(RequestDocument requestDocument, IServiceProvider provider) 
        => new(requestDocument, provider);
    
    public static IFrontolDocumentService Create(RequestDocument requestDocument, IServiceProvider provider) 
        => CreateObject(requestDocument, provider);
    

    public async Task<Result<FmuAnswer>> ActionAsync()
    {
        SendDocumentToAlcoUnitAsync();
        
        return await BeginDocumentAsync();
    }

    private async Task<Result<FmuAnswer>> BeginDocumentAsync()
    {
        FmuAnswer checkResult = new();
        var errors = new List<string>();

        foreach (var position in Document.Positions)
        {
            if (position.Marking_codes.Count == 0)
                continue;

            foreach (var markInBase64 in position.Marking_codes)
            {
                var mark = await MarkFabric.Create(position, markInBase64);

                var trueApiCisData = await mark.TrueApiData();

                if (trueApiCisData.Codes.Count == 0)
                    continue;

                var markData = trueApiCisData.Codes[0];

                var groupId = markData.GroupIds != null && markData.GroupIds.Count > 0
                    ? markData.GroupIds[0]
                    : mark.TrueApiGroupId;
                var minimalPriceFromSettings = 0;

                if (groupId == TrueApiGroup.Tobaco)
                    minimalPriceFromSettings = _configuration.MinimalPrices.Tabaco;

                var sellPrice = (int)Math.Round(position.ProductPrice == 0 ? position.Total_price * 100 : position.ProductPrice * 100);

                // Проверка ЕМЦ (smp) только для групп с признаком CheckSmp (по умолчанию ТГ 3 - табак)
                if (markData.Smp != null && ProductGroupResolver.ShouldCheckSmp(mark.AtolItemType, groupId))
                {
                    var minPrice = minimalPriceFromSettings > markData.Smp ? minimalPriceFromSettings : markData.Smp;

                    if (minPrice > sellPrice)
                    {
                        checkResult.Code = 3;
                        errors.Add($"{position.Text} цена ниже минимальной розничной!");
                        checkResult.Marking_codes.Add(markInBase64);
                    }
                }

                // ТУТ ВОЗВРАЩАЕТСЯ КОД ОШИБКИ 3 ПОТОМУ ЧТО ФРОНТОЛ НЕКОРРЕКТНО РЕАГИРУЕТ НА ПРАВИЛЬНЫЙ КОД 1
                // по правильному - должен быть код 1, но фронтол показывает окошко, что есть марки с ошбиками,
                // отсканируйте 0 из 0
                if (markData.Mrp != null)
                {
                    // Для алтеринативной табачной продукции и никтоинсодержащей - mrp это минимальная цена.
                    var mrpIsMinimalPrice = groupId == TrueApiGroup.Ncp || groupId == TrueApiGroup.Otp;

                    if (ProductGroupResolver.ShouldCheckMrp(mark.AtolItemType, groupId))
                    {
                        if (markData.Mrp != sellPrice)
                        {
                            checkResult.Code = 3;
                            errors.Add($"{position.Text} цена не соответствует МРЦ ({position.ProductPrice}, а должна быть {markData.Mrp / 100})!");
                            checkResult.Marking_codes.Add(markInBase64);
                        }
                    }
                    else if (mrpIsMinimalPrice && markData.Mrp > sellPrice)
                    {
                        checkResult.Code = 3;
                        errors.Add($"{position.Text} цена ниже минимальной розничной!");
                        checkResult.Marking_codes.Add(markInBase64);
                    }
                    else if (!mrpIsMinimalPrice && markData.Mrp < sellPrice)
                    {
                        checkResult.Code = 3;
                        errors.Add($"{position.Text} цена выше максимальной розничной!");
                        checkResult.Marking_codes.Add(markInBase64);
                    }
                }

                if (ProductGroupResolver.ShouldCheckExpireDate(mark.AtolItemType, groupId)
                    && markData.ExpireDate == null)
                {
                    checkResult.Code = 3;
                    errors.Add($"{position.Text} отсутствует срок годности!");
                    checkResult.Marking_codes.Add(markInBase64);
                }

                // Запрет продажи просрочки только для групп с признаком ForbidSaleByExpireDate
                if (ProductGroupResolver.ShouldForbidSaleByExpireDate(mark.AtolItemType, groupId)
                    && markData.IsExpired)
                {
                    checkResult.Code = 3;
                    var expiredText = markData.DaysExpired > 0
                        ? $"срок годности истёк {markData.DaysExpired} дн. назад!"
                        : "срок годности истёк!";
                    errors.Add($"{position.Text} {expiredText}");
                    checkResult.Marking_codes.Add(markInBase64);
                }

            }
        }

        checkResult.Error = string.Join("\r\n", errors);

        if (_configuration.Database.ConfigurationIsEnabled && AppState.CouchDbOnline())
        {
            var addResult = await TemporaryDocumentsService.Value.Add(Document);
            if (addResult.IsFailure)
                await OfflineDocumentStore.Value.Save(Document, OfflineDocumentStatus.Begun);
        }
        else if (_configuration.Database.ConfigurationIsEnabled)
            await OfflineDocumentStore.Value.Save(Document, OfflineDocumentStatus.Begun);

        return Result.Success(checkResult);
    }

    private void SendDocumentToAlcoUnitAsync()
    {
        var auDoc = Document;

        if (_configuration.FrontolAlcoUnit.NetAdres == string.Empty)
            return;

        var positionsForDelete = new List<Position>();

        foreach (var pos in auDoc.Positions)
        {
            if (pos.Stamps.Count > 0)
                continue;

            if (pos.Marking_codes.Count == 0)
                continue;

            positionsForDelete.Add(pos);
        }

        foreach (var pos in positionsForDelete)
            auDoc.Positions.Remove(pos);
    }

}
