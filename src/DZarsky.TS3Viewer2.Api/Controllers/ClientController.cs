using DZarsky.TS3Viewer2.Api.Common;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DZarsky.TS3Viewer2.Api.Controllers;

[Route($"{BaseUrl}/server/clients")]
public class ClientController : ApiControllerBase
{
    private readonly ITeamSpeakClientService _clientService;

    public ClientController(ITeamSpeakClientService clientService) => _clientService = clientService;

    [ProducesResponseType(StatusCodes.Status200OK)]
    [HttpGet]
    [Authorize(Policy = EndpointPolicyConstants.AppAuthorizationPolicy)]
    public async Task<ActionResult<List<ClientDto>>> GetClients([FromQuery] bool? getDetail)
        => ApiResultToActionResult(await _clientService.GetClients(getDetail));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpPost("{id:int}/kick")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ClientAdminPolicy)]
    public async Task<ActionResult> KickClient(int id) =>
        ApiResultToActionResult(await _clientService.KickClient(id, Caller.IsSuperAdmin));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpPost("{id:int}/ban")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ClientAdminPolicy)]
    public async Task<ActionResult> BanClient(int id, [FromBody] BanClientDto banInfo) =>
        ApiResultToActionResult(await _clientService.BanClient(id, banInfo, Caller.IsSuperAdmin));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [HttpPost("{id:int}/poke")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ClientAdminPolicy)]
    public async Task<ActionResult> PokeClient(int id, [FromBody] PokeDto pokeInfo) =>
        ApiResultToActionResult(await _clientService.PokeClient(id, pokeInfo));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [HttpPost("{databaseId:int}/permissions")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ClientAdminPolicy)]
    public async Task<ActionResult> AddClientPermissions(int databaseId, [FromBody] UpdateClientServerGroupDto request) =>
        ApiResultToActionResult(await _clientService.UpdateClientServerGroup(databaseId, request.ServerGroupId,
            UpdatePermissionAction.Add, Caller.IsSuperAdmin));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [HttpDelete("{databaseId:int}/permissions/{serverGroupId:int}")]
    [Authorize(Policy = EndpointPolicyConstants.UserAuthorizationPolicy)]
    [Authorize(Policy = EndpointPolicyConstants.ClientAdminPolicy)]
    public async Task<ActionResult> RemoveClientPermissions(int databaseId, int serverGroupId) =>
        ApiResultToActionResult(await _clientService.UpdateClientServerGroup(databaseId, serverGroupId,
            UpdatePermissionAction.Remove, Caller.IsSuperAdmin));
}
