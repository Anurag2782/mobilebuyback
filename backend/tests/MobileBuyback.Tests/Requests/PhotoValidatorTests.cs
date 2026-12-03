using MobileBuyback.Api.Requests;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class PhotoValidatorTests
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 };
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
    private static readonly byte[] Webp = { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' };
    private const long FiveMb = 5 * 1024 * 1024;

    private static List<string> Check(string name, string mime, long len, byte[] header, int max = 5) =>
        PhotoValidator.Validate(new[] { new PhotoCheck(name, mime, len, header) }, max, FiveMb);

    [Fact] public void Real_jpeg_png_and_webp_are_accepted()
    {
        Assert.Empty(Check("a.jpg", "image/jpeg", 1000, Jpeg));
        Assert.Empty(Check("a.PNG", "image/png", 1000, Png));
        Assert.Empty(Check("a.webp", "image/webp", 1000, Webp));
    }

    [Fact] public void Disallowed_extension_is_rejected() => Assert.Equal(1, Check("virus.exe", "application/octet-stream", 1000, Jpeg).Count);
    [Fact] public void Html_renamed_to_jpg_is_rejected_by_signature() => Assert.Equal(1, Check("x.jpg", "image/jpeg", 1000, "<html>test</html>"u8.ToArray()).Count);
    [Fact] public void Mime_type_must_match_extension() => Assert.Equal(1, Check("a.png", "image/jpeg", 1000, Png).Count);
    [Fact] public void Oversized_file_is_rejected() => Assert.Equal(1, Check("a.jpg", "image/jpeg", FiveMb + 1, Jpeg).Count);
    [Fact] public void Empty_file_is_rejected() => Assert.Equal(1, Check("a.jpg", "image/jpeg", 0, Jpeg).Count);

    [Fact] public void Too_many_files_are_rejected()
    {
        var many = Enumerable.Range(0, 6).Select(i => new PhotoCheck($"{i}.jpg", "image/jpeg", 1000, Jpeg)).ToList();
        Assert.Equal(1, PhotoValidator.Validate(many, 5, FiveMb).Count);
    }

    [Fact] public void Path_tricks_in_the_file_name_are_ignored() =>
        Assert.Empty(Check("../../etc/photo.jpg", "image/jpeg", 1000, Jpeg));

    [Fact] public void Stored_extension_is_normalised() { Assert.Equal(".jpg", PhotoValidator.SafeExtension("X.JPEG")); Assert.Equal(".png", PhotoValidator.SafeExtension("x.png")); }
}
