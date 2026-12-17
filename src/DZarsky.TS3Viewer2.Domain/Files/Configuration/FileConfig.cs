namespace DZarsky.TS3Viewer2.Domain.Files.Configuration
{
    public class FileConfig
    {
        public string? BasePath { get; set; }

        /// <summary>
        /// Uploads are rejected once the files directory holds this many megabytes
        /// </summary>
        public long MaxTotalSizeMb { get; set; } = 2048;
    }
}
