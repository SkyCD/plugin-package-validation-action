using System.IO.Compression;

if (args.Length is < 1 or > 3)
    throw new ArgumentException("Supply a package path, optional validation mode, and optional package ID.");

var path = args[0];
if (Directory.Exists(path))
{
    var packages = Directory.GetFiles(path, "*.nupkg", SearchOption.TopDirectoryOnly);
    if (packages.Length != 1)
        throw new InvalidDataException("The selected package directory must contain exactly one .nupkg.");
    path = packages[0];
}

using var archive = ZipFile.OpenRead(path);
foreach (var entry in archive.Entries)
{
    var name = entry.FullName.Replace('\\', '/');
    var parts = name.Split('/');
    for (var index = 0; index + 4 < parts.Length; index++)
    {
        if (parts[index].Equals("runtimes", StringComparison.OrdinalIgnoreCase)
            && parts[index + 2].Equals("native", StringComparison.OrdinalIgnoreCase)
            && parts[index + 3].Equals(parts[index + 1], StringComparison.OrdinalIgnoreCase)
            && parts[index + 4].Equals("native", StringComparison.OrdinalIgnoreCase)
            && (index + 5 < parts.Length || name.EndsWith('/')))
            throw new InvalidDataException($"Duplicated native runtime directory in package: {name}");
    }
}
var mode = args.Length > 1 ? args[1] : "paths";
if (mode == "windows-x64-dependencies")
{
    var packageId = args.Length > 2 ? args[2] : "";
    var manifests = archive.Entries.Where(entry => entry.Name == packageId + ".deps.json").ToArray();
    if (packageId.Length == 0 || manifests.Length != 1 || manifests[0].Length > 1024 * 1024)
        throw new InvalidDataException("The package must contain one bounded plugin dependency manifest.");
    var manifest = manifests[0];
    using var stream = manifest.Open();
    using var document = System.Text.Json.JsonDocument.Parse(stream);
    var root = document.RootElement;
    var target = root.GetProperty("runtimeTarget").GetProperty("name").GetString()!;
    var prefix = manifest.FullName[..^manifest.Name.Length];
    var paths = root.GetProperty("targets").GetProperty(target).EnumerateObject()
        .SelectMany(library => library.Value.TryGetProperty("runtimeTargets", out var runtimes)
            ? runtimes.EnumerateObject().Select(runtime => runtime.Name) : [])
        .Where(name => name.StartsWith("runtimes/win-x64/native/", StringComparison.OrdinalIgnoreCase)
            && name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
    if (paths.Length == 0 || paths.Any(native => archive.GetEntry(prefix + native) is null))
        throw new InvalidDataException("A Windows x64 native dependency is missing from the package.");
}
else if (mode == "video-windows-x64")
{
    foreach (var library in new[] { "OpenCvSharpExtern.dll", "opencv_videoio_ffmpeg4130_64.dll" })
    {
        var entries = archive.Entries.Where(entry => entry.Name.Equals(library, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (entries.Length != 1 || entries[0].FullName != $"lib/net10.0/runtimes/win-x64/native/{library}")
            throw new InvalidDataException("The package must contain exactly one decoder at its expected Windows x64 path.");
    }
}
else if (mode != "paths")
    throw new InvalidDataException("Unknown package validation mode.");
Console.WriteLine("Selected package native paths passed validation.");
