using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.Server.Dto;

public class BanClientDto
{
    /// <summary>
    /// The ban duration in seconds, 0 bans permanently
    /// </summary>
    [Range(0, int.MaxValue)]
    public double Duration { get; set; }

    [StringLength(255)]
    public string? Reason { get; set; }
}
