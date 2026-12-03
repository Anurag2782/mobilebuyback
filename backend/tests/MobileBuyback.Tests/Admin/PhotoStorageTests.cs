using Microsoft.Extensions.Options;
using MobileBuyback.Api.Requests;
using Xunit;

namespace MobileBuyback.Tests.Admin;

public class PhotoStorageTests
{
    private static (PhotoStorage storage, string dir) Create()
    {
        var dir = Path.Combine(Path.GetTempPath(), "mbb-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "abc.jpg"), "x");
        return (new PhotoStorage(Options.Create(new UploadOptions { Path = dir })), dir);
    }

    [Fact] public void Existing_plain_file_name_resolves()
    {
        var (s, dir) = Create();
        Assert.True(s.TryResolve("abc.jpg", out var full));
        Assert.Equal(Path.Combine(dir, "abc.jpg"), full);
    }

    [Fact] public void Missing_file_does_not_resolve() { var (s, _) = Create(); Assert.False(s.TryResolve("nope.jpg", out _)); }

    [Fact] public void Path_traversal_is_refused()
    {
        var (s, dir) = Create();
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(dir)!, "secret.txt"), "secret");
        Assert.False(s.TryResolve("../secret.txt", out _));
        Assert.False(s.TryResolve("..\\secret.txt", out _) && Path.DirectorySeparatorChar == '\\');
        Assert.False(s.TryResolve("/etc/passwd", out _));
        Assert.False(s.TryResolve("", out _));
    }
}
