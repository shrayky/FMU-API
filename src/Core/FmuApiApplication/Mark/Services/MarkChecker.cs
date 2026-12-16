using CSharpFunctionalExtensions;
using FmuApiApplication.Mark.Interfaces;
using FmuApiApplication.Mark.Models;
using FmuApiDomain.Configuration;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Documents;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Models;
using FmuApiDomain.Mark.Entities;
using FmuApiDomain.Mark.Enums;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApi.MarkData;
using FmuApiDomain.TrueApi.MarkData.Check;
using FmuApiDomain.TsPiot.Interfaces;
using FmuApiDomain.TsPiot.Models;
using LocalModuleIntegration.Interfaces;
using Microsoft.Extensions.Logging;

namespace FmuApiApplication.Mark.Services
{
    public class MarkChecker : IMarkChecker
    {
        private readonly ILogger<MarkChecker> _logger;
        private readonly IOnLineMarkCheckService _onlineMarkCHeck;
        private readonly ILocalModuleService _localModuleService;
        private readonly IApplicationState _applicationState;
        private readonly ITsPiotService _tsPiotService;

        private readonly Parameters _configuration;

        public MarkChecker(ILogger<MarkChecker> logger,
            IParametersService parametersService,
            IOnLineMarkCheckService onlineMarkCheck,
            IApplicationState applicationState,
            ILocalModuleService localModuleService,
            ITsPiotService tsPiotService)
        {
            _logger = logger;
            _onlineMarkCHeck = onlineMarkCheck;
            _configuration = parametersService.Current();
            _applicationState = applicationState;
            _localModuleService = localModuleService;
            _tsPiotService = tsPiotService;
        }

        public MarkCheckResult FmuApiDatabaseCheck(string sgtin, MarkEntity markInfo)
        {
            _logger.LogInformation("Начало database проверки марки {Sgtin}", sgtin);

            if (!_configuration.Database.DatabaseCheckIsEnabled)
            {
                _logger.LogInformation("Database проверка отключена");
                return MarkCheckResult.Success(new(), new(), new());
            }

            if (!markInfo.HaveTrueApiAnswer)
            {
                _logger.LogInformation("Нет данных TrueApi для марки {Sgtin}", sgtin);
                return MarkCheckResult.Success(new(), markInfo, new());
            }

            var trueMarkData = CreateTrueMarkDataFromInfo(markInfo);
            var fmuAnswer = CreateFmuAnswer(trueMarkData);

            fmuAnswer.Offline = true;

            return MarkCheckResult.Success(trueMarkData, markInfo, fmuAnswer);
        }

        public async Task<MarkCheckResult> OnlineCheck(string code, string sgtin, bool codeIsSgtin, int printGroupCode)
        {
            _logger.LogInformation("Начало online проверки марки {Code}", code);

            if (!ValidateOnlineCheckPossibility(codeIsSgtin))
                return MarkCheckResult.Failure("Онлайн проверка по неполному коду невозможна!");

            if (!_applicationState.IsOnline())
                return MarkCheckResult.Failure("Нет интернета");

            if (_applicationState.WithoutOnlineCheck())
                return MarkCheckResult.Failure("Онлайн проверка отключена");

            Result<CheckMarksDataTrueApi> trueMarkCheckResult;

            try
            {
                var checkMarksRequestData = new CheckMarksRequestData(code);
                trueMarkCheckResult = await _onlineMarkCHeck.RequestMarkState(checkMarksRequestData, printGroupCode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при online проверке марки {Code}", code);
                return MarkCheckResult.Failure($"Ошибка online проверки: {ex.Message}");
            }

            if (trueMarkCheckResult.IsFailure)
            {
                _logger.LogWarning("Ошибка проверки марки {Code}: {Error}", code, trueMarkCheckResult.Error);
                return MarkCheckResult.Failure(trueMarkCheckResult.Error);
            }

            var markData = trueMarkCheckResult.Value.MarkData();
            if (markData.Empty)
            {
                return MarkCheckResult.Failure($"Пустой результат проверки по коду марки {code}");
            }

            var result = MarkCheckResult.FromCheck(trueMarkCheckResult);

            var markInfo = new MarkEntity()
            {
                MarkId = sgtin,
                State = markData.Sold ? MarkState.Sold : MarkState.Stock,
                TrueApiCisData = markData,
                TrueApiAnswerProperties = new()
                {
                    Code = trueMarkCheckResult.Value.Code,
                    Description = trueMarkCheckResult.Value.Description,
                    ReqId = trueMarkCheckResult.Value.ReqId,
                    ReqTimestamp = trueMarkCheckResult.Value.ReqTimestamp
                }
            };

            result.SetMarkInformation(markInfo);

            return result;
        }

        private bool ValidateOnlineCheckPossibility(bool codeIsSgtin)
        {
            return !codeIsSgtin || _applicationState.IsOnline();
        }

        private static CheckMarksDataTrueApi CreateTrueMarkDataFromInfo(FmuApiDomain.Mark.Entities.MarkEntity markInfo)
        {
            markInfo.TrueApiCisData.Sold = markInfo.IsSold;

            return new CheckMarksDataTrueApi
            {
                Code = markInfo.TrueApiAnswerProperties.Code,
                Description = markInfo.TrueApiAnswerProperties.Description,
                ReqId = markInfo.TrueApiAnswerProperties.ReqId,
                ReqTimestamp = markInfo.TrueApiAnswerProperties.ReqTimestamp,
                Codes = new List<CodeDataTrueApi> { markInfo.TrueApiCisData }
            };
        }

        private static FmuAnswer CreateFmuAnswer(CheckMarksDataTrueApi trueMarkData)
        {
            return new FmuAnswer
            {
                Code = 0,
                Error = "Данные получены в offline режиме",
                Truemark_response = trueMarkData
            };
        }

        public async Task<MarkCheckResult> OfflineCheck(string cis, int organizationId, int trueApiGroupId)
        {
            _logger.LogWarning("Производится проверка марки {сis} в локальном модуле", cis);

            var xApiKey = _configuration.OrganisationConfig.XapiKey(organizationId);

            var connection = _configuration.OrganisationConfig.LocalModuleConnection(organizationId);

            if (!connection.Enable)
                return MarkCheckResult.Failure($"Локальный модуль отключен для организации с кодом {organizationId}, off-line проверка {cis} невозможна.");

            var lmState = _applicationState.OrganizationLocalModuleStatus(organizationId);

            if (lmState != LocalModuleStatus.Ready)
                return MarkCheckResult.Failure($"Локальный модуль для организации с кодом {organizationId} находится в состоянии {lmState}, off-line проверка {cis} невозможна.");

            int? productGroupId = trueApiGroupId > 0 ? trueApiGroupId : null;
            if (!productGroupId.HasValue)
                _logger.LogWarning("Для марки {Cis} не определён код товарной группы Честного знака, запрос в ЛМ уйдёт без pg", cis);

            Result<CheckMarksDataTrueApi> trueMarkCheckResult;

            var tsPiotCredential = _applicationState.LocalModuleTsPiotCredential(organizationId);

            LocalModuleCheckAuthorization? authorization = null;

            if (tsPiotCredential != null)
            {
                authorization = new LocalModuleCheckAuthorization(tsPiotCredential.Token, tsPiotCredential.FiscalDriveNumber);

                _logger.LogInformation("Проверка марки {Cis} в ЛМ выполняется с токеном ТС ПИоТ, ФН {FiscalDriveNumber}", cis, tsPiotCredential.FiscalDriveNumber);
            }

            try
            {
                trueMarkCheckResult = await _localModuleService.OutCheckAsync(connection, cis, xApiKey, productGroupId, authorization);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при off-line проверке марки {Code}", cis);
                return MarkCheckResult.Failure($"Ошибка off-line проверки: {ex.Message}");
            }

            if (trueMarkCheckResult.IsFailure)
            {
                _logger.LogWarning("Ошибка проверки марки {Code}: {Error}", cis, trueMarkCheckResult.Error);
                return MarkCheckResult.Failure(trueMarkCheckResult.Error);
            }

            var markData = trueMarkCheckResult.Value.MarkData();

            if (markData.Empty)
                return MarkCheckResult.Failure($"Пустой результат оффлайн проверки по коду марки {cis}");

            markData.Found = true;
            markData.Valid = true;
            markData.Utilised = true;
            markData.IsOwner = true;
            markData.Verified = true;
            markData.Realizable = true;

            var result = MarkCheckResult.FromCheck(trueMarkCheckResult);

            result.FmuAnswer.OfflineRegime = true;

            var markInfo = new MarkEntity()
            {
                MarkId = cis,
                State = markData.Sold ? MarkState.Sold : MarkState.Stock,
                TrueApiCisData = markData,
                TrueApiAnswerProperties = new()
                {
                    Code = trueMarkCheckResult.Value.Code,
                    Description = trueMarkCheckResult.Value.Description,
                    ReqId = trueMarkCheckResult.Value.ReqId,
                    ReqTimestamp = trueMarkCheckResult.Value.ReqTimestamp,
                    Inst = trueMarkCheckResult.Value.Inst ?? "",
                    Version = trueMarkCheckResult.Value.Version ?? ""
                },
            };

            result.TrueMarkData.ReqId = BuildReqIdWithLocalModuleInfo(
                trueMarkCheckResult.Value.ReqId,
                trueMarkCheckResult.Value.Inst,
                trueMarkCheckResult.Value.Version);

            result.SetMarkInformation(markInfo);

            return result;
        }

        public async Task<MarkCheckResult> TsPiotCheck(string mark, TsPiotConnectionSettings connectionSettings)
        {
            Result<CheckMarksDataTrueApi> trueMarkCheckResult;

            try
            {
                trueMarkCheckResult = await _tsPiotService.Check(mark, connectionSettings);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке марки {Code} в ТС ПИоТ", mark);
                return MarkCheckResult.Failure($"Ошибка проверки марки в ТС ПИоТ: {ex.Message}");
            }

            var tsPiotCheck = MarkCheckResult.FromCheck(trueMarkCheckResult);

            if (!trueMarkCheckResult.IsSuccess || trueMarkCheckResult.Value.Codes.Count == 0)
            {
                return tsPiotCheck;
            }

            var markData = trueMarkCheckResult.Value.Codes[0];

            if (!string.IsNullOrEmpty(trueMarkCheckResult.Value.Inst))
            {
                markData.Found = true;
                markData.Valid = true;
                markData.Utilised = true;
                markData.IsOwner = true;
                markData.Verified = true;
                markData.Realizable = true;
            }

            var markInfo = new MarkEntity()
            {
                MarkId = mark,
                State = markData.Sold ? MarkState.Sold : MarkState.Stock,
                TrueApiCisData = markData,
                TrueApiAnswerProperties = new()
                {
                    Code = trueMarkCheckResult.Value.Code,
                    Description = trueMarkCheckResult.Value.Description,
                    ReqId = trueMarkCheckResult.Value.ReqId,
                    ReqTimestamp = trueMarkCheckResult.Value.ReqTimestamp,
                    Inst = trueMarkCheckResult.Value.Inst ?? "",
                    Version = trueMarkCheckResult.Value.Version ?? ""
                }
            };
            
            tsPiotCheck.SetMarkInformation(markInfo);

            return tsPiotCheck;
        }

        private string BuildReqIdWithLocalModuleInfo(string reqId, string? inst, string? version)
        {
            if (!_configuration.SaleControlConfig.SendLocalModuleInformationalInRequestId)
                return reqId;

            if (string.IsNullOrEmpty(inst) && string.IsNullOrEmpty(version))
                return reqId;

            return $"{reqId}&Inst={inst}&Ver={version}";
        }
    }
}
