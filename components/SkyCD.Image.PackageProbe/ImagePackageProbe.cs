#if FEATURE_NAMESPACES
using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.Plugins;
using SkyCD.SDK.Scanning.Metadata.Gathering;
using IMetadataGatherer = SkyCD.SDK.Scanning.Metadata.Gathering.IMetadataGathererCapability;
#elif COLLECTION_GATHERING
using SkyCD.SDK.Properties;
#elif CANONICAL_PREVIEW
using SkyCD.SDK.Capabilities.Properties;
#endif
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
#if !FEATURE_NAMESPACES
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Provisioning;
#endif

namespace SkyCD.Image.PackageProbe;

public static class ImagePackageProbe
{
    public const string PluginId = "SkyCD.Plugin.Metadata.Image";

    private const string XmpPluginId = "SkyCD.Plugin.Metadata.Xmp";

    public static async Task RunAsync(string package, string? xmpPackage = null)
    {
        var filename = Path.GetFileName(package);
        var version = filename.StartsWith(PluginId + ".", StringComparison.Ordinal) && filename.EndsWith(".nupkg", StringComparison.Ordinal)
            ? filename[(PluginId.Length + 1)..^6] : "";
        if (!ImagePackageArchive.IsVersion(version))
            throw new InvalidDataException("The selected Image package filename must contain a supported version.");
        PackageInspector.Inspect(package, PluginId, version);
        var configured = Environment.GetEnvironmentVariable("SKYCD_IMAGE_PROBE_DIRECTORY");
        if (configured is not null && Directory.Exists(configured))
            throw new InvalidDataException("The Image probe extraction directory must not already exist.");
        var root = configured is null ? Directory.CreateTempSubdirectory("image-installed-probe-") : Directory.CreateDirectory(configured);
        try
        {
            ZipFile.ExtractToDirectory(package, root.FullName);
            var entry = FindEntry(root.FullName);
            Assembly? xmpAssembly = null;
            object? xmpService = null;
            if (xmpPackage is not null)
            {
                var xmpFilename = Path.GetFileName(xmpPackage);
                var xmpVersion = xmpFilename.StartsWith(XmpPluginId + ".", StringComparison.Ordinal) && xmpFilename.EndsWith(".nupkg", StringComparison.Ordinal)
                    ? xmpFilename[(XmpPluginId.Length + 1)..^6] : "";
                if (!ImagePackageArchive.IsVersion(xmpVersion))
                    throw new InvalidDataException("The selected XMP package filename must contain a supported version.");
                PackageInspector.Inspect(xmpPackage, XmpPluginId, xmpVersion);
                var xmpRoot = root.CreateSubdirectory("xmp");
                ZipFile.ExtractToDirectory(xmpPackage, xmpRoot.FullName);
                var xmpEntry = FindEntry(xmpRoot.FullName, XmpPluginId);
                var xmpContext = new InstalledContext(xmpEntry);
                xmpAssembly = xmpContext.LoadFromAssemblyPath(xmpEntry);
                xmpService = Activator.CreateInstance(xmpAssembly.GetType(XmpPluginId + ".XmpMetadataPlugin", true)!);
            }
            var context = new InstalledContext(entry, xmpAssembly);
            var assembly = context.LoadFromAssemblyPath(entry);
            var metadata = CreateVectorMetadata(assembly.GetType(PluginId + ".VectorImagePlugin", true)!, xmpService);
            var preview = Activator.CreateInstance(assembly.GetType(PluginId + ".VectorImagePreviewPlugin", true)!)!;
            var svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="320" height="180" viewBox="0 0 320 180">
                  <metadata>
                    <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns:dc="http://purl.org/dc/elements/1.1/">
                      <rdf:Description rdf:about=""><dc:title><rdf:Alt><rdf:li xml:lang="x-default">Probe XMP title</rdf:li></rdf:Alt></dc:title></rdf:Description>
                    </rdf:RDF>
                  </metadata>
                  <rect width="320" height="180" fill="blue"/>
                </svg>
                """u8.ToArray();
            using var compressed = new MemoryStream();
            using (var gzip = new GZipStream(compressed, CompressionLevel.SmallestSize, true))
                gzip.Write(svg);
            var plain = await Read(".svg", svg);
            var zipped = await Read(".svgz", compressed.ToArray());
            if (!plain.AsSpan().SequenceEqual(zipped))
                throw new InvalidDataException("Installed SVGZ preview differs from the equivalent SVG preview.");

            async Task<byte[]> Read(string extension, byte[] input)
            {
#if UNIFIED_GATHERING
                var values = await GatherAsync((IMetadataGatherer)metadata, extension, input);
#if CANONICAL_PREVIEW
                if (!Equals(values.GetValueOrDefault(KnownPropertyKeys.Format), extension[1..])
                    || !Equals(values.GetValueOrDefault(KnownPropertyKeys.Width), 320L)
                    || !Equals(values.GetValueOrDefault(KnownPropertyKeys.Height), 180L))
#else
                if (!Equals(values.GetValueOrDefault("Format"), extension[1..])
                    || !Equals(values.GetValueOrDefault("Width"), 320L)
                    || !Equals(values.GetValueOrDefault("Height"), 180L))
#endif
                    throw new InvalidDataException("Installed vector metadata does not match the probe fixture.");
#if COLLECTION_GATHERING
                if (xmpService is not null && !Equals(values.GetValueOrDefault(KnownPropertyKeys.Title), "Probe XMP title"))
                    throw new InvalidDataException("Installed Image plugin did not use the declared XMP dependency.");
#endif

                var previewProperties = await GatherAsync((IMetadataGatherer)preview, extension, input);
#if COLLECTION_GATHERING
                if (previewProperties.GetValueOrDefault(KnownPropertyKeys.Thumbnail) is not byte[] thumbnail)
#elif CANONICAL_PREVIEW
                if (previewProperties.GetValueOrDefault(KnownPropertyKeys.Thumbnail) is not MediaPreviewArtifact artifact)
#else
                if (previewProperties.GetValueOrDefault(MetadataPropertyNames.Preview) is not MediaPreviewArtifact artifact)
#endif
                    throw new InvalidDataException($"Installed {extension} preview did not publish an image. {context.DependencyFailure}");
#else
                var item = new MediaItem(extension, "image/svg+xml", input.Length);
                var source = new MemorySource(input);
                var extraction = metadata switch
                {
                    IMetadataGatherer gatherer => await GatherVectorMetadataAsync(gatherer, item, source),
                    IMediaMetadataCapability legacy => await legacy.ExtractAsync(item, source, null, CancellationToken.None),
                    _ => throw new InvalidDataException("Installed vector plugin does not expose a metadata capability.")
                };
                var values = extraction.Values;
                if (values.Single(value => value.Key == "Format").Text != extension[1..]
                    || values.Single(value => value.Key == "Width").Integer != 320
                    || values.Single(value => value.Key == "Height").Integer != 180)
                    throw new InvalidDataException("Installed vector metadata does not match the probe fixture.");
                var artifacts = (await ((IMediaPreviewCapability)preview).GeneratePreviewAsync(item, new MemorySource(input), null, CancellationToken.None)).Artifacts;
                if (artifacts.Count != 1)
                    throw new InvalidDataException($"Installed {extension} preview returned {artifacts.Count} artifacts. {context.DependencyFailure}");
                var artifact = artifacts[0];
#endif
#if !COLLECTION_GATHERING
                if (artifact.ContentType != "image/jpeg")
                    throw new InvalidDataException("Installed vector preview is not a JPEG.");
                var thumbnail = artifact.Data.ToArray();
#endif
                if (JpegDimensions(thumbnail) != (320, 180))
                    throw new InvalidDataException("Installed vector preview is not the expected JPEG.");
                return thumbnail;
            }
        }
        finally
        {
            // Windows retains loaded DLLs until this short-lived probe process exits.
            if (!OperatingSystem.IsWindows())
                root.Delete(true);
        }
    }

#if UNIFIED_GATHERING
    private static async Task<Dictionary<string, object>> GatherAsync(IMetadataGatherer gatherer,
        string extension, byte[] bytes)
    {
        var name = "fixture" + extension;
#if !FEATURE_NAMESPACES
        var target = MetadataTarget.Text(name);
#endif
        using var source = new MemoryStream(bytes, writable: false);
#if COLLECTION_GATHERING
        using var input = new MetadataGatheringInput(name, source) { MimeType = "image/svg+xml" };
#else
        using var input = new MetadataGatheringInput(name, source);
#endif
#if CANONICAL_PREVIEW
        var properties = new Dictionary<string, object> { [KnownPropertyKeys.MimeType] = "image/svg+xml", ["Length"] = (long)bytes.Length };
#else
        var properties = new Dictionary<string, object> { ["ContentType"] = "image/svg+xml", ["Length"] = (long)bytes.Length };
#endif
#if COLLECTION_GATHERING
        if (!gatherer.IsSupported(input))
#else
        if (!gatherer.IsSupported(target, input, properties))
#endif
            throw new InvalidDataException("Installed vector gatherer rejected the probe fixture.");

#if FEATURE_NAMESPACES
        var result = await gatherer.GatherAsync(input, properties, CancellationToken.None);
#else
        var result = await gatherer.GatherAsync(target, properties, input, CancellationToken.None);
#endif
#if COLLECTION_GATHERING
        return result.Skipped
            ? throw new InvalidDataException("Installed vector gatherer skipped the probe fixture.")
            : properties;
#else
        return result.Succeeded
            ? properties
            : throw new InvalidDataException($"Installed vector gatherer failed. {result.Error}");
#endif
    }
#else
    private static async Task<MediaExtractionResult> GatherVectorMetadataAsync(IMetadataGatherer gatherer,
        MediaItem item, IMediaSource source)
    {
        var target = MetadataTarget.Text(item.Extension);
        var input = new MetadataGatheringInput { File = item, FileSource = source };
        if (!gatherer.IsSupported(target, input))
            throw new InvalidDataException("Installed vector gatherer rejected the probe fixture.");

        var result = await gatherer.GatherAsync(target, item.Properties, input, CancellationToken.None);
        return result is { Succeeded: true, Extraction: { } extraction }
            ? extraction
            : throw new InvalidDataException("Installed vector gatherer did not return typed metadata.");
    }
#endif

    public static object CreateVectorMetadata(Type metadataType, object? service = null)
    {
        var constructor = metadataType.GetConstructor([typeof(IPluginServiceContainer)]);
        return constructor is null
            ? Activator.CreateInstance(metadataType)!
            : constructor.Invoke([new ProbePluginServices(service)]);
    }

    private sealed class ProbePluginServices(object? service) : IPluginServiceContainer
    {
        public TService? GetService<TService>() where TService : class => service as TService;

        public object? GetService(string key) => null;
    }

    public static string FindEntry(string root, string pluginId = PluginId)
    {
        var entries = Directory.GetFiles(root, pluginId + ".dll", SearchOption.AllDirectories);
        if (entries.Length != 1 || !File.Exists(Path.ChangeExtension(entries[0], ".deps.json")))
            throw new InvalidDataException("The selected Image package must have one entry DLL with a dependency manifest.");
        return entries[0];
    }

    public static (int Width, int Height) JpegDimensions(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xff || bytes[1] != 0xd8)
            throw new InvalidDataException("The preview is not a JPEG.");
        var offset = 2;
        while (offset + 4 <= bytes.Length)
        {
            if (bytes[offset++] != 0xff)
                break;
            while (offset < bytes.Length && bytes[offset] == 0xff)
                offset++;
            if (offset >= bytes.Length)
                break;
            var marker = bytes[offset++];
            if (marker is 0xd9 or 0xda)
                break;
            if (offset + 2 > bytes.Length)
                break;
            var length = (bytes[offset] << 8) | bytes[offset + 1];
            if (length < 2 || length > bytes.Length - offset)
                break;
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 8)
                    break;
                return ((bytes[offset + 5] << 8) | bytes[offset + 6], (bytes[offset + 3] << 8) | bytes[offset + 4]);
            }
            offset += length;
        }
        throw new InvalidDataException("The preview JPEG has no valid frame dimensions.");
    }

    public sealed class InstalledContext(string entry, Assembly? dependency = null) : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver resolver = new(entry);
        private readonly string root = Path.GetDirectoryName(Path.GetFullPath(entry))!;
        public string? DependencyFailure { get; private set; }

        public string RequireInstalledPath(string? path)
        {
            if (path is null || !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).All(part => part != "..")
                || Path.IsPathRooted(Path.GetRelativePath(root, path)))
                throw new DllNotFoundException("Image dependencies must resolve inside the selected extracted package.");
            return path;
        }

        protected override Assembly? Load(AssemblyName name)
        {
            if (name.Name == typeof(IMetadataGatherer).Assembly.GetName().Name)
                return null;
            if (dependency is not null && AssemblyName.ReferenceMatchesDefinition(name, dependency.GetName()))
                return dependency;
            var path = resolver.ResolveAssemblyToPath(name);
            if (path is not null)
                return LoadFromAssemblyPath(RequireInstalledPath(path));
            if (name.Name is "System" or "netstandard" || name.Name?.StartsWith("System.", StringComparison.Ordinal) == true)
                return null;
            DependencyFailure = $"Managed dependency {name.Name} is missing from the selected package.";
            throw new FileNotFoundException(DependencyFailure, name.Name);
        }

        public static bool IsWindowsSystemLibrary(string name) =>
            name.Equals("kernel32", StringComparison.OrdinalIgnoreCase) || name.Equals("kernel32.dll", StringComparison.OrdinalIgnoreCase);

        public string ResolveNativePath(string name)
        {
            // SkiaSharp uses Kernel32 to load its own packaged native DLL on Windows.
            // Load this single OS dependency by absolute system path, never from a plugin or search path.
            if (OperatingSystem.IsWindows() && IsWindowsSystemLibrary(name))
                return Path.Combine(Environment.SystemDirectory, "kernel32.dll");
            var path = resolver.ResolveUnmanagedDllToPath(name);
            if (path is null)
            {
                DependencyFailure = $"Native dependency {name} is missing at its manifest-declared path in the selected package.";
                throw new DllNotFoundException(DependencyFailure);
            }
            return RequireInstalledPath(path);
        }

        protected override IntPtr LoadUnmanagedDll(string name) => LoadUnmanagedDllFromPath(ResolveNativePath(name));
    }

#if !UNIFIED_GATHERING
    private sealed class MemorySource(byte[] bytes) : IMediaSource
    {
        public long Length => bytes.Length;
        public ValueTask<ReadOnlyMemory<byte>> ReadAsync(long offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(bytes.AsMemory(checked((int)offset), count));
        }
    }
#endif
}
