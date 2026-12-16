// Ignore Spelling: Fmu Gtin

using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.BeerTaps.Interfaces;
using FmuApiDomain.GisMt;
using FmuApiDomain.GisMt.Interfaces;
using FmuApiDomain.GisMt.Models;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Enums;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.Mark.Models;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using FmuApiDomain.TrueApi.MarkData.Check;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.Mark.Services;

public class MarkStateManager : IMarkStateManager
{
    public const string DatabaseDisabled = "База данных отключена";
    public const string DatabaseUnavailable = "База данных недоступна в данный момент";
    public const string SoldOnCashRegister = "Марка продана на кассе";
    public const string NotInCirculation = "Марка не в обороте в ГИС МТ";
    public const string CisInfoUnavailable = "Не удалось получить статус марки в ГИС МТ";

    private readonly ILogger<MarkStateManager> _logger;
    private readonly IMarkInformationRepository _markCrud;
    private readonly IGisMtMarkRepository _gisMtMarkRepository;
    private readonly IParametersService _parametersService;
    private readonly IApplicationState _appState;
    private readonly IBeerOnTapManager _beerOnTapManager;
    private readonly IMarkParser _markParser;
    private readonly IMarkCheckTrueApiService _markCheckTrueApiService;

    private readonly Parameters _configuration;

    public MarkStateManager(IServiceProvider services, IBeerOnTapManager beerOnTapManager)
    {
        _markCrud = services.GetRequiredService<IMarkInformationRepository>();
        _gisMtMarkRepository = services.GetRequiredService<IGisMtMarkRepository>();
        _parametersService = services.GetRequiredService<IParametersService>();
        _logger = services.GetRequiredService<ILogger<MarkStateManager>>();
        _appState = services.GetRequiredService<IApplicationState>();
        _markParser = services.GetRequiredService<IMarkParser>();
        _markCheckTrueApiService = services.GetRequiredService<IMarkCheckTrueApiService>();
        _configuration = _parametersService.Current();
        _beerOnTapManager = beerOnTapManager;
    }

    public async Task<MarkEntity> Information(string sGtin)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
        {
            _logger.LogInformation("БД отключена, информация о {sgtin} не получена.", sGtin);
            return new MarkEntity();
        }

        if (!_appState.CouchDbOnline())
        {
            _logger.LogWarning("БД не в сети, информация о {sgtin} не получена", sGtin);
            return new MarkEntity();
        }

        var markInfo = await _markCrud.GetAsync(sGtin);

        if (markInfo.HaveTrueApiAnswer)
        {
            _logger.LogInformation("Получена информация о марке {Sgtin}", sGtin);
            return markInfo;
        }

        var gisMtMark = await _gisMtMarkRepository.Get(sGtin);
        if (gisMtMark != null)
        {
            _logger.LogInformation("Получена информация о марке {Sgtin} из остатков ГИС МТ", sGtin);
            return GisMtMarkMapper.ToMarkEntity(gisMtMark);
        }

        _logger.LogInformation("Нет информации в БД о марке {Sgtin}", sGtin);
        return new MarkEntity();
    }

    public async Task<DateTime?> ExpireDateFromGisMtStock(string sGtin)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
            return null;

        if (!_appState.CouchDbOnline())
            return null;

        var gisMtMark = await _gisMtMarkRepository.Get(sGtin);
        return gisMtMark?.ExpireDate;
    }

    public async Task<List<MarkEntity>> InformationBulk(List<string> sGtins)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
        {
            _logger.LogInformation("БД отключена, информация о {sgtins} не получена.", sGtins);
            return [];
        }

        if (!_appState.CouchDbOnline())
        {
            _logger.LogWarning("БД не в сети, информация о {sgtins} не получена", sGtins);
            return [];
        }
        
        return await _markCrud.GetDocumentsAsync(sGtins);
    }

    public async Task<Result> Save(string sGtin, CheckMarksDataTrueApi trueMarkData)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
        {
            _logger.LogInformation("БД отключена, сохранение в базу данных {sgtin} пропущено.", sGtin);
            return Result.Success();
        }

        if (!_appState.CouchDbOnline())
        {
            _logger.LogWarning("БД не в сети, сохранение в базу данных {sgtin} пропущено.", sGtin);
            return Result.Success();
        }

        var currentMarkState = await _markCrud.GetAsync(sGtin);

        TrueApiAnswerData trueApiAnswerData = new()
        {
            Code = trueMarkData.Code,
            Description = trueMarkData.Description,
            ReqId = trueMarkData.ReqId,
            ReqTimestamp = trueMarkData.ReqTimestamp,
            Inst = trueMarkData.Inst ?? "",
            Version = trueMarkData.Version ?? ""
        };

        foreach (var markCodeData in trueMarkData.Codes)
        {
            var mark = MarkEntity.Create(sGtin, markCodeData, currentMarkState, trueApiAnswerData);
            
            var savedMark = await _markCrud.AddAsync(mark);

            if (savedMark.Id == string.Empty)
                return Result.Failure("");
        }

        _logger.LogInformation("Информация о марке {Sgtin} сохранена", sGtin);

        return Result.Success();
    }

    public async Task<Result> UpdateMarkState(string sgtin, string newState)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
            return Result.Success();

        if (!_appState.CouchDbOnline())
        {
            _logger.LogWarning("БД не в сети, сохранение в базу данных {sgtin} пропущено.", sgtin);
            return Result.Success();
        }

        var markInfo = await _markCrud.GetAsync(sgtin);

        if (markInfo.Id == string.Empty)
            return Result.Failure("");

        markInfo.State = newState;
        await _markCrud.AddAsync(markInfo);

        _logger.LogInformation("Состояние марки {Sgtin} обновлено на {State}", sgtin, newState);
        return Result.Success();
    }

    public async Task<MarkEntity> ChangeState(string sGtin, string newState, SaleData saleData, int atolItemType = 0)
    {
        // для большинства видов товаров после продажи статус станет sold, кроме тех у кого есть innerUnitCount
        bool isSold = newState == MarkState.Sold;

        var existMark = await _markCrud.GetAsync(sGtin);
        var markInfo = existMark.TrueApiCisData;

        var isDraftBeer = atolItemType == AtolToTrueApiGroupMap.DraftBeerAtolCode;

        var innerUnitCount = markInfo.InnerUnitCount ?? 0;

        // если в данных марки нет ёмкости, а марка разливного пива - берём ёмкость кеги из карточки крана Frontol
        if (innerUnitCount <= 0 && isDraftBeer)
            innerUnitCount = await _beerOnTapManager.Volume(sGtin);

        var soldUnitCount = markInfo.SoldUnitCount ?? SoldVolume(existMark);
        var saleVolume = (int)Math.Round(saleData.Quantity);
        var signedVolume = saleData.IsSale ? saleVolume : -saleVolume;

        if (innerUnitCount > 0)
        {
            var remainWithSale = innerUnitCount - soldUnitCount - signedVolume;

            newState = remainWithSale > 0 ? MarkState.Stock : MarkState.Sold;
            isSold = newState == MarkState.Sold;

            markInfo.SoldUnitCount = Math.Max(0, soldUnitCount + signedVolume);
        }
        else if (isDraftBeer)
        {
            // ёмкость кеги неизвестна: не помечаем марку проданной, иначе следующая порция не пробьётся
            newState = MarkState.Stock;
            isSold = false;

            _logger.LogWarning("Не удалось определить ёмкость кеги для марки {Sgtin}, марка оставлена в продаже", sGtin);
        }

        existMark.State = newState;
        existMark.TrueApiCisData.Sold = isSold;

        var markEntity = MarkEntity.Create(sGtin, markInfo, existMark, existMark.TrueApiAnswerProperties);

        markEntity.Sales.Add(saleData);

        if (innerUnitCount > 0)
        {
            await _beerOnTapManager.AddSale(sGtin, signedVolume);
        }

        var savedMark = await _markCrud.AddAsync(markEntity);

        await SyncGisMtSoldState(sGtin, isSold);

        return savedMark;
    }

    public async Task<int> KegVolume(string sGtin)
    {
        return await _beerOnTapManager.Volume(sGtin);
    }

    private static int SoldVolume(MarkEntity markEntity)
    {
        var volume = markEntity.Sales.Sum(sale => sale.IsSale ? sale.Quantity : -sale.Quantity);

        return Math.Max(0, (int)Math.Round(volume));
    }

    /// <summary>
    /// Синхронизирует признак продажи в остатках ГИС МТ, если марка там есть.
    /// </summary>
    private async Task SyncGisMtSoldState(string sGtin, bool sold)
    {
        var result = await _gisMtMarkRepository.ChangeState(sGtin, sold);
        if (result.IsFailure)
            _logger.LogDebug("Остатки ГИС МТ для {Sgtin} не обновлены: {Error}", sGtin, result.Error);
    }

    public async Task<bool> MarkIsSold(string sgtin)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
            return false;

        if (!_appState.CouchDbOnline())
            return false;

        var markInfo = await _markCrud.GetAsync(sgtin);
        if (markInfo.State == MarkState.Sold)
            return true;

        var gisMtMark = await _gisMtMarkRepository.Get(sgtin);
        return gisMtMark?.Sold == true;
    }

    public async Task<MarkLocalStatus> LocalStatus(string markCode)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled || !_appState.CouchDbOnline())
        {
            return new MarkLocalStatus
            {
                Available = false
            };
        }

        var sGtin = _markParser.CalculateSGtin(_markParser.ParseCode(markCode ?? string.Empty));
        var markInfo = await Information(sGtin);

        return new MarkLocalStatus
        {
            Available = true,
            State = markInfo.State,
            StateLabel = StateLabel(markInfo.State)
        };
    }

    public async Task<Result> ReturnToSale(string inn, string markCode)
    {
        if (!_configuration.Database.DatabaseCheckIsEnabled)
            return Result.Failure(DatabaseDisabled);

        if (!_appState.CouchDbOnline())
            return Result.Failure(DatabaseUnavailable);

        var code = _markParser.ParseCode(markCode ?? string.Empty);
        if (string.IsNullOrWhiteSpace(inn) || string.IsNullOrWhiteSpace(code))
            return Result.Failure("ИНН и код марки обязательны");

        var sGtin = _markParser.CalculateSGtin(code);
        var existMark = await _markCrud.GetAsync(sGtin);

        if (HasCashRegisterSale(existMark))
            return Result.Failure(SoldOnCashRegister);

        var cisInfoResult = await _markCheckTrueApiService.CisesInfo(inn.Trim(), [code]);
        if (cisInfoResult.Status != MarkCheckTrueApiStatuses.Ok)
            return Result.Failure(cisInfoResult.Reason ?? CisInfoUnavailable);

        var cisInfo = cisInfoResult.Data?
            .Select(item => item.CisInfo)
            .FirstOrDefault(info => info != null);

        if (cisInfo is null)
            return Result.Failure(CisInfoUnavailable);

        if (!IsInCirculation(cisInfo))
            return Result.Failure(NotInCirculation);

        if (string.IsNullOrEmpty(existMark.Id))
        {
            await SyncGisMtSoldState(sGtin, false);
            _logger.LogInformation("Марка {Sgtin} возвращена в продажу только в остатках ГИС МТ (нет записи в БД марок)", sGtin);
            return Result.Success();
        }

        existMark.State = MarkState.Stock;
        existMark.TrueApiCisData.Sold = false;

        await _markCrud.AddAsync(existMark);
        await SyncGisMtSoldState(sGtin, false);

        _logger.LogInformation("Марка {Sgtin} возвращена в продажу", sGtin);
        return Result.Success();
    }

    private static bool HasCashRegisterSale(MarkEntity mark)
    {
        return mark.Sales.Any(sale =>
            sale.IsSale
            && (!string.IsNullOrWhiteSpace(sale.Pos)
                || (!string.IsNullOrWhiteSpace(sale.CheckNumber) && sale.CheckNumber != "0")));
    }

    private static bool IsInCirculation(CisInfoData cisInfo)
    {
        return string.Equals(cisInfo.Status, "INTRODUCED", StringComparison.OrdinalIgnoreCase)
            && !cisInfo.MarkWithdraw;
    }

    private static string StateLabel(string state) => state switch
    {
        MarkState.Sold => "Продана",
        MarkState.Returned => "Возвращена",
        _ => "В продаже"
    };
}
