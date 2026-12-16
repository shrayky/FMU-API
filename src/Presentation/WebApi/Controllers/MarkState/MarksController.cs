using FmuApiApplication.Mark.Services;
using FmuApiDomain.Mark.Interfaces;
using FmuApiDomain.Mark.Models;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers.MarkState;

[Route("api/marks")]
[ApiController]
[ApiExplorerSettings(GroupName = "Marks")]
public class MarksController(
    IMarksListService marksListService,
    IMarkStateManager markStateManager) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMarks([FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var result = await marksListService.List(search ?? string.Empty, page, pageSize);
        if (result.IsFailure)
            return MapListError(result.Error);

        return Ok(result.Value);
    }

    [HttpGet("checks")]
    public async Task<IActionResult> CheckInformation([FromQuery] string id)
    {
        var result = await marksListService.CheckInformation(id);
        if (result.IsFailure)
            return MapListError(result.Error);

        return Ok(result.Value);
    }

    [HttpGet("local-status")]
    public async Task<IActionResult> LocalStatus([FromQuery] string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return BadRequest("Параметр code обязателен");

        var status = await markStateManager.LocalStatus(code);
        return Ok(status);
    }

    [HttpPost("return-to-sale")]
    public async Task<IActionResult> ReturnToSale([FromBody] MarkReturnToSaleRequest request)
    {
        if (request is null)
            return BadRequest("Тело запроса обязательно");

        var result = await markStateManager.ReturnToSale(request.Inn, request.MarkCode);
        if (result.IsFailure)
            return BadRequest(result.Error);

        return Ok();
    }

    private IActionResult MapListError(string error) => error switch
    {
        MarksListService.DatabaseDisabled or MarksListService.DatabaseUnavailable => BadRequest(error),
        MarksListService.CheckNotFound => NotFound(error),
        _ => StatusCode(500, error)
    };
}
