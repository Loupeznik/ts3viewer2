using DZarsky.TS3Viewer2.Api.Common;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.Dto;
using DZarsky.TS3Viewer2.Domain.Users.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DZarsky.TS3Viewer2.Api.Controllers;

[Route($"{BaseUrl}/users")]
public sealed class UserController : ApiControllerBase
{
    private readonly IUserService _userService;
    private readonly TokenProvider _tokenProvider;

    public UserController(IUserService userService, TokenProvider tokenProvider)
    {
        _userService = userService;
        _tokenProvider = tokenProvider;
    }

    /// <summary>
    /// Sends a one-time registration code to the connected TeamSpeak client with the given unique ID
    /// </summary>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [HttpPost("registration/code")]
    [Authorize(Policy = EndpointPolicyConstants.AppAuthorizationPolicy)]
    [EnableRateLimiting(EndpointPolicyConstants.RegistrationRateLimitPolicy)]
    public async Task<ActionResult> RequestRegistrationCode([FromBody] RegistrationCodeRequestDto request) =>
        ApiResultToActionResult(await _userService.RequestRegistrationCode(request.Login));

    /// <summary>
    /// Creates a user. The app registers with a verification code, user admins create users directly.
    /// </summary>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [HttpPost]
    [Authorize(Policy = EndpointPolicyConstants.AppAuthorizationPolicy)]
    [EnableRateLimiting(EndpointPolicyConstants.RegistrationRateLimitPolicy)]
    public async Task<ActionResult> AddUser([FromBody] UserDto user) =>
        ApiResultToActionResult(await _userService.AddUser(user, Caller));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [HttpGet]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ApiUserAdminPolicy)]
    public async Task<ActionResult<List<UserInfoDto>>> GetUsers([FromQuery] bool? onlyActive = true) =>
        ApiResultToActionResult(await _userService.GetUsers(onlyActive.GetValueOrDefault()));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpPut("{userId:int}")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ApiUserAdminPolicy)]
    public async Task<ActionResult<UserInfoDto>> UpdateUser(int userId, [FromBody] UserInfoDto user) =>
        ApiResultToActionResult(await _userService.UpdateUser(userId, user, Caller));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpDelete("{userId:int}")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ApiUserAdminPolicy)]
    public async Task<ActionResult> DeleteUser(int userId) =>
        ApiResultToActionResult(await _userService.DeleteUser(userId, Caller));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [HttpPost("auth/token")]
    [AllowAnonymous]
    [EnableRateLimiting(EndpointPolicyConstants.AuthRateLimitPolicy)]
    public async Task<ActionResult<TokenResult>> GetToken([FromBody] UserDto credentials)
    {
        var validation = await _userService.ValidateCredentials(credentials);

        if (!validation.IsValid)
        {
            return Problem(title: "Login failed", detail: "Invalid login or password", statusCode: StatusCodes.Status401Unauthorized);
        }

        var permissions = validation.User!.Roles.Select(x => x.Permission.ToString()).ToArray();

        return Ok(_tokenProvider.GenerateToken(validation.User.Login!, validation.User.Type.ToString(), permissions));
    }
}
