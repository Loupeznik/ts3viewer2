using System.Net;
using System.Net.Http.Json;
using System.Text;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using DZarsky.TS3Viewer2.Domain.Files.Dto;
using DZarsky.TS3Viewer2.Domain.Users.Models;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class FileTests : ApiTestBase
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Uploading_an_mp3_stores_it_under_a_sanitised_name()
    {
        var result = await Upload(("Můj Song!.mp3", Mp3Bytes()));

        Assert.Equal(["muj_song_.mp3"], result.Successful);
        Assert.True(File.Exists(Path.Combine(Factory.FilesDirectory, "muj_song_.mp3")));
        Assert.Equal(Mp3Bytes(), await File.ReadAllBytesAsync(Path.Combine(Factory.FilesDirectory, "muj_song_.mp3"), Token));
    }

    [Theory]
    [InlineData("script.mp3", "not audio at all")]
    [InlineData("song.php", null)]
    public async Task Uploads_that_are_not_allowed_audio_files_are_rejected(string fileName, string? content)
    {
        var bytes = content is null ? Mp3Bytes() : Encoding.UTF8.GetBytes(content);

        var result = await Upload((fileName, bytes));

        Assert.Empty(result.Successful);
        Assert.Equal([fileName], result.Failed);
        Assert.Empty(Directory.GetFiles(Factory.FilesDirectory));
    }

    [Fact]
    public async Task Uploading_an_existing_file_does_not_overwrite_it()
    {
        await File.WriteAllTextAsync(Path.Combine(Factory.FilesDirectory, "song.mp3"), "original", Token);

        var result = await Upload(("song.mp3", Mp3Bytes()));

        Assert.Equal(["song.mp3"], result.Failed);
        Assert.Equal("original", await File.ReadAllTextAsync(Path.Combine(Factory.FilesDirectory, "song.mp3"), Token));
    }

    [Fact]
    public async Task Concurrent_uploads_cannot_exceed_the_storage_quota()
    {
        const long quotaBytes = 2048L * 1024 * 1024;
        const int uploadBytes = 64 * 1024;

        await using (var filler = new FileStream(Path.Combine(Factory.FilesDirectory, "filler.mp3"), FileMode.CreateNew))
        {
            filler.SetLength(quotaBytes - uploadBytes - 1024);
        }

        var content = Mp3Bytes().Concat(new byte[uploadBytes - Mp3Bytes().Length]).ToArray();

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Upload(($"song{i}.mp3", content))));

        Assert.Single(results.SelectMany(x => x.Successful));
        Assert.Equal(3, results.Sum(x => x.Failed.Count));
    }

    [Fact]
    public async Task Listing_files_does_not_expose_server_paths()
    {
        await File.WriteAllBytesAsync(Path.Combine(Factory.FilesDirectory, "song.mp3"), Mp3Bytes(), Token);

        var body = await Factory.CreateAppClient().GetStringAsync("/api/v1/files", Token);

        Assert.Contains("song.mp3", body);
        Assert.DoesNotContain(Factory.FilesDirectory, body);
    }

    [Theory]
    [InlineData("..%2F..%2Fescaped.mp3")]
    [InlineData("%2Ftmp%2Fescaped.mp3")]
    [InlineData("..")]
    [InlineData("sub%2Fescaped.mp3")]
    [InlineData("renamed.exe")]
    public async Task Renaming_outside_the_files_directory_or_to_a_disallowed_type_is_rejected(string newFileName)
    {
        await File.WriteAllBytesAsync(Path.Combine(Factory.FilesDirectory, "song.mp3"), Mp3Bytes(), Token);
        var client = await Factory.CreateUserClient("dj", Permission.AudioBotAdmin);

        var response = await client.PutAsync($"/api/v1/files/song.mp3/rename?newFileName={newFileName}", null, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(File.Exists(Path.Combine(Factory.FilesDirectory, "song.mp3")));
    }

    [Fact]
    public async Task Renaming_and_deleting_a_file_works_inside_the_files_directory()
    {
        await File.WriteAllBytesAsync(Path.Combine(Factory.FilesDirectory, "song.mp3"), Mp3Bytes(), Token);
        var client = await Factory.CreateUserClient("dj", Permission.AudioBotAdmin);

        (await client.PutAsync("/api/v1/files/song.mp3/rename?newFileName=renamed.mp3", null, Token)).EnsureSuccessStatusCode();
        Assert.True(File.Exists(Path.Combine(Factory.FilesDirectory, "renamed.mp3")));

        (await client.DeleteAsync("/api/v1/files/renamed.mp3", Token)).EnsureSuccessStatusCode();
        Assert.Empty(Directory.GetFiles(Factory.FilesDirectory));
    }

    [Fact]
    public async Task Deleting_a_missing_file_returns_404_and_traversal_never_deletes_anything()
    {
        var client = await Factory.CreateUserClient("dj", Permission.AudioBotAdmin);

        var missing = await client.DeleteAsync("/api/v1/files/missing.mp3", Token);
        var traversal = await client.DeleteAsync("/api/v1/files/%2E%2E", Token);
        var encodedSlash = await client.DeleteAsync("/api/v1/files/..%2Ftest.db", Token);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        // Kestrel normalises an encoded ".." segment away and keeps "%2F" encoded, so neither request can leave
        // the files directory: the first never matches the route, the second is treated as a literal file name.
        Assert.NotEqual(HttpStatusCode.OK, traversal.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, encodedSlash.StatusCode);
        Assert.True(File.Exists(Path.Combine(Factory.FilesDirectory, "..", "test.db")));
    }

    private async Task<AddFilesResultDto> Upload(params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();

        foreach (var (name, content) in files)
        {
            form.Add(new ByteArrayContent(content), "files", name);
        }

        var response = await Factory.CreateAppClient().PostAsync("/api/v1/files", form, Token);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<AddFilesResultDto>(Token))!;
    }

    /// <summary>
    /// An ID3v2 header followed by MPEG audio frame headers, enough for libmagic to report audio/mpeg
    /// </summary>
    private static byte[] Mp3Bytes()
    {
        var bytes = new List<byte> { 0x49, 0x44, 0x33, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

        for (var i = 0; i < 8; i++)
        {
            bytes.AddRange([0xFF, 0xFB, 0x90, 0x64]);
            bytes.AddRange(new byte[413]);
        }

        return bytes.ToArray();
    }
}
