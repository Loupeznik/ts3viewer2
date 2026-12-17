using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Mappings;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Serilog;
using TeamSpeak3QueryApi.Net;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Server.Services;

public sealed class TeamSpeakChannelService : ITeamSpeakChannelService
{
    private readonly TeamSpeakConnection _connection;
    private readonly ILogger _logger;

    public TeamSpeakChannelService(TeamSpeakConnection connection, ILogger logger)
    {
        _connection = connection;
        _logger = logger;
    }

    public async Task<ApiResult> SendMessage(int id, MessageDto message)
    {
        try
        {
            await _connection.Execute(client => client.SendMessage(message.Message, MessageTarget.Channel, id));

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
            var channels = await _connection.Execute(client => client.GetChannels());

            return channels.Select(x => x.ToDto()).ToList().ToApiResult();
        }
        catch (Exception ex)
        {
            const string message = "Could not get channels";
            _logger.Error(ex, message);
            return new List<ChannelDto>().ToApiResult(false, ReasonCodes.ExternalServerError, message);
        }
    }
}
