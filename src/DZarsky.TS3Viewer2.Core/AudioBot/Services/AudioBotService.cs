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
    private const int SongNotFoundErrorCode = 10;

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
        if (string.IsNullOrWhiteSpace(song.Link))
        {
            return song.ToApiResult(false, ReasonCodes.NullArgumentException, nameof(song.Link));
        }

        try
        {
            var result = await _client.Play___GetAsync(song.Link, new List<string>());

            var commandResult = result is null
                ? null
                : JsonConvert.DeserializeObject<AudioBotCommandResult>(Convert.ToString(result)!);

            if (commandResult?.ErrorCode == SongNotFoundErrorCode)
            {
                return new SongDto().ToApiResult(false, ReasonCodes.NotFound);
            }
        }
        catch (ApiException ex) when (IsEmptyResponse(ex))
        {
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
        catch (ApiException ex) when (IsEmptyResponse(ex))
        {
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
        catch (ApiException ex) when (IsEmptyResponse(ex))
        {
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
            await _client.BotMoveAsync(channel.ChannelId, channel.Password!);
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
        catch (ApiException ex) when (IsEmptyResponse(ex))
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

    private static bool IsEmptyResponse(ApiException ex) =>
        AudioBotConstants.GetSongSuccessStatusCodes.Contains(ex.StatusCode);
}
