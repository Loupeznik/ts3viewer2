using Microsoft.Extensions.Hosting;
using Serilog;

namespace DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;

/// <summary>
/// ServerQuery drops idle sessions, so a cheap command is sent periodically to keep the connection open.
/// </summary>
public sealed class TeamSpeakKeepAliveService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(3);

    private readonly TeamSpeakConnection _connection;
    private readonly ILogger _logger;

    public TeamSpeakKeepAliveService(TeamSpeakConnection connection, ILogger logger)
    {
        _connection = connection;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                await _connection.Execute(client => client.WhoAmI(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "TeamSpeak keep-alive failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
