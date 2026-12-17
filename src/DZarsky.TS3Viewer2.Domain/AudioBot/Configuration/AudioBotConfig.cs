namespace DZarsky.TS3Viewer2.Domain.AudioBot.Configuration;

public class AudioBotConfig
{
    public string? BaseUrl { get; set; }

    public int BotID { get; set; }

    public string? Token { get; set; }

    /// <summary>
    /// TS3AudioBot command chaining prefix that routes every call to the configured bot instance
    /// </summary>
    public string BotBaseUrl => $"{BaseUrl?.TrimEnd('/')}/bot/use/{BotID}/(/";
}
