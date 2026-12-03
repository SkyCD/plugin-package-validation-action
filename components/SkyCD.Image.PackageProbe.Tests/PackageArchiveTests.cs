using System.IO.Compression;
using System.Text;
using Xunit;

namespace SkyCD.Image.PackageProbe.Tests;

public sealed class PackageArchiveTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("image-archive-tests-").FullName;

    private string Package(string path = "lib/net10.0/entry.dll", string? second = null, string id = ImagePackageProbe.PluginId, string version = "1.2.3", bool symlink = false)
    {
        var package = Path.Combine(root, ImagePackageProbe.PluginId + ".1.2.3.nupkg");
        using var archive = ZipFile.Open(package, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(archive.CreateEntry("Image.nuspec", CompressionLevel.NoCompression).Open()))
            writer.Write($"<package><metadata><id>{id}</id><version>{version}</version></metadata></package>");
        var entry = archive.CreateEntry(path, CompressionLevel.NoCompression);
        if (symlink)
            entry.ExternalAttributes = 0xA000 << 16;
        using (var writer = new StreamWriter(entry.Open()))
            writer.Write("managed-payload");
        if (second is not null)
            archive.CreateEntry(second);
        return package;
    }

    [Fact]
    public void ValidPackagePassesIntegrityChecks() => PackageInspector.Inspect(Package(), ImagePackageProbe.PluginId, "1.2.3");

    [Theory]
    [InlineData("../escape.dll")]
    [InlineData("lib/../escape.dll")]
    [InlineData("lib\\..\\escape.dll")]
    [InlineData("C:/escape.dll")]
    [InlineData("/escape.dll")]
    public void UnsafePathsFailBeforeExtraction(string path) =>
        Assert.Throws<InvalidDataException>(() => PackageInspector.Inspect(Package(path), ImagePackageProbe.PluginId, "1.2.3"));

    [Fact]
    public void CaseInsensitiveDuplicatesFail() => Assert.Throws<InvalidDataException>(() =>
        PackageInspector.Inspect(Package("lib/Entry.dll", "lib/entry.dll"), ImagePackageProbe.PluginId, "1.2.3"));

    [Fact]
    public void SymbolicLinkFails() => Assert.Throws<InvalidDataException>(() =>
        PackageInspector.Inspect(Package(symlink: true), ImagePackageProbe.PluginId, "1.2.3"));

    [Theory]
    [InlineData("Wrong.Plugin", "1.2.3")]
    [InlineData(ImagePackageProbe.PluginId, "1.2.4")]
    public void IdentityMismatchFails(string id, string version) => Assert.Throws<InvalidDataException>(() =>
        PackageInspector.Inspect(Package(id: id, version: version), ImagePackageProbe.PluginId, "1.2.3"));

    [Fact]
    public void TamperedZipPayloadFailsCrcVerification()
    {
        var package = Package();
        var bytes = File.ReadAllBytes(package);
        var offset = bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes("managed-payload"));
        Assert.True(offset >= 0);
        bytes[offset] ^= 0x01;
        File.WriteAllBytes(package, bytes);
        Assert.Throws<InvalidDataException>(() => PackageInspector.Inspect(package, ImagePackageProbe.PluginId, "1.2.3"));
    }

    public void Dispose() => Directory.Delete(root, true);
}
