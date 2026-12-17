using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Mappings;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Microsoft.Extensions.Caching.Memory;
using Serilog;
using TeamSpeak3QueryApi.Net;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Server.Services;

public sealed class TeamSpeakChannelService : ITeamSpeakChannelService
{
    private const string ChannelsCacheKey = "ts3:channels";
    private static readonly TimeSpan ChannelsCacheDuration = TimeSpan.FromSeconds(5);

    private readonly TeamSpeakConnection _connection;
    private readonly IMemoryCache _cache;
    private readonly ILogger _logger;

    public TeamSpeakChannelService(TeamSpeakConnection connection, IMemoryCache cache, ILogger logger)
    {
        _connection = connection;
        _cache = cache;
        _logger = logger;
    }

    public async Task<ApiResult> SendMessage(int id, MessageDto message)
    {
        try
        {
            // Channel messages always go to the query client's current channel, so it briefly joins the target channel.
            await _connection.Execute(async client =>
            {
                var self = await client.WhoAmI();
                var originalChannelId = self.ChannelId;

                if (originalChannelId == id)
                {
                    await client.SendMessage(message.Message, MessageTarget.Channel, id);
                    return;
                }

                await client.MoveClient(self.ClientId, id);

                try
                {
                    await client.SendMessage(message.Message, MessageTarget.Channel, id);
                }
                finally
                {
                    await client.MoveClient(self.ClientId, originalChannelId);
                }
            });

            return ApiResultExtensions.ToApiResult();
        }
        catch (QueryException ex)
        {
            _logger.Warning(ex, "Could not send message to channel {ChannelId}", id);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.InvalidArgument, ex.Error?.Message);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Could not send message to channel {ChannelId}", id);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    public async Task<ApiResult<List<ChannelDto>>> GetChannels()
    {
        try
        {
            var channels = await _cache.GetOrCreateAsync(ChannelsCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = ChannelsCacheDuration;
                return (await _connection.Execute(client => client.GetChannels())).Select(x => x.ToDto()).ToList();
            });

            return channels!.ToApiResult();
        }
        catch (Exception ex)
        {
            const string message = "Could not get channels";
            _logger.Error(ex, message);
            return new List<ChannelDto>().ToApiResult(false, ReasonCodes.ExternalServerError, message);
        }
    }
}
