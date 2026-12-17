using System.Net;
using System.Net.Http.Json;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class RoleHierarchyTests : ApiTestBase
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("POST", "/api/v1/server/clients/1/kick", HttpStatusCode.OK)]
    [InlineData("POST", "/api/v1/server/channels/1/message", HttpStatusCode.OK)]
    [InlineData("DELETE", "/api/v1/files/missing.mp3", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/users", HttpStatusCode.Forbidden)]
    public async Task ServerAdmin_includes_client_channel_and_audiobot_admin_but_not_user_admin(string method, string url, HttpStatusCode expected)
    {
        var client = await Factory.CreateUserClient("server-admin", Permission.ServerAdmin);
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        if (url.EndsWith("/message"))
        {
            request.Content = JsonContent.Create(new { message = "hello" });
        }

        var response = await client.SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_does_not_include_ServerAdmin()
    {
        var client = await Factory.CreateUserClient("client-admin", Permission.ClientAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/server/messages/global", new { message = "hello" }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
