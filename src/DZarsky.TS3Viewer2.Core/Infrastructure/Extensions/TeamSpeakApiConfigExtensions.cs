using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Core.Server.Services;
using DZarsky.TS3Viewer2.Domain.Server.Models;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DZarsky.TS3Viewer2.Core.Infrastructure.Extensions;

public static class TeamSpeakApiConfigExtensions
{
    public static IServiceCollection AddTeamSpeakApi(this IServiceCollection services, IConfiguration config)
    {
        var serverConfig = config.GetSection("TeamSpeakServer").Get<ServerInstance>()
                           ?? throw new InvalidOperationException("Cannot find TeamSpeakServer config.");

        services.AddSingleton(serverConfig);
        services.AddSingleton<TeamSpeakConnection>();
        services.AddHostedService<TeamSpeakKeepAliveService>();

        services.AddScoped<ITeamSpeakClientService, TeamSpeakClientService>();
        services.AddScoped<ITeamSpeakServerService, TeamSpeakServerService>();
        services.AddScoped<ITeamSpeakChannelService, TeamSpeakChannelService>();

        return services;
    }
}
