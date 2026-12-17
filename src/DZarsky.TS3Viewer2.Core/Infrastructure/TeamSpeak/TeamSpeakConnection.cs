using DZarsky.TS3Viewer2.Domain.Server.Models;
using Serilog;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;

/// <summary>
/// Owns the single ServerQuery connection. The query library matches responses to the last sent command,
/// so commands must never overlap: every call is serialised and the connection is re-established when it drops.
/// </summary>
public sealed class TeamSpeakConnection : IDisposable
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);

    private readonly ServerInstance _config;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private TeamSpeakClient? _client;

    public TeamSpeakConnection(ServerInstance config, ILogger logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<T> Execute<T>(Func<TeamSpeakClient, Task<T>> command, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);

        try
        {
            var client = await GetConnectedClient(cancellationToken);

            return await command(client).WaitAsync(CommandTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            _logger.Warning("TeamSpeak query command timed out, the connection will be re-established");
            ResetClient();
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task Execute(Func<TeamSpeakClient, Task> command, CancellationToken cancellationToken = default) =>
        Execute(async client =>
        {
            await command(client);
            return true;
        }, cancellationToken);

    public void Dispose()
    {
        ResetClient();
        _lock.Dispose();
    }

    private async Task<TeamSpeakClient> GetConnectedClient(CancellationToken cancellationToken)
    {
        if (_client is { Client.IsConnected: true })
        {
            return _client;
        }

        ResetClient();

        var client = new TeamSpeakClient(_config.Host, _config.Port);

        try
        {
            await client.Connect().WaitAsync(CommandTimeout, cancellationToken);
            await client.Login(_config.Login, _config.Token).WaitAsync(CommandTimeout, cancellationToken);
            await client.UseServer(_config.ServerId).WaitAsync(CommandTimeout, cancellationToken);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _client = client;

        return client;
    }

    private void ResetClient()
    {
        _client?.Dispose();
        _client = null;
    }
}
