using System.ComponentModel.DataAnnotations;

namespace DZarsky.TS3Viewer2.Domain.AudioBot.Dto;

public class SongDto
{
    [StringLength(2048)]
    public string? Link { get; set; }

    public string? Title { get; set; }

    public string? AudioType { get; set; }

    public bool Paused { get; set; }
}
