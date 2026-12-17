using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;

namespace DZarsky.TS3Viewer2.Domain.Server.Services;

public interface ITeamSpeakClientService
{
    public Task<ApiResult<List<ClientDto>>> GetClients(bool? getDetails = false);

    /// <param name="allowAdminTarget">Whether members of the admin server group may be kicked</param>
    public Task<ApiResult> KickClient(int id, bool allowAdminTarget);

    /// <param name="allowAdminTarget">Whether members of the admin server group may be banned</param>
    public Task<ApiResult> BanClient(int id, BanClientDto banInfo, bool allowAdminTarget);

    public Task<ApiResult> PokeClient(int id, PokeDto pokeInfo);

    /// <summary>
    /// Checks whether the client with the given unique TeamSpeak ID is a member of the configured admin server group
    /// </summary>
    /// <returns>Null when the TeamSpeak server could not be asked</returns>
    public Task<bool?> IsServerAdmin(string teamspeakId);

    /// <summary>
    /// Sends a private text message to a connected client with the given unique TeamSpeak ID
    /// </summary>
    /// <returns>False when no such client is connected</returns>
    public Task<bool> SendPrivateMessage(string teamspeakId, string message);

    /// <param name="isSuperAdmin">SuperAdmins may assign any regular group, including the admin group</param>
    public Task<ApiResult> UpdateClientServerGroup(int clientDatabaseId, int serverGroupId, UpdatePermissionAction action, bool isSuperAdmin);
}
