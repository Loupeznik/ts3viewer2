using DZarsky.TS3Viewer2.Domain.Server.Dto;
using TeamSpeak3QueryApi.Net.Specialized.Responses;

namespace DZarsky.TS3Viewer2.Domain.Server.Mappings;

public static class ServerMappings
{
    public static ClientDto ToDto(this GetClientInfo client) => new()
    {
        Id = client.Id,
        ChannelId = client.ChannelId,
        DatabaseId = client.DatabaseId,
        NickName = client.NickName,
        Type = client.Type
    };

    public static ClientDetailDto ToDto(this GetClientDetailedInfo detail) => new()
    {
        Version = detail.Version,
        Plattform = detail.Plattform,
        Description = detail.Description,
        InputMuted = detail.InputMuted,
        OutputMuted = detail.OutputMuted,
        OutputOnlyMuted = detail.OutputOnlyMuted,
        IsRecording = detail.IsRecording,
        ServerGroupIds = detail.ServerGroupIds,
        ChannelGroupsIds = detail.ChannelGroupsIds,
        TotalConnectionCount = detail.TotalConnectionCount,
        Away = detail.Away,
        AwayMessage = detail.AwayMessage
    };

    public static ChannelDto ToDto(this GetChannelListInfo channel) => new()
    {
        Id = channel.Id,
        ParentChannelId = channel.ParentChannelId,
        Order = channel.Order,
        Name = channel.Name ?? string.Empty,
        Topic = channel.Topic ?? string.Empty,
        IsDefaultChannel = channel.IsDefaultChannel,
        HasPassword = channel.HasPassword,
        IsPermanent = channel.IsPermanent,
        IsSemiPermanent = channel.IsSemiPermanent,
        Codec = channel.Codec,
        CodecQuality = channel.CodecQuality,
        NeededTalkPower = channel.NeededTalkPower,
        IconId = channel.IconId,
        DurationEmpty = channel.DurationEmpty.ToString(),
        TotalFamilyClients = channel.TotalFamilyClients,
        MaxClients = channel.MaxClients,
        MaxFamilyClients = channel.MaxFamilyClients,
        TotalClients = channel.TotalClients,
        NeededSubscribePower = channel.NeededSubscribePower
    };

    public static ServerInfoDto ToDto(this GetServerListInfo server) => new()
    {
        Id = server.Id,
        Status = server.Status,
        ClientsOnline = server.ClientsOnline,
        QueriesOnline = server.QueriesOnline,
        MaxClients = server.MaxClients,
        Uptime = server.Uptime.ToString(@"d\.hh\:mm\:ss"),
        Name = server.Name
    };

    public static ServerGroupDto ToDto(this GetServerGroupListInfo group) => new()
    {
        Id = group.Id,
        Name = group.Name,
        ServerGroupType = group.ServerGroupType
    };
}
