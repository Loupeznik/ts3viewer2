using DZarsky.TS3Viewer2.Domain.AudioBot.Dto;
using DZarsky.TS3Viewer2.Domain.Files.Dto;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Server.Dto;
using DZarsky.TS3Viewer2.Domain.Server.Enums;
using NSubstitute;

namespace DZarsky.TS3Viewer2.Api.Tests.Infrastructure;

public abstract class ApiTestBase : IAsyncLifetime
{
    protected TestApiFactory Factory { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await Factory.InitializeDatabase();
        StubExternalServices();
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private void StubExternalServices()
    {
        Factory.ClientService.GetClients(Arg.Any<bool?>()).Returns(new List<ClientDto>().ToApiResult());
        Factory.ClientService.KickClient(Arg.Any<int>(), Arg.Any<bool>()).Returns(ApiResultExtensions.ToApiResult());
        Factory.ClientService.BanClient(Arg.Any<int>(), Arg.Any<BanClientDto>(), Arg.Any<bool>()).Returns(ApiResultExtensions.ToApiResult());
        Factory.ClientService.PokeClient(Arg.Any<int>(), Arg.Any<PokeDto>()).Returns(ApiResultExtensions.ToApiResult());
        Factory.ClientService
            .UpdateClientServerGroup(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<UpdatePermissionAction>(), Arg.Any<bool>())
            .Returns(ApiResultExtensions.ToApiResult());
        Factory.ClientService.IsServerAdmin(Arg.Any<string>()).Returns(false);
        Factory.ClientService.SendPrivateMessage(Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        Factory.ServerService.GetServerInfo().Returns(new ServerInfoDto { Name = "Test server" }.ToApiResult());
        Factory.ServerService.GetServerGroups(Arg.Any<bool?>()).Returns(new List<ServerGroupDto>().ToApiResult());
        Factory.ServerService.SendGlobalMessage(Arg.Any<MessageDto>()).Returns(ApiResultExtensions.ToApiResult());

        Factory.ChannelService.GetChannels().Returns(new List<ChannelDto>().ToApiResult());
        Factory.ChannelService.SendMessage(Arg.Any<int>(), Arg.Any<MessageDto>()).Returns(ApiResultExtensions.ToApiResult());

        Factory.AudioBotService.GetCurrentVolume().Returns(new VolumeDto { Volume = 50 }.ToApiResult());
        Factory.AudioBotService.SetVolume(Arg.Any<VolumeDto>()).Returns(call => call.Arg<VolumeDto>().ToApiResult());
        Factory.AudioBotService.GetCurrentSong().Returns(new SongDto().ToApiResult());
        Factory.AudioBotService.PlaySong(Arg.Any<SongDto>()).Returns(new SongDto().ToApiResult());
        Factory.AudioBotService.StopPlayback().Returns(new SongDto().ToApiResult());
        Factory.AudioBotService.PausePlayback().Returns(new SongDto().ToApiResult());
        Factory.AudioBotService.MoveBotToChannel(Arg.Any<MoveBotDto>()).Returns(ApiResultExtensions.ToApiResult());
    }
}
