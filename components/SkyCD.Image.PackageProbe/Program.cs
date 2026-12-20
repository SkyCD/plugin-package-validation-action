using SkyCD.Image.PackageProbe;
using System.Runtime.InteropServices;

if (args.Length is < 1 or > 2 || !OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
    throw new InvalidDataException("The installed Image probe requires a package path and Windows x64.");
await ImagePackageProbe.RunAsync(args[0], args.Length == 2 ? args[1] : null);
Console.WriteLine("Selected Image package passed installed SVG/SVGZ validation.");
