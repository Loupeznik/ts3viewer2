using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;
using DZarsky.TS3Viewer2.Domain.Server.Mappings;
using DZarsky.TS3Viewer2.Domain.Server.Models;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Microsoft.Extensions.Caching.Memory;
using Serilog;
using TeamSpeak3QueryApi.Net;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Server.Services;

public sealed class TeamSpeakClientService : ITeamSpeakClientService
{
    private const int InvalidClientIdError = 512;
    private const string ClientsCacheKey = "ts3:clients:";
    private static readonly TimeSpan ClientsCacheDuration = TimeSpan.FromSeconds(3);

    private readonly TeamSpeakConnection _connection;
    private readonly ServerInstance _serverInstance;
    private readonly IMemoryCache _cache;
    private readonly ILogger _logger;

    public TeamSpeakClientService(TeamSpeakConnection connection, ServerInstance serverInstance, IMemoryCache cache, ILogger logger)
    {
        _connection = connection;
        _serverInstance = serverInstance;
        _cache = cache;
        _logger = logger;
    }

    public async Task<ApiResult<List<ClientDto>>> GetClients(bool? getDetails = false)
    {
        var withDetails = getDetails.GetValueOrDefault();

        try
        {
            var clients = await _cache.GetOrCreateAsync(ClientsCacheKey + withDetails, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = ClientsCacheDuration;
                return await LoadClients(withDetails);
            });

            return clients!.ToApiResult();
        }
        catch (Exception ex)
        {
            const string message = "Could not get clients";
            _logger.Error(ex, message);
            return new List<ClientDto>().ToApiResult(false, ReasonCodes.ExternalServerError, message);
        }
    }

    public Task<ApiResult> KickClient(int id, bool allowAdminTarget) =>
        ExecuteClientCommand(id, "kick", allowAdminTarget, client => client.KickClient(id, KickOrigin.Server));

    public Task<ApiResult> BanClient(int id, BanClientDto banInfo, bool allowAdminTarget) =>
        ExecuteClientCommand(id, "ban", allowAdminTarget,
            client => client.BanClient(id, TimeSpan.FromSeconds(banInfo.Duration), banInfo.Reason));

    public Task<ApiResult> PokeClient(int id, PokeDto pokeInfo) =>
        ExecuteClientCommand(id, "poke", true, client => client.PokeClient(id, pokeInfo.Message));

    public async Task<bool?> IsServerAdmin(string teamspeakId)
    {
        try
        {
            return await _connection.Execute<bool?>(async client =>
            {
                var groupId = await GetAdminGroupId(client);

                if (groupId is null)
                {
                    return false;
                }

                int databaseId;

                try
                {
                    databaseId = (await client.DatabaseIdFromClientUid(teamspeakId)).ClientDatabaseId;
                }
                catch (QueryException)
                {
                    return false;
                }

                return (await client.GetServerGroupClientList(groupId.Value)).Any(x => x.ClientDatabaseId == databaseId);
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not determine whether client {TeamSpeakId} is a server admin", teamspeakId);
            return null;
        }
    }

    public async Task<bool> SendPrivateMessage(string teamspeakId, string message)
    {
        try
        {
            await _connection.Execute(async client =>
            {
                var target = await client.GetClientIds(teamspeakId);
                await client.SendMessage(message, MessageTarget.Private, target.ClientId);
            });

            return true;
        }
        catch (QueryException)
        {
            return false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not send private message to client {TeamSpeakId}", teamspeakId);
            return false;
        }
    }

    public async Task<ApiResult> UpdateClientServerGroup(int clientDatabaseId, int serverGroupId, UpdatePermissionAction action, bool isSuperAdmin)
    {
        try
        {
            var group = (await _connection.Execute(client => client.GetServerGroups()))
                .FirstOrDefault(x => x.Id == serverGroupId && x.ServerGroupType == ServerGroupType.NormalGroup);

            if (group is null)
            {
                return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument,
                    $"Server group {serverGroupId} was not found or is not assignable");
            }

            var isAssignable = _serverInstance.AssignableGroupIds.Count == 0
                ? group.Name != _serverInstance.AdminGroupName
                : _serverInstance.AssignableGroupIds.Contains(group.Id);

            if (!isSuperAdmin && !isAssignable)
            {
                return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden);
            }

            await _connection.Execute(client => action switch
            {
                UpdatePermissionAction.Add => client.AddServerGroup(serverGroupId, clientDatabaseId),
                UpdatePermissionAction.Remove => client.RemoveServerGroup(serverGroupId, clientDatabaseId),
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
            });

            InvalidateClients();

            return ApiResultExtensions.ToApiResult();
        }
        catch (QueryException ex)
        {
            _logger.Warning(ex, "Could not {Action} server group {ServerGroupId} for client {ClientDatabaseId}", action, serverGroupId, clientDatabaseId);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, ex.Error?.Message);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not {Action} server group {ServerGroupId} for client {ClientDatabaseId}", action, serverGroupId, clientDatabaseId);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    private Task<List<ClientDto>> LoadClients(bool withDetails) =>
        _connection.Execute(async client =>
        {
            var clients = (await client.GetClients()).Select(x => x.ToDto()).ToList();

            if (!withDetails)
            {
                return clients;
            }

            foreach (var dto in clients)
            {
                try
                {
                    dto.Detail = (await client.GetClientInfo(dto.Id))?.ToDto();
                }
                catch (QueryException ex) when (ex.Error?.Id == InvalidClientIdError)
                {
                    // The client disconnected between listing and the detail lookup.
                }
            }

            return clients;
        });

    private async Task<ApiResult> ExecuteClientCommand(int id, string action, bool allowAdminTarget, Func<TeamSpeakClient, Task> command)
    {
        try
        {
            var executed = await _connection.Execute(async client =>
            {
                if (!allowAdminTarget && await IsAdminGroupMember(client, id))
                {
                    return false;
                }

                await command(client);
                return true;
            });

            if (!executed)
            {
                return ApiResultExtensions.ToApiResult(false, ReasonCodes.Forbidden, "TeamSpeak server admins can only be targeted by a SuperAdmin");
            }

            InvalidateClients();

            return ApiResultExtensions.ToApiResult();
        }
        catch (QueryException ex) when (ex.Error?.Id == InvalidClientIdError)
        {
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.NotFound);
        }
        catch (QueryException ex)
        {
            _logger.Warning(ex, "Could not {Action} client {ClientId}", action, id);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, ex.Error?.Message);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not {Action} client {ClientId}", action, id);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    private async Task<int?> GetAdminGroupId(TeamSpeakClient client)
    {
        var groupId = (await client.GetServerGroups())
            .FirstOrDefault(x => x.Name == _serverInstance.AdminGroupName && x.ServerGroupType == ServerGroupType.NormalGroup)?.Id;

        if (groupId is null)
        {
            _logger.Warning("Server group {GroupName} not found", _serverInstance.AdminGroupName);
        }

        return groupId;
    }

    private async Task<bool> IsAdminGroupMember(TeamSpeakClient client, int clientId)
    {
        var groupId = await GetAdminGroupId(client);

        return groupId is not null && (await client.GetClientInfo(clientId)).ServerGroupIds.Contains(groupId.Value);
    }

    private void InvalidateClients()
    {
        _cache.Remove(ClientsCacheKey + true);
        _cache.Remove(ClientsCacheKey + false);
    }
}
