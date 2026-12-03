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

    async Task Check(string entry, bool expectedSuccess)
    {
        var package = Path.Combine(root, Guid.NewGuid().ToString("N") + ".nupkg");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry(entry).Open()))
            writer.Write("fixture");

        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(validator);
        start.ArgumentList.Add(package);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start validator.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if ((process.ExitCode == 0) != expectedSuccess)
            throw new InvalidOperationException($"Unexpected result for {entry}: {await output} {await error}");
    }
    Console.WriteLine("All native path validation cases passed.");
}
finally
{
    Directory.Delete(root, true);
}
