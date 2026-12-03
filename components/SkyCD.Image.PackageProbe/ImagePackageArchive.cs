using System.Text.RegularExpressions;

namespace SkyCD.Image.PackageProbe;

internal static class ImagePackageArchive
{
    public const long MiB = 1024 * 1024;
    public static bool IsVersion(string value) => Regex.IsMatch(value, @"\A[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");
}
