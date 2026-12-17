namespace DZarsky.TS3Viewer2.Domain.Files.Constants;

public static class FileConstants
{
    public const long MaxFileSize = 30 * 1024 * 1024;

    public const int MaxFilesPerUpload = 10;

    public static readonly IReadOnlySet<string> AllowedMimeTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg",
        "audio/mp4",
        "audio/x-m4a",
        "audio/ogg",
        "audio/vorbis",
        "audio/vnd.wav",
        "audio/x-wav",
        "audio/wav",
        "audio/flac",
        "audio/x-flac"
    };

    public static readonly IReadOnlySet<string> AllowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3",
        ".m4a",
        ".ogg",
        ".oga",
        ".opus",
        ".wav",
        ".flac"
    };
}
