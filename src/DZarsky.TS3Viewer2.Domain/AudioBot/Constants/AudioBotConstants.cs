namespace DZarsky.TS3Viewer2.Domain.AudioBot.Constants;

public static class AudioBotConstants
{
    /// <summary>
    /// The bot answers a song query with one of these when nothing is playing
    /// </summary>
    public static readonly IReadOnlySet<int> NothingPlayingStatusCodes = new HashSet<int> { 204, 422 };

    public const int NoContentStatusCode = 204;

    public const int CommandErrorStatusCode = 422;

    public const int SongNotFoundErrorCode = 10;
}
