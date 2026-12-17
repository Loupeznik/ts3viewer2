using System.Net;
using System.Net.Http.Json;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class RateLimitTests : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(new Dictionary<string, string>
    {
        ["Security:RateLimits:AuthPerMinute"] = "3"
    });

    public async ValueTask InitializeAsync() => await _factory.InitializeDatabase();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Repeated_logins_are_throttled()
    {
        var client = _factory.CreateClient();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 4; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/users/auth/token",
                new { login = "nobody", secret = "wrong-password" }, TestContext.Current.CancellationToken);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
    }
}
