using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.Dto;
using DZarsky.TS3Viewer2.Domain.Users.Models;
using NSubstitute;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed partial class UserTests : ApiTestBase
{
    private const string TeamSpeakUid = "abcDEF123+/=";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_with_valid_credentials_returns_a_token()
    {
        await Factory.CreateUser("alice", "correct-horse");

        var response = await Factory.CreateClient()
            .PostAsJsonAsync("/api/v1/users/auth/token", new { login = "alice", secret = "correct-horse" }, Token);

        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResult>(Token);
        Assert.False(string.IsNullOrWhiteSpace(token?.Token));
    }

    [Fact]
    public async Task App_login_with_the_app_secret_returns_a_token()
    {
        var response = await Factory.CreateClient().PostAsJsonAsync("/api/v1/users/auth/token",
            new { login = TestApiFactory.AppLogin, secret = TestApiFactory.AppSecret }, Token);

        response.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("alice", "wrong-password")]
    [InlineData("nobody", "correct-horse")]
    [InlineData("inactive", "correct-horse")]
    public async Task Failed_login_returns_401_without_revealing_the_reason(string login, string password)
    {
        await Factory.CreateUser("alice", "correct-horse");
        await Factory.CreateUser("inactive", "correct-horse", isActive: false);

        var response = await Factory.CreateClient()
            .PostAsJsonAsync("/api/v1/users/auth/token", new { login, secret = password }, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("NotFound", body);
        Assert.DoesNotContain("Inactive", body);
    }

    [Fact]
    public async Task Self_registration_with_the_code_sent_over_TeamSpeak_creates_a_user_without_permissions()
    {
        var code = await RequestCode(TeamSpeakUid);

        var response = await Register(TeamSpeakUid, code, [Permission.SuperAdmin]);

        response.EnsureSuccessStatusCode();
        var user = await Factory.FindUser(TeamSpeakUid);
        Assert.NotNull(user);
        Assert.Empty(user.Roles);
    }

    [Fact]
    public async Task Self_registration_of_a_TeamSpeak_server_admin_grants_SuperAdmin()
    {
        Factory.ClientService.IsServerAdmin(TeamSpeakUid).Returns(true);
        var code = await RequestCode(TeamSpeakUid);

        var response = await Register(TeamSpeakUid, code);

        response.EnsureSuccessStatusCode();
        var user = await Factory.FindUser(TeamSpeakUid);
        Assert.Equal([Permission.SuperAdmin], user!.Roles.Select(x => x.Permission));
    }

    [Fact]
    public async Task Self_registration_without_a_valid_code_is_rejected()
    {
        Factory.ClientService.IsServerAdmin(TeamSpeakUid).Returns(true);
        await RequestCode(TeamSpeakUid);

        var withoutCode = await Register(TeamSpeakUid, null);
        var wrongCode = await Register(TeamSpeakUid, "000000x");

        Assert.Equal(HttpStatusCode.BadRequest, withoutCode.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrongCode.StatusCode);
        Assert.Null(await Factory.FindUser(TeamSpeakUid));
    }

    [Fact]
    public async Task Registration_code_is_single_use()
    {
        var code = await RequestCode(TeamSpeakUid);
        (await Register(TeamSpeakUid, code)).EnsureSuccessStatusCode();
        await Factory.DeleteUser(TeamSpeakUid);

        var reused = await Register(TeamSpeakUid, code);

        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Null(await Factory.FindUser(TeamSpeakUid));
    }

    [Fact]
    public async Task Five_wrong_codes_lock_the_registration_even_for_the_correct_code()
    {
        var code = await RequestCode(TeamSpeakUid);

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Register(TeamSpeakUid, "999999" == code ? "999998" : "999999")).StatusCode);
        }

        var withCorrectCode = await Register(TeamSpeakUid, code);
        var newCodeRequest = await Factory.CreateAppClient()
            .PostAsJsonAsync("/api/v1/users/registration/code", new { login = TeamSpeakUid }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, withCorrectCode.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, newCodeRequest.StatusCode);
    }

    [Fact]
    public async Task Registration_fails_safely_when_the_TeamSpeak_admin_status_is_unknown()
    {
        Factory.ClientService.IsServerAdmin(TeamSpeakUid).Returns((bool?)null);
        var code = await RequestCode(TeamSpeakUid);

        var response = await Register(TeamSpeakUid, code);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Null(await Factory.FindUser(TeamSpeakUid));
    }

    [Fact]
    public async Task Requesting_a_code_for_a_client_that_is_not_connected_returns_404()
    {
        Factory.ClientService.SendPrivateMessage(TeamSpeakUid, Arg.Any<string>()).Returns(false);

        var response = await Factory.CreateAppClient()
            .PostAsJsonAsync("/api/v1/users/registration/code", new { login = TeamSpeakUid }, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task User_without_ApiUserAdmin_cannot_create_users()
    {
        var client = await Factory.CreateUserClient("plain");

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new UserDto { Login = "evil", Secret = "password123", Permissions = [Permission.SuperAdmin] }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(await Factory.FindUser("evil"));
    }

    [Theory]
    [InlineData(Permission.SuperAdmin)]
    [InlineData(Permission.ServerAdmin)]
    public async Task ApiUserAdmin_cannot_grant_permissions_it_does_not_hold(Permission permission)
    {
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new UserDto { Login = "new-user", Secret = "password123", Permissions = [permission] }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ApiUserAdmin_can_create_users_with_permissions_it_holds()
    {
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin, Permission.ClientAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new UserDto { Login = "new-user", Secret = "password123", Permissions = [Permission.ClientAdmin] }, Token);

        response.EnsureSuccessStatusCode();
        Assert.Equal([Permission.ClientAdmin], (await Factory.FindUser("new-user"))!.Roles.Select(x => x.Permission));
    }

    [Fact]
    public async Task ApiUserAdmin_cannot_create_an_account_for_a_TeamSpeak_server_admin()
    {
        Factory.ClientService.IsServerAdmin(TeamSpeakUid).Returns(true);
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new UserDto { Login = TeamSpeakUid, Secret = "password123" }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_duplicate_user_returns_409()
    {
        await Factory.CreateUser("taken");
        var client = await Factory.CreateUserClient("super", Permission.SuperAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/users", new UserDto { Login = "taken", Secret = "password123" }, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ApiUserAdmin_cannot_escalate_itself_to_SuperAdmin()
    {
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);
        var self = await Factory.FindUser("user-admin");

        var response = await client.PutAsJsonAsync($"/api/v1/users/{self!.Id}", new UserInfoDto
        {
            Id = self.Id,
            Login = self.Login,
            IsActive = true,
            Roles = [new UserRoleDto { Permission = Permission.ApiUserAdmin }, new UserRoleDto { Permission = Permission.SuperAdmin }]
        }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain(Permission.SuperAdmin, (await Factory.FindUser("user-admin"))!.Roles.Select(x => x.Permission));
    }

    [Fact]
    public async Task Updating_with_a_mismatched_route_id_returns_400()
    {
        var target = await Factory.CreateUser("target");
        var client = await Factory.CreateUserClient("super", Permission.SuperAdmin);

        var response = await client.PutAsJsonAsync($"/api/v1/users/{target.Id}",
            new UserInfoDto { Id = target.Id + 100, IsActive = true }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ApiUserAdmin_cannot_modify_or_delete_SuperAdmins_or_the_app_user()
    {
        var superAdmin = await Factory.CreateUser("boss", permissions: Permission.SuperAdmin);
        var appUser = await Factory.FindUser(TestApiFactory.AppLogin);
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);

        var update = await client.PutAsJsonAsync($"/api/v1/users/{superAdmin.Id}", new UserInfoDto { IsActive = false }, Token);
        var deleteSuperAdmin = await client.DeleteAsync($"/api/v1/users/{superAdmin.Id}", Token);
        var deleteApp = await client.DeleteAsync($"/api/v1/users/{appUser!.Id}", Token);

        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deleteSuperAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deleteApp.StatusCode);
    }

    [Fact]
    public async Task ApiUserAdmin_cannot_deactivate_or_delete_users_with_permissions_it_lacks()
    {
        var target = await Factory.CreateUser("server-admin", permissions: Permission.ServerAdmin);
        var client = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);

        var deactivate = await client.PutAsJsonAsync($"/api/v1/users/{target.Id}",
            new UserInfoDto { IsActive = false, Roles = [new UserRoleDto { Permission = Permission.ServerAdmin }] }, Token);
        var delete = await client.DeleteAsync($"/api/v1/users/{target.Id}", Token);

        Assert.Equal(HttpStatusCode.Forbidden, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.True((await Factory.FindUser("server-admin"))!.IsActive);
    }

    [Fact]
    public async Task Only_a_SuperAdmin_can_manage_the_account_of_a_TeamSpeak_server_admin()
    {
        var target = await Factory.CreateUser(TeamSpeakUid);
        Factory.ClientService.IsServerAdmin(TeamSpeakUid).Returns(true);
        var userAdmin = await Factory.CreateUserClient("user-admin", Permission.ApiUserAdmin);
        var superAdmin = await Factory.CreateUserClient("super", Permission.SuperAdmin);
        var update = new UserInfoDto { IsActive = true, Roles = [new UserRoleDto { Permission = Permission.SuperAdmin }] };

        var byUserAdmin = await userAdmin.PutAsJsonAsync($"/api/v1/users/{target.Id}", update, Token);
        var bySuperAdmin = await superAdmin.PutAsJsonAsync($"/api/v1/users/{target.Id}", update, Token);

        Assert.Equal(HttpStatusCode.Forbidden, byUserAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, bySuperAdmin.StatusCode);
    }

    [Fact]
    public async Task Passwords_longer_than_72_bytes_are_rejected()
    {
        var client = await Factory.CreateUserClient("super", Permission.SuperAdmin);

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new UserDto { Login = "long-password", Secret = new string('ř', 40) }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_can_update_roles_and_deactivate_users()
    {
        var target = await Factory.CreateUser("target", permissions: Permission.ClientAdmin);
        var client = await Factory.CreateUserClient("super", Permission.SuperAdmin);

        var response = await client.PutAsJsonAsync($"/api/v1/users/{target.Id}", new UserInfoDto
        {
            Id = target.Id,
            IsActive = false,
            Roles = [new UserRoleDto { Permission = Permission.ChannelAdmin }]
        }, Token);

        response.EnsureSuccessStatusCode();
        var updated = await Factory.FindUser("target");
        Assert.False(updated!.IsActive);
        Assert.Equal([Permission.ChannelAdmin], updated.Roles.Select(x => x.Permission));
    }

    [Fact]
    public async Task Deactivating_a_user_invalidates_its_existing_token()
    {
        var target = await Factory.CreateUser("target", permissions: Permission.ApiUserAdmin);
        var targetClient = Factory.CreateClientWithToken(Factory.CreateToken("target", nameof(UserType.User), Permission.ApiUserAdmin));
        var admin = await Factory.CreateUserClient("super", Permission.SuperAdmin);

        (await targetClient.GetAsync("/api/v1/users", Token)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/v1/users/{target.Id}", new UserInfoDto { IsActive = false }, Token)).EnsureSuccessStatusCode();

        var afterDeactivation = await targetClient.GetAsync("/api/v1/users", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, afterDeactivation.StatusCode);
    }

    [Fact]
    public async Task Revoked_permissions_take_effect_before_the_token_expires()
    {
        await Factory.CreateUser("target");
        var tokenWithStalePermission = Factory.CreateToken("target", nameof(UserType.User), Permission.ApiUserAdmin);

        var response = await Factory.CreateClientWithToken(tokenWithStalePermission).GetAsync("/api/v1/users", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Tokens_signed_with_another_key_are_rejected()
    {
        await using var otherFactory = new TestApiFactory();
        await otherFactory.InitializeDatabase();
        var foreignToken = otherFactory.CreateToken(TestApiFactory.AppLogin, nameof(UserType.App));

        var response = await Factory.CreateClientWithToken(foreignToken).GetAsync("/api/v1/files", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> RequestCode(string login)
    {
        string? sentMessage = null;
        Factory.ClientService.SendPrivateMessage(login, Arg.Do<string>(message => sentMessage = message)).Returns(true);

        var response = await Factory.CreateAppClient()
            .PostAsJsonAsync("/api/v1/users/registration/code", new { login }, Token);

        response.EnsureSuccessStatusCode();
        Assert.NotNull(sentMessage);

        return CodePattern().Match(sentMessage).Value;
    }

    private Task<HttpResponseMessage> Register(string login, string? code, IList<Permission>? permissions = null) =>
        Factory.CreateAppClient().PostAsJsonAsync("/api/v1/users", new UserDto
        {
            Login = login,
            Secret = "password123",
            VerificationCode = code,
            Permissions = permissions ?? []
        }, Token);

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex CodePattern();
}
