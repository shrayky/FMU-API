using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiApplication.Mark.Models;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Documents;
using FmuApiDomain.Documents.Enums;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Enums;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.ProductGroups;
using FmuApiDomain.ProductGroups.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Models;
using Microsoft.Extensions.Logging;
using Shared.Strings;

namespace FmuApiApplication.Mark;

public class Mark : IMark
{
    private readonly IMarkChecker _markChecker;
    private readonly IMarkStateManager _markStateManager;
    private readonly IGtinCatalogService _gtinCatalogService;
    private readonly IProductGroupResolver _productGroupResolver;
    private readonly ILogger<Mark> _logger;
    private readonly Parameters _configuration;

    public string Code { get; }
    public string SGtin { get; }
    public string Cis { get; }
    public bool CodeIsSgtin { get; }
    public string Barcode { get; }
    public string Gtin { get; }
    public int PrintGroupCode { get; private set; }
    public int AtolItemType { get; private set; }
    public int TrueApiGroupId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public string ErrorDescription { get; private set; } = string.Empty;
    public MarkCheckSource CheckSource { get; private set; } = MarkCheckSource.Undefined;
    
    private TsPiotConnectionSettings _tsPiotConnectionSettings = new();
    
    private bool _useTsPiot = false; 

    private MarkCheckResult _lastCheckResult = MarkCheckResult.Empty();

    private bool _soldStateNeedsReset;

    public Mark(
        string markCode,
        IMarkParser markParser,
        IMarkChecker markChecker,
        IMarkStateManager markStateManager,
        IGtinCatalogService gtinCatalogService,
        IProductGroupResolver productGroupResolver,
        IParametersService parametersService,
        ILogger<Mark> logger)
    {
        _markChecker = markChecker;
        _markStateManager = markStateManager;
        _gtinCatalogService = gtinCatalogService;
        _productGroupResolver = productGroupResolver;
        _logger = logger;
            
        _configuration = parametersService.Current();
        
        var isMarkDecoded = StringHelpers.IsDigitString(markCode.Substring(0, 14));
     
        if (!isMarkDecoded)
            markCode = markParser.EncodeMark(markCode);

        Code = markParser.ParseCode(markCode);
        SGtin = markParser.CalculateSGtin(Code);
        Cis = markParser.CalculateCis(Code);
        CodeIsSgtin = (SGtin == Code);
        Barcode = markParser.CalculateBarcode(SGtin);
        Gtin = GtinCalculator.FromSgtin(SGtin);

        _logger.LogInformation(
            "Создан объект марки: Code={Code}, SGtin={SGtin}, CodeIsSGtin={CodeIsSgtin}, Barcode={Barcode}",
            Code, SGtin, CodeIsSgtin, Barcode);
    }

    public async Task<Result<FmuAnswer>> PerformCheckAsync(OperationType operation)
    {
        _logger.LogInformation("Начало проверки марки {Code}", Code);

        var currentStateTask = _markStateManager.Information(SGtin);
        var primaryCheck = _useTsPiot
            ? _markChecker.TsPiotCheck(Code, _tsPiotConnectionSettings)
            : _markChecker.OnlineCheck(Code, SGtin, CodeIsSgtin, PrintGroupCode);

        List<string> checkErrors = [];

        _lastCheckResult = await primaryCheck;
        var accepted = await ApplyCheckResult(operation, currentStateTask, checkErrors);

        if (!accepted)
        {
            _lastCheckResult = await _markChecker.OfflineCheck(Cis, PrintGroupCode, TrueApiGroupId);
            accepted = await ApplyCheckResult(operation, currentStateTask, checkErrors);
        }

        if (!accepted)
        {
            var currentState = await currentStateTask;
            _lastCheckResult = _markChecker.FmuApiDatabaseCheck(SGtin, currentState);
            accepted = await ApplyCheckResult(operation, currentStateTask, checkErrors);
        }

        if (accepted || checkErrors.Count == 0)
            return CheckedAnswer();

        return Result.Failure<FmuAnswer>($"Проверка марки {Code} не удалась по причине: {string.Join(", ", checkErrors)}");
    }

    private async Task<bool> ApplyCheckResult(
        OperationType operation,
        Task<MarkEntity> currentStateTask,
        List<string> checkErrors)
    {
        _soldStateNeedsReset = false;

        if (!_lastCheckResult.IsSuccess)
        {
            checkErrors.Add(_lastCheckResult.ErrorDescription);
            return false;
        }

        if (!_lastCheckResult.HasTrueApiAnswer())
            return false;

        var currentState = await currentStateTask;

        if (currentState.IsSold)
            _lastCheckResult.TrueMarkData.Codes.ForEach(code => code.Sold = true);

        if (_lastCheckResult.MarkInformation.State != currentState.State)
            _lastCheckResult.MarkInformation.State = currentState.State;

        if (!string.IsNullOrEmpty(_lastCheckResult.TrueMarkData.Inst) && !_lastCheckResult.FmuAnswer.OfflineRegime)
            _lastCheckResult.FmuAnswer.OfflineRegime = true;

        if (_lastCheckResult.FmuAnswer.OfflineRegime)
        {
            await ApplyGisMtExpireDateIfMissing();

            // ЛМ ЧЗ отдаёт smp для всех групп: убираем его там, где проверка ЕМЦ отключена
            ClearSmpForGroupsWithoutCheck();
        }

        var validationResult = await ValidateMarkData(operation);

        if (validationResult.IsFailure)
        {
            _lastCheckResult.UpdateErrorDescription(validationResult.Error);
            ErrorDescription = _lastCheckResult.FmuAnswer.Error;
            _lastCheckResult.SetUnsuccess();

            _logger.LogWarning("При проверки данных для марки {Code} обнаружены ошибки: {Error}",
                               Code,
                               validationResult.Error);
        }

        _lastCheckResult.FmuAnswer.PrintGroupCode = PrintGroupCode;
        _lastCheckResult.FmuAnswer.ShouldHaveExpireDate = ResolveShouldHaveExpireDate();

        if (validationResult.IsSuccess && _soldStateNeedsReset)
        {
            _logger.LogInformation("Марка {Code}: остаток количества есть, сбрасываю состояние sold на stock", Code);

            await _markStateManager.UpdateMarkState(SGtin, MarkState.Stock);
            _soldStateNeedsReset = false;
        }

        if (!_lastCheckResult.FmuAnswer.Offline)
            await _markStateManager.Save(SGtin, _lastCheckResult.TrueMarkData);

        if (!_lastCheckResult.FmuAnswer.Offline && !_lastCheckResult.FmuAnswer.OfflineRegime)
            await SaveGtinCatalogAsync();

        checkErrors.Clear();
        return true;
    }

    private Result<FmuAnswer> CheckedAnswer()
    {
        var answer = _lastCheckResult.FmuAnswer;
        CheckSource = ResolveCheckSource(answer);

        if (CheckSource == MarkCheckSource.LocalModule)
        {
            if (_useTsPiot)
                _logger.LogInformation("Проверка марки {mark} выполнена через ТС ПИоТ в локальном модуле честного знака.", Code);
            else
                _logger.LogInformation("Проверка марки {mark} выполнена через локальный модуль честного знака.", Code);
        }

        if (CheckSource == MarkCheckSource.Database)
            _logger.LogInformation("Проверка марки {mark} выполнена через базу данных fmu-api.", Code);

        if (CheckSource == MarkCheckSource.OnlineXApiKey)
            _logger.LogInformation("Проверка марки {mark} выполнена в онлайне через xapikey.", Code);

        if (CheckSource == MarkCheckSource.OnlineTsPiot)
            _logger.LogInformation("Проверка марки {mark} выполнена в онлайне через ТС ПИоТ.", Code);

        return Result.Success(answer);
    }

    public void SetTsPiotSettings(TsPiotConnectionSettings tsPiotConnectionSettings)
    {
        _useTsPiot = true;
        _tsPiotConnectionSettings = tsPiotConnectionSettings;
        
        if (_tsPiotConnectionSettings.Host.StartsWith("http://"))
            _tsPiotConnectionSettings.Host = _tsPiotConnectionSettings.Host.Replace("http://", "https://");

        if (!_tsPiotConnectionSettings.Host.StartsWith("https://"))
            _tsPiotConnectionSettings.Host = $"https://{_tsPiotConnectionSettings.Host}";
    }

    public async Task<Result> ValidateMarkData(OperationType operation)
    {
        var trueMarkData = _lastCheckResult.TrueMarkData;
        var markData = trueMarkData.MarkData();
        var markDbInfo = _lastCheckResult.MarkInformation;
        var markError = string.Empty;
        List<string> validationErrors = [];

        if (operation == OperationType.ReturnSale)
        {
            if (!trueMarkData.AllMarksIsSold() && markDbInfo.State == MarkState.Sold)
                return Result.Failure("Вернуть можно только проданные марки");
        }
        else
        {
            if (!markData.IsTracking && !markData.IsOwner)
            {
                markData.IsOwner = true;
            }
            
            // Проверка владельца
            if (_configuration.SaleControlConfig.CheckIsOwnerField 
                && !markData.IsOwner)
            {
                markData.Valid = false;
                validationErrors.Add("Нельзя продавать чужую марку!");
            }

            // Проверка срока годности
            if (trueMarkData.AllMarksIsExpire())
                validationErrors.Add($"Срок годности истек {markData.DaysExpired} дней назад");

            // Проверка продажи. Весовой товар (в том числе разливное пиво) продаётся частями, пока остаётся количество.
            if (trueMarkData.AllMarksIsSold() || markDbInfo.State == MarkState.Sold)
            {
                if (await HasRemainingVolume(markData, markDbInfo))
                {
                    trueMarkData.Codes.ForEach(code => code.Sold = false);

                    if (markDbInfo.State == MarkState.Sold)
                    {
                        markDbInfo.State = MarkState.Stock;
                        _soldStateNeedsReset = true;
                    }

                    markDbInfo.TrueApiCisData.Sold = false;

                    _logger.LogInformation("Марка {Code}: в товаре осталось количество, продажа разрешена", Code);
                }
                else
                {
                    validationErrors.Add("Марка продана");
                }
            }

            // Проверка продажи возвращенного товара
            if (_lastCheckResult.MarkInformation.State == MarkState.Returned &&
                _configuration.SaleControlConfig.BanSalesReturnedWares)
            {
                _lastCheckResult.FmuAnswer.Truemark_response.MarkCodeAsSaled();

                validationErrors.Add("Продажа возвращенного покупателем товара запрещена!");
            }

            // Проверка в обороте ли марка в обороте
            if (trueMarkData.AllMarkIsNotRealizable())
                validationErrors.Add("Марка не в обороте");

            // Сброс ошибок верификации, для указанных в настройках групп
            if (!ResetErrorFields())
                markError = string.Join(Environment.NewLine, validationErrors);
        }

        return !string.IsNullOrEmpty(markError) ? Result.Failure(markError) : Result.Success();
    }

    public void SetPrintGroupCode(int printGroupCode)
    {
        PrintGroupCode = printGroupCode;
        _logger.LogInformation("Установлен код группы печати {PrintGroupCode} для марки {Code}",
            PrintGroupCode, Code);
    }

    public void SetPositionData(int itemType, string productName, int trueApiGroupId)
    {
        AtolItemType = itemType;
        ProductName = productName ?? string.Empty;
        TrueApiGroupId = trueApiGroupId;
    }

    public async Task<CheckMarksDataTrueApi> TrueApiData()
    {
        if (_lastCheckResult.TrueMarkData.Codes.Count > 0)
            return _lastCheckResult.TrueMarkData;

        var markInfo = await _markStateManager.Information(SGtin);

        if (!markInfo.HaveTrueApiAnswer)
            return _lastCheckResult.TrueMarkData;

        markInfo.TrueApiCisData.Sold = markInfo.IsSold;

        return new CheckMarksDataTrueApi
        {
            Code = markInfo.TrueApiAnswerProperties.Code,
            Description = markInfo.TrueApiAnswerProperties.Description,
            ReqId = markInfo.TrueApiAnswerProperties.ReqId,
            ReqTimestamp = markInfo.TrueApiAnswerProperties.ReqTimestamp,
            Codes = [markInfo.TrueApiCisData]
        };

    }

    public FmuApiDomain.Mark.Entities.MarkEntity DatabaseState()
    {
        return _lastCheckResult.MarkInformation;
    }

    public FmuAnswer MarkDataAfterCheck()
    {
        return _lastCheckResult.FmuAnswer;
    }

    private async Task ApplyGisMtExpireDateIfMissing()
    {
        var markData = _lastCheckResult.TrueMarkData.MarkData();
        if (markData.ExpireDate.HasValue)
            return;

        var expireDate = await _markStateManager.ExpireDateFromGisMtStock(SGtin);
        if (!expireDate.HasValue)
            return;

        markData.ExpireDate = expireDate;
        _logger.LogInformation(
            "Срок годности марки {Code} подставлен из остатков ГИС МТ: {ExpireDate}",
            Code,
            expireDate);
    }

    private void ClearSmpForGroupsWithoutCheck()
    {
        foreach (var code in _lastCheckResult.TrueMarkData.Codes)
        {
            if (code.Smp is null)
                continue;

            var groupId = code.GroupIds is { Count: > 0 }
                ? code.GroupIds[0]
                : TrueApiGroupId;

            if (groupId <= 0 && AtolItemType <= 0)
                continue;

            if (_productGroupResolver.ShouldCheckSmp(AtolItemType, groupId))
                continue;

            _logger.LogInformation(
                "Марка {Code}: smp убран из ответа локального модуля, для группы {GroupId} проверка ЕМЦ отключена",
                Code,
                groupId);

            code.Smp = null;
        }
    }

    private bool ResolveShouldHaveExpireDate()
    {
        var groupId = TrueApiGroupId > 0
            ? TrueApiGroupId
            : _lastCheckResult.TrueMarkData.MarkData().GroupIds?.FirstOrDefault() ?? 0;

        return _productGroupResolver.ShouldHaveExpireDate(AtolItemType, groupId);
    }

    private async Task SaveGtinCatalogAsync()
    {
        var markData = _lastCheckResult.TrueMarkData.MarkData();
        var groupId = markData.GroupIds?.FirstOrDefault() ?? 0;
        var gtin = GtinCalculator.FromSgtin(SGtin);

        if (string.IsNullOrWhiteSpace(gtin))
            gtin = markData.Gtin;

        await _gtinCatalogService.SaveFromOnlineCheck(gtin, groupId);
    }

    private async Task<bool> HasRemainingVolume(CodeDataTrueApi markData, MarkEntity markDbInfo)
    {
        if (_lastCheckResult.TrueMarkData.Codes.Count != 1)
            return false;

        var innerUnitCount = markData.InnerUnitCount
            ?? markDbInfo.TrueApiCisData.InnerUnitCount
            ?? 0;

        var soldUnitCount = markData.SoldUnitCount
            ?? markDbInfo.TrueApiCisData.SoldUnitCount;

        if (innerUnitCount > 0)
            return innerUnitCount - (soldUnitCount ?? SoldVolume(markDbInfo)) > 0;

        // Объёма нет в данных марки. Для разливного пива пробуем карточку крана Frontol.
        if (AtolItemType != AtolToTrueApiGroupMap.DraftBeerAtolCode)
            return false;

        innerUnitCount = await _markStateManager.KegVolume(SGtin);

        if (innerUnitCount <= 0)
        {
            // Ёмкость кеги неизвестна: запрещать продажу нельзя, иначе разливное пиво блокируется навсегда.
            _logger.LogWarning("Ёмкость кеги для марки {Code} неизвестна, марка считается доступной для продажи", Code);
            return true;
        }

        return innerUnitCount - (soldUnitCount ?? SoldVolume(markDbInfo)) > 0;
    }

    private static int SoldVolume(MarkEntity markEntity)
    {
        var volume = markEntity.Sales.Sum(sale => sale.IsSale ? sale.Quantity : -sale.Quantity);

        return Math.Max(0, (int)Math.Round(volume));
    }

    private MarkCheckSource ResolveCheckSource(FmuAnswer answer)
    {
        if (answer.OfflineRegime)
            return MarkCheckSource.LocalModule;

        if (answer.Offline)
            return MarkCheckSource.Database;

        return _useTsPiot ? MarkCheckSource.OnlineTsPiot : MarkCheckSource.OnlineXApiKey;
    }

    private bool ResetErrorFields()
    {
        var ignoredGroups = _configuration.SaleControlConfig.IgnoreVerificationErrorForTrueApiGroups;

        if (string.IsNullOrEmpty(ignoredGroups))
            return false;

        var markData = _lastCheckResult.TrueMarkData.MarkData();

        if (markData.Empty)
            return false;

        var groupIsIgnored = markData.InGroup(ignoredGroups);

        // Off-line проверка не всегда возвращает коды групп марки: группу товара берём из базы (каталог GTIN).
        if (!groupIsIgnored && markData.GroupIds is null or { Count: 0 })
            groupIsIgnored = TrueApiGroupList.Contains(ignoredGroups, TrueApiGroupId);

        if (!groupIsIgnored)
            return false;

        _logger.LogInformation("Марка {Code}: ошибки проверки Честного знака игнорируются для товарной группы {GroupId}",
            Code,
            markData.GroupIds?.FirstOrDefault() ?? TrueApiGroupId);

        markData.ResetErrorFields(false);
        return true;
    }

}
