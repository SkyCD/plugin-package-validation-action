using System.Diagnostics;
using System.IO.Compression;

var validator = Path.GetFullPath(args.Single());
var root = Path.Combine(Path.GetTempPath(), "native-path-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    await Check("lib/net10.0/runtimes/win-x64/native/libSkiaSharp.dll", true);
    await Check("lib/net10.0/runtimes/linux-arm64/native/libSkiaSharp.so", true);
    await Check("lib/net10.0/runtimes/win-x64/native/win-x64/native/libSkiaSharp.dll", false);
    await Check("lib/net10.0/runtimes/linux-arm64/native/linux-arm64/native/libSkiaSharp.so", false);
    await Check(@"lib\net10.0\runtimes\osx-x64\native\osx-x64\native\lib.dylib", false);
    await Check("lib/net10.0/runtimes/win-x64/native/linux-x64/native/lib.dll", true);
    await Check("lib/net10.0/runtimes/win-x64/native/win-x64/native", true);
    await CheckVideo(true);
    await CheckVideo(false);
    await CheckManifest(true);
    await CheckManifest(false);

    async Task CheckVideo(bool includeSecond)
    {
        var entries = new List<(string, string)> { ("lib/net10.0/runtimes/win-x64/native/OpenCvSharpExtern.dll", "fixture") };
        if (includeSecond)
            entries.Add(("lib/net10.0/runtimes/win-x64/native/opencv_videoio_ffmpeg4130_64.dll", "fixture"));
        await Run(entries, includeSecond, "video-windows-x64", "Plugin.Video");
    }

    async Task CheckManifest(bool includeNative)
    {
        const string manifest = """{"runtimeTarget":{"name":"target"},"targets":{"target":{"library":{"runtimeTargets":{"runtimes/win-x64/native/lib.dll":{}}}}}}""";
        var entries = new List<(string, string)> { ("lib/net10.0/Plugin.Image.deps.json", manifest) };
        if (includeNative)
            entries.Add(("lib/net10.0/runtimes/win-x64/native/lib.dll", "fixture"));
        await Run(entries, includeNative, "windows-x64-dependencies", "Plugin.Image");
    }

    Task Check(string entry, bool expectedSuccess) => Run([(entry, "fixture")], expectedSuccess, "paths", "");

    async Task Run(IEnumerable<(string Name, string Content)> entries, bool expectedSuccess, string mode, string packageId)
    {
        var package = Path.Combine(root, Guid.NewGuid().ToString("N") + ".nupkg");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
            foreach (var (name, content) in entries)
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open()))
                    writer.Write(content);

        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(validator);
        start.ArgumentList.Add(package);
        start.ArgumentList.Add(mode);
        start.ArgumentList.Add(packageId);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start validator.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if ((process.ExitCode == 0) != expectedSuccess)
            throw new InvalidOperationException($"Unexpected result for {mode}: {await output} {await error}");
    }
    Console.WriteLine("All native path validation cases passed.");
}
finally
{
    Directory.Delete(root, true);
}
