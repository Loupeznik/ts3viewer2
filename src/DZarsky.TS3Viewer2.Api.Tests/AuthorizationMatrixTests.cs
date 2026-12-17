using System.Net;
using System.Net.Http.Json;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class AuthorizationMatrixTests : ApiTestBase
{
    public enum Caller
    {
        Anonymous,
        App,
        UserWithoutPermissions,
        UserWithRequiredPermission,
        SuperAdmin
    }

    private sealed record Endpoint(string Method, string Url, object? Body, string Access, Permission? Permission = null);

    private const string Public = nameof(Public);
    private const string App = nameof(App);
    private const string User = nameof(User);

    private static readonly Endpoint[] Endpoints =
    [
        new("GET", "/api/v1/server/info", null, Public),
        new("GET", "/api/v1/server/channels", null, App),
        new("GET", "/api/v1/server/clients?getDetail=true", null, App),
        new("GET", "/api/v1/files", null, App),
        new("GET", "/api/v1/audiobot/volume", null, App),
        new("PUT", "/api/v1/audiobot/volume", new { volume = 20 }, App),
        new("GET", "/api/v1/audiobot/song", null, App),
        new("POST", "/api/v1/audiobot/song/play", new { link = "https://example.com/song.mp3" }, App),
        new("PUT", "/api/v1/audiobot/song/stop", null, App),
        new("PUT", "/api/v1/audiobot/song/pause", null, App),
        new("POST", "/api/v1/audiobot/move", new { channelId = 1 }, User, Permission.AudioBotAdmin),
        new("POST", "/api/v1/server/channels/1/message", new { message = "hello" }, User, Permission.ChannelAdmin),
        new("POST", "/api/v1/server/clients/1/kick", null, User, Permission.ClientAdmin),
        new("POST", "/api/v1/server/clients/1/ban", new { duration = 60, reason = "test" }, User, Permission.ClientAdmin),
        new("POST", "/api/v1/server/clients/1/poke", new { message = "hello" }, User, Permission.ClientAdmin),
        new("POST", "/api/v1/server/clients/1/permissions", new { serverGroupId = 6 }, User, Permission.ClientAdmin),
        new("DELETE", "/api/v1/server/clients/1/permissions/6", null, User, Permission.ClientAdmin),
        new("GET", "/api/v1/server/groups", null, User, Permission.ClientAdmin),
        new("POST", "/api/v1/server/messages/global", new { message = "hello" }, User, Permission.ServerAdmin),
        new("DELETE", "/api/v1/files/song.mp3", null, User, Permission.AudioBotAdmin),
        new("PUT", "/api/v1/files/song.mp3/rename?newFileName=new.mp3", null, User, Permission.AudioBotAdmin),
        new("GET", "/api/v1/users", null, User, Permission.ApiUserAdmin)
    ];

    public static TheoryData<int, Caller> Cases()
    {
        var data = new TheoryData<int, Caller>();

        for (var i = 0; i < Endpoints.Length; i++)
        {
            foreach (var caller in Enum.GetValues<Caller>())
            {
                data.Add(i, caller);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Endpoint_enforces_its_access_policy(int endpointIndex, Caller caller)
    {
        var endpoint = Endpoints[endpointIndex];
        var client = await CreateClient(caller, endpoint.Permission);

        using var request = new HttpRequestMessage(new HttpMethod(endpoint.Method), endpoint.Url);

        if (endpoint.Body is not null)
        {
            request.Content = JsonContent.Create(endpoint.Body);
        }

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var expected = ExpectedStatus(endpoint, caller);

        if (expected is null)
        {
            Assert.True(response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden),
                $"{endpoint.Method} {endpoint.Url} as {caller} returned {response.StatusCode}");
        }
        else
        {
            Assert.Equal(expected, response.StatusCode);
        }
    }

    private static HttpStatusCode? ExpectedStatus(Endpoint endpoint, Caller caller) => (endpoint.Access, caller) switch
    {
        (Public, _) => null,
        (_, Caller.Anonymous) => HttpStatusCode.Unauthorized,
        (App, _) => null,
        (User, Caller.App) => HttpStatusCode.Forbidden,
        (User, Caller.UserWithoutPermissions) => HttpStatusCode.Forbidden,
        _ => null
    };

    private async Task<HttpClient> CreateClient(Caller caller, Permission? permission) => caller switch
    {
        Caller.Anonymous => Factory.CreateClient(),
        Caller.App => Factory.CreateAppClient(),
        Caller.UserWithoutPermissions => await Factory.CreateUserClient("user-none"),
        Caller.UserWithRequiredPermission => await Factory.CreateUserClient("user-perm",
            permission is null ? [] : [permission.Value]),
        Caller.SuperAdmin => await Factory.CreateUserClient("user-super", Permission.SuperAdmin),
        _ => throw new ArgumentOutOfRangeException(nameof(caller))
    };
}
