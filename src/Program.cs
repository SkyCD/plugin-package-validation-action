using System.IO.Compression;

if (args.Length != 1)
    throw new ArgumentException("Supply a package file or a directory containing exactly one .nupkg.");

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
Console.WriteLine("Selected package native paths passed validation.");
