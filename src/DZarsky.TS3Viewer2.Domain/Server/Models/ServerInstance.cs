namespace DZarsky.TS3Viewer2.Domain.Server.Models;

public class ServerInstance
{
    public string? Host { get; set; }

    public int Port { get; set; }

    public string? Login { get; set; }

    public string? Token { get; set; }

    public int ServerId { get; set; }

    /// <summary>
    /// Members of this TeamSpeak server group may register as SuperAdmin
    /// </summary>
    public string AdminGroupName { get; set; } = "Server Admin";

    /// <summary>
    /// Server groups that non-SuperAdmins may assign or remove. Empty allows every regular group except the admin group.
    /// </summary>
    public List<int> AssignableGroupIds { get; set; } = [];
}
