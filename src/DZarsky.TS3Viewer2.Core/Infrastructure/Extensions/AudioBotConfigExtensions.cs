using System.Net.Http.Headers;
using System.Text;
using DZarsky.TS3Viewer2.Core.AudioBot.Services;
using DZarsky.TS3Viewer2.Domain.AudioBot.Configuration;
using DZarsky.TS3Viewer2.Domain.AudioBot.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DZarsky.TS3Viewer2.Core.Infrastructure.Extensions;

public static class AudioBotConfigExtensions
{
    public static IServiceCollection AddAudioBot(this IServiceCollection services, IConfiguration config)
    {
        var audioBotConfig = config.GetSection("AudioBot").Get<AudioBotConfig>()
                             ?? throw new InvalidOperationException("Cannot find AudioBot config.");

        services.AddSingleton(audioBotConfig);

        services.AddHttpClient<IAudioBotService, AudioBotService>(client =>
        {
            if (Uri.TryCreate(audioBotConfig.BotBaseUrl, UriKind.Absolute, out var baseAddress))
            {
                client.BaseAddress = baseAddress;
            }

            client.Timeout = TimeSpan.FromSeconds(15);

            if (!string.IsNullOrWhiteSpace(audioBotConfig.Token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(audioBotConfig.Token)));
            }
        });

        return services;
    }
}
