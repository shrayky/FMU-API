using CSharpFunctionalExtensions;
using FmuApiDomain.Attributes;
using FmuApiDomain.Configuration.Interfaces;
using FmuApiDomain.Documents;
using FmuApiDomain.PacketTrapper.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FmuPacketTrapper.Services;

[AutoRegisterService(ServiceLifetime.Scoped)]
public class FmuPacketTrapper : IFmuPacketTrapper
{
    private readonly ILogger<FmuPacketTrapper> _logger;
    private readonly IParametersService _appParameters;

    private readonly string _folderPath = string.Empty;
    private readonly bool _saveDocument = false;

    public FmuPacketTrapper(ILogger<FmuPacketTrapper> logger, IParametersService appParameters)
    {
        _logger = logger;
        _appParameters = appParameters;

        var appSettings = _appParameters.Current();
        _folderPath = appSettings.SaleControlConfig.MarkCheckResultSave.Directory;
        _saveDocument = appSettings.SaleControlConfig.MarkCheckResultSave.Enable;
    }

    public async Task<Result<string>> SaveCheckResultForCashRegister(RequestDocument requestDocument, FmuAnswer fmuAnswer)
    {
        if (!_saveDocument)
            return Result.Success("");

        if (fmuAnswer.Truemark_response.Codes.Count == 0)
        {
            var err = "FmuPacketTrapper - нечего сохранять для ккт - пустой ответ от fmuapi";
            _logger.LogError(err);
            return Result.Failure<string>(err);
        }

        var position = requestDocument.Positions.FirstOrDefault();

        if (position == null)
        {
            var err = "FmuPacketTrapper - нечего сохранять для ккт - пустой запрос от КПО";
            _logger.LogError(err);
            return Result.Failure<string>(err);
        }

        var markCode = position.Marking_codes.FirstOrDefault();

        if (markCode == null)
        {
            var err = "FmuPacketTrapper - нечего сохранять для ккт - пустой запрос от КПО";
            _logger.LogError(err);
            return Result.Failure<string>(err);
        }

        var checkResult = $"{fmuAnswer.Truemark_response.ReqId} {fmuAnswer.Truemark_response.ReqTimestamp}";

        return await SaveResultToFile(checkResult, SanitizeMarkFileName(markCode));
    }

    private async Task<Result<string>> SaveResultToFile(string checkResult, string markFileName)
    {
        string fileName;

        try
        {
            if (!Directory.Exists(_folderPath))
                Directory.CreateDirectory(_folderPath);

            if (!Directory.Exists(_folderPath))
            {
                var err = "FmuPacketTrapper - не сущестаует каталог для выгрузки результатов проверки в файл\"";
                _logger.LogError(err);
                return Result.Failure<string>(err);
            }

            fileName = Path.Combine(_folderPath, string.Concat(markFileName, ".txt"));

            StreamWriter file = new(fileName, false);
            await file.WriteAsync(checkResult);
            file.Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            return Result.Failure<string>(ex.Message);
        }

        return Result.Success(fileName);
    }

    private static string SanitizeMarkFileName(string markCode)
        => markCode.Replace('/', '_').Replace('\\', '_');
}
