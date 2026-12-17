using System.Net;
using System.Net.Sockets;
using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Domain.Server.Models;
using Serilog;

namespace DZarsky.TS3Viewer2.Api.Tests;

/// <summary>
/// Runs the real query client against a minimal fake ServerQuery that answers every command with success
/// </summary>
public sealed class TeamSpeakConnectionTests : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> _connections = [];
    private readonly CancellationTokenSource _stop = new();
    private int _commands;
    private int _acceptedConnections;

    public TeamSpeakConnectionTests()
    {
        _listener.Start();
        _ = AcceptLoop();
    }

    private int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    [Fact]
    public async Task A_reset_socket_is_reconnected_instead_of_failing_forever()
    {
        using var connection = CreateConnection();

        await connection.Execute(client => client.SendGlobalMessage("first"), TestContext.Current.CancellationToken);
        DropConnections();

        var failures = 0;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                await connection.Execute(client => client.SendGlobalMessage("after drop"), TestContext.Current.CancellationToken);
                break;
            }
            catch (Exception)
            {
                failures++;
            }
        }

        Assert.True(failures < 3, "The connection never recovered after the socket was dropped");
        Assert.Equal(2, Volatile.Read(ref _acceptedConnections));
    }

    [Fact]
    public async Task Concurrent_commands_are_serialised()
    {
        using var connection = CreateConnection();

        await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => connection.Execute(client => client.SendGlobalMessage($"message {i}"), TestContext.Current.CancellationToken)));

        Assert.Equal(1, Volatile.Read(ref _acceptedConnections));
        Assert.Equal(22, Volatile.Read(ref _commands));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        DropConnections();
        _stop.Dispose();
    }

    private TeamSpeakConnection CreateConnection() =>
        new(new ServerInstance { Host = "127.0.0.1", Port = Port, Login = "serveradmin", Token = "secret", ServerId = 1 },
            new LoggerConfiguration().CreateLogger());

    private void DropConnections()
    {
        lock (_connections)
        {
            foreach (var connection in _connections)
            {
                try
                {
                    // A zero linger timeout sends a TCP reset, like a crashed server or a dropped NAT mapping.
                    connection.Client.LingerState = new LingerOption(true, 0);
                    connection.Close();
                }
                catch (ObjectDisposedException)
                {
                    // The fake server already closed this connection.
                }
            }

            _connections.Clear();
        }
    }

    private async Task AcceptLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception)
            {
                return;
            }

            lock (_connections)
            {
                _connections.Add(client);
            }

            Interlocked.Increment(ref _acceptedConnections);

            _ = Serve(client);
        }
    }

    private async Task Serve(TcpClient client)
    {
        try
        {
            var stream = client.GetStream();
            using var reader = new StreamReader(stream);
            await using var writer = new StreamWriter(stream) { NewLine = "\n", AutoFlush = true };

            await writer.WriteLineAsync("TS3");
            await writer.WriteLineAsync("Welcome to the fake ServerQuery");
            await writer.WriteLineAsync("");

            while (await reader.ReadLineAsync(_stop.Token) is not null)
            {
                Interlocked.Increment(ref _commands);
                await writer.WriteLineAsync("error id=0 msg=ok");
            }
        }
        catch (Exception)
        {
            // The test closed the connection.
        }
    }
}
