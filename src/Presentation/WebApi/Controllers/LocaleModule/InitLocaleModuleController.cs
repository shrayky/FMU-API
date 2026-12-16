using FmuApiDomain.LocalModule.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers.LocaleModule;

[Route("api/lm/init")]
[ApiController]
[ApiExplorerSettings(GroupName = "Locale module")]
public class InitLocaleModuleController(
    ILogger<InitLocaleModuleController> logger,
    ILocalModuleInitService localModuleInitService) : ControllerBase
{
    private readonly ILogger<InitLocaleModuleController> _logger = logger;
    private readonly ILocalModuleInitService _localModuleInitService = localModuleInitService;

    [HttpPost("{organizationId}")]
    public async Task<IActionResult> Initialize(int organizationId)
    {
        _logger.LogInformation("Начало инициализации ЛМ для организации {OrganizationId}", organizationId);

        var result = await _localModuleInitService.Initialize(organizationId);

        if (result.IsSuccess)
            return Ok();

        if (result.Error.Contains("не найдена", StringComparison.OrdinalIgnoreCase))
            return NotFound();

        if (result.Error.Contains("инициализирован ТС ПИоТ", StringComparison.Ordinal))
        {
            return Conflict(new
            {
                success = false,
                message = result.Error
            });
        }

        return BadRequest(new
        {
            success = false,
            message = result.Error
        });
    }
}
