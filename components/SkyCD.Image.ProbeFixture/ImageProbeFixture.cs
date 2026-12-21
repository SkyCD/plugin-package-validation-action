#if FEATURE_NAMESPACES
using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.Scanning.Metadata.Gathering;
#else
using SkyCD.SDK.Capabilities.Media;
#endif

// A counterfeit installed plugin exercises the trusted probe without source checkout or native libraries.
namespace SkyCD.Plugin.Metadata.Image;

#if FEATURE_NAMESPACES
public sealed class VectorImagePlugin : IMetadataGathererCapability
{
    public string SourceId => "image-probe-metadata";
    public string DisplayName => "Image probe metadata";
    public bool IsSupported(MetadataGatheringInput input) => true;

    public Task<MetadataGatheringResult> GatherAsync(MetadataGatheringInput input,
        IDictionary<string, object> properties, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        properties[KnownPropertyKeys.Format] = Path.GetExtension(input.FileName)![1..];
        properties[KnownPropertyKeys.Width] = Environment.GetEnvironmentVariable("SKYCD_PROBE_TEST_DEFECT") == "metadata" ? 0L : 320L;
        properties[KnownPropertyKeys.Height] = 180L;
        return Task.FromResult(MetadataGatheringResult.Success(SourceId));
    }
}

public sealed class VectorImagePreviewPlugin : IMetadataGathererCapability
{
    public string SourceId => "image-probe-preview";
    public string DisplayName => "Image probe preview";
    public bool IsSupported(MetadataGatheringInput input) => true;

    public Task<MetadataGatheringResult> GatherAsync(MetadataGatheringInput input,
        IDictionary<string, object> properties, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var defect = Environment.GetEnvironmentVariable("SKYCD_PROBE_TEST_DEFECT");
        byte[] jpeg = [0xff, 0xd8, 0xff, 0xc0, 0, 8, 8, 0, 180, 1, 64, 1];
        if (defect == "different" && input.FileExtension == "svgz")
            jpeg[11] = 2;
        if (defect == "dimensions")
            jpeg[10] = 0;
        if (defect != "empty")
            properties[KnownPropertyKeys.Thumbnail] = defect == "mime" ? "image/png" : jpeg;
        return Task.FromResult(MetadataGatheringResult.Success(SourceId));
    }
}
#else
public sealed class VectorImagePlugin : IMediaMetadataCapability
{
    public MediaDescriptor Descriptor => throw new NotSupportedException();
    public Task<MediaExtractionResult> ExtractAsync(MediaItem item, IMediaSource source, IProgress<MediaProgress>? progress, CancellationToken cancellationToken)
    {
        var width = Environment.GetEnvironmentVariable("SKYCD_PROBE_TEST_DEFECT") == "metadata" ? 0 : 320;
        return Task.FromResult(new MediaExtractionResult([
            new("Format", MediaMetadataType.Text, Text: item.Extension[1..]),
            new("Width", MediaMetadataType.Integer, Integer: width),
            new("Height", MediaMetadataType.Integer, Integer: 180)]));
    }
}

public sealed class VectorImagePreviewPlugin : IMediaPreviewCapability
{
    public MediaDescriptor Descriptor => throw new NotSupportedException();
    public Task<MediaPreviewResult> GeneratePreviewAsync(MediaItem item, IMediaSource source, IProgress<MediaProgress>? progress, CancellationToken cancellationToken)
    {
        var defect = Environment.GetEnvironmentVariable("SKYCD_PROBE_TEST_DEFECT");
        byte[] jpeg = [0xff, 0xd8, 0xff, 0xc0, 0, 8, 8, 0, 180, 1, 64, 1];
        if (defect == "different" && item.Extension == ".svgz")
            jpeg[11] = 2;
        if (defect == "dimensions")
            jpeg[10] = 0;
        return Task.FromResult(new MediaPreviewResult(defect == "empty" ? [] :
            [new(defect == "mime" ? "image/png" : "image/jpeg", jpeg)]));
    }
}

#endif
