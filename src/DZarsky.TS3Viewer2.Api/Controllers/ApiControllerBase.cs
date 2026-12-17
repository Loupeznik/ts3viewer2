using System.Security.Claims;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.General;
using DZarsky.TS3Viewer2.Domain.Users.Models;
using Microsoft.AspNetCore.Mvc;

namespace DZarsky.TS3Viewer2.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected const string BaseUrl = "api/v1";

    protected ApiCaller Caller => new(
        User.FindFirstValue(ClaimTypes.Role) ?? ApiRole.None,
        User.FindAll(CustomClaims.Permissions)
            .Select(claim => Enum.TryParse<Permission>(claim.Value, out var permission) ? permission : (Permission?)null)
            .OfType<Permission>()
            .ToHashSet());

    protected ActionResult<TResult> ApiResultToActionResult<TResult>(IApiResult<TResult> result) where TResult : class =>
        result.IsSuccess ? Ok(result.Result) : GetErrorResponse(result);

    protected ActionResult ApiResultToActionResult(IApiResult result) =>
        result.IsSuccess ? Ok() : GetErrorResponse(result);

    private ObjectResult GetErrorResponse(IApiResult result)
    {
        var statusCode = result.ReasonCode switch
        {
            ReasonCodes.NullArgumentException or ReasonCodes.InvalidArgument => StatusCodes.Status400BadRequest,
            ReasonCodes.Unauthorized => StatusCodes.Status401Unauthorized,
            ReasonCodes.Forbidden => StatusCodes.Status403Forbidden,
            ReasonCodes.NotFound => StatusCodes.Status404NotFound,
            ReasonCodes.Conflict => StatusCodes.Status409Conflict,
            ReasonCodes.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ReasonCodes.ExternalServerError => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status500InternalServerError
        };

        return Problem(detail: result.Message, statusCode: statusCode, title: result.ReasonCode);
    }
}
