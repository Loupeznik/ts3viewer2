using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;

namespace DZarsky.TS3Viewer2.Domain.Server.Services;

public interface ITeamSpeakClientService
{
    public Task<ApiResult<List<ClientDto>>> GetClients(bool? getDetails = false);

    public Task<ApiResult> KickClient(int id);

    public Task<ApiResult> BanClient(int id, BanClientDto banInfo);

    public Task<ApiResult> PokeClient(int id, PokeDto pokeInfo);

    /// <summary>
    /// Checks whether the client with the given unique TeamSpeak ID is a member of the configured admin server group
    /// </summary>
    public Task<bool> IsServerAdmin(string teamspeakId);

    /// <summary>
    /// Sends a private text message to every connected client with the given unique TeamSpeak ID
    /// </summary>
    /// <returns>False when no such client is connected</returns>
    public Task<bool> SendPrivateMessage(string teamspeakId, string message);

    public Task<ApiResult> UpdateClientServerGroup(int clientDatabaseId, int serverGroupId, UpdatePermissionAction action, bool allowAdminGroup);
}
