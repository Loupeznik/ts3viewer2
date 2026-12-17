using System.Net;
using System.Net.Http.Json;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;
using DZarsky.TS3Viewer2.Domain.Users.Models;
using NSubstitute;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class ApiBehaviourTests : ApiTestBase
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unhandled_exceptions_return_500_without_leaking_details()
    {
        Factory.ChannelService.GetChannels().Returns<Task<ApiResult<List<ChannelDto>>>>(_ =>
            throw new InvalidOperationException("secret connection string"));

        var response = await Factory.CreateAppClient().GetAsync("/api/v1/server/channels", Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("secret connection string", await response.Content.ReadAsStringAsync(Token));
    }

    [Theory]
    [InlineData(ReasonCodes.NotFound, HttpStatusCode.NotFound)]
    [InlineData(ReasonCodes.InvalidArgument, HttpStatusCode.BadRequest)]
    [InlineData(ReasonCodes.ExternalServerError, HttpStatusCode.BadGateway)]
    [InlineData(null, HttpStatusCode.InternalServerError)]
    public async Task Failed_service_results_map_to_matching_status_codes(string? reasonCode, HttpStatusCode expected)
    {
        Factory.ServerService.SendGlobalMessage(Arg.Any<MessageDto>())
            .Returns(ApiResultExtensions.ToApiResult(false, reasonCode));
        var client = await Factory.CreateUserClient("admin", Permission.ServerAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/server/messages/global", new { message = "hello" }, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Empty_messages_are_rejected_by_validation(string? message)
    {
        var client = await Factory.CreateUserClient("admin", Permission.ServerAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/server/messages/global", new { message }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Overlong_pokes_and_negative_bans_are_rejected_by_validation()
    {
        var client = await Factory.CreateUserClient("mod", Permission.ClientAdmin);

        var poke = await client.PostAsJsonAsync("/api/v1/server/clients/1/poke", new { message = new string('x', 101) }, Token);
        var ban = await client.PostAsJsonAsync("/api/v1/server/clients/1/ban", new { duration = -1 }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, poke.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ban.StatusCode);
    }

    [Fact]
    public async Task Volume_outside_0_to_100_is_rejected()
    {
        var response = await Factory.CreateAppClient().PutAsJsonAsync("/api/v1/audiobot/volume", new { volume = 150 }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Only_SuperAdmins_may_assign_the_TeamSpeak_admin_group(bool isSuperAdmin)
    {
        var client = await Factory.CreateUserClient("mod", isSuperAdmin ? [Permission.SuperAdmin] : [Permission.ClientAdmin]);

        await client.PostAsJsonAsync("/api/v1/server/clients/5/permissions", new { serverGroupId = 6 }, Token);

        await Factory.ClientService.Received(1).UpdateClientServerGroup(5, 6, UpdatePermissionAction.Add, isSuperAdmin);
    }

    [Fact]
    public async Task Health_endpoint_is_public()
    {
        var response = await Factory.CreateClient().GetAsync("/health", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await Factory.CreateClient().GetAsync("/api/v1/server/info", Token);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }
}
