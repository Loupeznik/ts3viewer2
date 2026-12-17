using DZarsky.TS3Viewer2.Domain.Server.Models;
using Serilog;
using TeamSpeak3QueryApi.Net;
using TeamSpeak3QueryApi.Net.Specialized;

namespace DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;

/// <summary>
/// Owns the single ServerQuery connection. The query library matches responses to the last sent command,
/// so commands must never overlap: every call is serialised and the connection is re-established when it drops.
/// </summary>
public sealed class TeamSpeakConnection : IDisposable
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan QueueTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ReconnectBackoff = TimeSpan.FromSeconds(5);

    private readonly ServerInstance _config;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private TeamSpeakClient? _client;
    private DateTimeOffset _nextConnectAttempt = DateTimeOffset.MinValue;

    public TeamSpeakConnection(ServerInstance config, ILogger logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<T> Execute<T>(Func<TeamSpeakClient, Task<T>> command, CancellationToken cancellationToken = default)
    {
        if (!await _lock.WaitAsync(QueueTimeout, cancellationToken))
        {
            throw new TimeoutException("Timed out waiting for the TeamSpeak query connection");
        }

        try
        {
            var client = await GetConnectedClient();

            return await command(client).WaitAsync(CommandTimeout);
        }
        catch (QueryException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Anything but a regular query error may leave a response in flight or the socket dead. Dropping the
            // connection guarantees the next command never reads a stale response.
            _logger.Warning(ex, "TeamSpeak query connection failed, it will be re-established");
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

    private async Task<TeamSpeakClient> GetConnectedClient()
    {
        if (_client is { Client.IsConnected: true })
        {
            return _client;
        }

        ResetClient();

        if (DateTimeOffset.UtcNow < _nextConnectAttempt)
        {
            throw new InvalidOperationException("TeamSpeak server is unreachable, retrying shortly");
        }

        var client = new TeamSpeakClient(_config.Host, _config.Port);

        try
        {
            await client.Connect().WaitAsync(CommandTimeout);
            await client.Login(_config.Login, _config.Token).WaitAsync(CommandTimeout);
            await client.UseServer(_config.ServerId).WaitAsync(CommandTimeout);
        }
        catch
        {
            client.Dispose();
            _nextConnectAttempt = DateTimeOffset.UtcNow + ReconnectBackoff;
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
