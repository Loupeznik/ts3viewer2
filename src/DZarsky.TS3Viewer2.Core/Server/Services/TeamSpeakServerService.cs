using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Mappings;
using DZarsky.TS3Viewer2.Domain.Server.Models;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Microsoft.Extensions.Caching.Memory;
using Serilog;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Server.Services;

public sealed class TeamSpeakServerService : ITeamSpeakServerService
{
    private const string ServerInfoCacheKey = "ts3:server-info";
    private static readonly TimeSpan ServerInfoCacheDuration = TimeSpan.FromSeconds(5);

    private readonly TeamSpeakConnection _connection;
    private readonly ServerInstance _serverInstance;
    private readonly IMemoryCache _cache;
    private readonly ILogger _logger;

    public TeamSpeakServerService(TeamSpeakConnection connection, ServerInstance serverInstance, IMemoryCache cache, ILogger logger)
    {
        _connection = connection;
        _serverInstance = serverInstance;
        _cache = cache;
        _logger = logger;
    }

    public async Task<ApiResult> SendGlobalMessage(MessageDto message)
    {
        try
        {
            await _connection.Execute(client => client.SendGlobalMessage(message.Message));

            return ApiResultExtensions.ToApiResult();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not send global message");
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    public async Task<ApiResult<ServerInfoDto>> GetServerInfo()
    {
        try
        {
            var server = await _cache.GetOrCreateAsync(ServerInfoCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = ServerInfoCacheDuration;
                return (await _connection.Execute(client => client.GetServers()))
                    .FirstOrDefault(x => x.Id == _serverInstance.ServerId)?.ToDto();
            });

            return server is null
                ? new ServerInfoDto().ToApiResult(false, ReasonCodes.NotFound)
                : server.ToApiResult();
        }
        catch (Exception ex)
        {
            const string message = "Could not get server info";
            _logger.Error(ex, message);
            return new ServerInfoDto().ToApiResult(false, ReasonCodes.ExternalServerError, message);
        }
    }

    public async Task<ApiResult<List<ServerGroupDto>>> GetServerGroups(bool? getAll = false)
    {
        try
        {
            var groups = await _connection.Execute(client => client.GetServerGroups());

            return groups
                .Where(x => getAll.GetValueOrDefault() || x.ServerGroupType == ServerGroupType.NormalGroup)
                .Select(x => x.ToDto())
                .ToList()
                .ToApiResult();
        }
        catch (Exception ex)
        {
            const string message = "Could not get server groups";
            _logger.Error(ex, message);
            return new List<ServerGroupDto>().ToApiResult(false, ReasonCodes.ExternalServerError, message);
        }
    }
}
