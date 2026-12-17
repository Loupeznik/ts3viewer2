using System.Globalization;
using DZarsky.TS3Viewer2.Core.AudioBot.Models;
using DZarsky.TS3Viewer2.Core.TS3AudioBot;
using DZarsky.TS3Viewer2.Domain.AudioBot.Constants;
using DZarsky.TS3Viewer2.Domain.AudioBot.Dto;
using DZarsky.TS3Viewer2.Domain.AudioBot.Models;
using DZarsky.TS3Viewer2.Domain.AudioBot.Services;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using Newtonsoft.Json;
using Serilog;

namespace DZarsky.TS3Viewer2.Core.AudioBot.Services;

public sealed class AudioBotService : IAudioBotService
{
    private readonly HttpClient _httpClient;
    private readonly Client _client;
    private readonly ILogger _logger;

    public AudioBotService(HttpClient httpClient, ILogger logger)
    {
        _httpClient = httpClient;
        _client = new Client(httpClient) { BaseUrl = httpClient.BaseAddress?.ToString() ?? string.Empty };
        _logger = logger;
    }

    public async Task<ApiResult<SongDto>> GetCurrentSong()
    {
        try
        {
            return (await GetSong()).ToApiResult();
        }
        catch (Exception ex)
        {
            return SongError(nameof(GetCurrentSong), ex);
        }
    }

    public async Task<ApiResult<VolumeDto>> GetCurrentVolume()
    {
        try
        {
            using var response = await _httpClient.GetAsync(new Uri(_httpClient.BaseAddress!, "volume"));
            response.EnsureSuccessStatusCode();

            var volume = JsonConvert.DeserializeObject<BaseValueResponse<float>>(await response.Content.ReadAsStringAsync());

            return new VolumeDto { Volume = volume?.Value ?? 0 }.ToApiResult();
        }
        catch (Exception ex)
        {
            LogError(nameof(GetCurrentVolume), ex);
            return new VolumeDto().ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    public async Task<ApiResult<VolumeDto>> SetVolume(VolumeDto volume)
    {
        try
        {
            await _client.VolumeGetAsync(volume.Volume.ToString(CultureInfo.InvariantCulture));

            return volume.ToApiResult();
        }
        catch (Exception ex)
        {
            LogError(nameof(SetVolume), ex);
            return volume.ToApiResult(false, ReasonCodes.ExternalServerError);
        }
    }

    public async Task<ApiResult<SongDto>> PlaySong(SongDto song)
    {
        if (!IsAllowedLink(song.Link))
        {
            return song.ToApiResult(false, ReasonCodes.InvalidArgument, "Only http(s) links and uploaded song names can be played");
        }

        try
        {
            var result = await _client.Play___GetAsync(song.Link, new List<string>());
            var commandError = ParseCommandResult(Convert.ToString(result));

            if (commandError is not null)
            {
                return commandError;
            }
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.NoContentStatusCode)
        {
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.CommandErrorStatusCode)
        {
            return ParseCommandResult(ex.Response) ?? SongError(nameof(PlaySong), ex);
        }
        catch (Exception ex)
        {
            return SongError(nameof(PlaySong), ex);
        }

        return await GetCurrentSong();
    }

    public async Task<ApiResult<SongDto>> PausePlayback()
    {
        try
        {
            await _client.PauseAsync();
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.NoContentStatusCode)
        {
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.CommandErrorStatusCode)
        {
            return ParseCommandResult(ex.Response) ?? SongError(nameof(PausePlayback), ex);
        }
        catch (Exception ex)
        {
            return SongError(nameof(PausePlayback), ex);
        }

        return await GetCurrentSong();
    }

    public async Task<ApiResult<SongDto>> StopPlayback()
    {
        try
        {
            await _client.StopAsync();
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.NoContentStatusCode)
        {
        }
        catch (ApiException ex) when (ex.StatusCode == AudioBotConstants.CommandErrorStatusCode)
        {
            return ParseCommandResult(ex.Response) ?? SongError(nameof(StopPlayback), ex);
        }
        catch (Exception ex)
        {
            return SongError(nameof(StopPlayback), ex);
        }

        return new SongDto().ToApiResult();
    }

    public async Task<ApiResult> MoveBotToChannel(MoveBotDto channel)
    {
        try
        {
            await _client.BotMoveAsync(channel.ChannelId, channel.Password ?? string.Empty);
        }
        catch (ApiException ex) when (ex.StatusCode is >= 200 and < 300)
        {
        }
        catch (Exception ex)
        {
            LogError(nameof(MoveBotToChannel), ex);
            return ApiResultExtensions.ToApiResult(false, ReasonCodes.ExternalServerError);
        }

        return ApiResultExtensions.ToApiResult();
    }

    /// <summary>
    /// The bot answers 204 or 422 when nothing is playing, which the generated client reports as an exception
    /// </summary>
    private async Task<SongDto> GetSong()
    {
        try
        {
            var song = Convert.ToString(await _client.SongAsync());

            return string.IsNullOrWhiteSpace(song) ? new SongDto() : JsonConvert.DeserializeObject<SongDto>(song) ?? new SongDto();
        }
        catch (ApiException ex) when (AudioBotConstants.NothingPlayingStatusCodes.Contains(ex.StatusCode))
        {
            return new SongDto();
        }
    }

    private ApiResult<SongDto> SongError(string action, Exception ex)
    {
        LogError(action, ex);
        return new SongDto().ToApiResult(false, ReasonCodes.ExternalServerError);
    }

    private void LogError(string action, Exception ex) => _logger.Error(ex, "AudioBot call {Action} failed", action);

    /// <summary>
    /// The bot reports command failures such as an unknown song in the response body
    /// </summary>
    private ApiResult<SongDto>? ParseCommandResult(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        AudioBotCommandResult? result;

        try
        {
            result = JsonConvert.DeserializeObject<AudioBotCommandResult>(body);
        }
        catch (JsonException)
        {
            return null;
        }

        if (result is null || (result.ErrorCode == 0 && result.ErrorName is null))
        {
            return null;
        }

        _logger.Warning("AudioBot rejected the command: {ErrorName} {ErrorMessage}", result.ErrorName, result.ErrorMessage);

        return result.ErrorCode == AudioBotConstants.SongNotFoundErrorCode
            ? new SongDto().ToApiResult(false, ReasonCodes.NotFound, result.ErrorMessage)
            : new SongDto().ToApiResult(false, ReasonCodes.InvalidArgument, result.ErrorMessage);
    }

    /// <summary>
    /// Prevents using the bot to fetch arbitrary resources: only web links and plain file names of uploaded songs pass
    /// </summary>
    private static bool IsAllowedLink(string? link)
    {
        if (string.IsNullOrWhiteSpace(link))
        {
            return false;
        }

        if (Uri.TryCreate(link, UriKind.Absolute, out var uri))
        {
            return uri.Scheme is "http" or "https";
        }

        return link == Path.GetFileName(link) && !link.StartsWith('.') && link.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }
}
