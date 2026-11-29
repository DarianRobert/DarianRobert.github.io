using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KnownSky.Core;

public sealed class AtlasStore
{
    private const long MaxManifest = 64 * 1024 * 1024, MaxImage = 96 * 1024 * 1024;
    private const long SharedSizeLimit = 512L * 1024 * 1024;
    private const int SharedEntryLimit = 12000;
    private static readonly byte[] PngHeader = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    private readonly string root;
    private string Manifest => Path.Combine(root, "atlas.json");
    private string Previous => Path.Combine(root, "atlas.previous.json");
    public string? RecoveryNotice { get; private set; }

    public AtlasStore(string directory)
    {
        root = Path.GetFullPath(directory);
        Directory.CreateDirectory(Path.Combine(root, "images"));
    }

    public static bool IsAssetName(string? file) => file is { Length: 68 } && file.EndsWith(".png", StringComparison.Ordinal) && file[..64].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public string AssetPath(string file) => IsAssetName(file) ? Path.Combine(root, "images", file) : throw new InvalidDataException("Invalid image reference.");
    public string StoreImage(byte[] png)
    {
        if (png.LongLength > MaxImage || !png.AsSpan().StartsWith(PngHeader))
            throw new InvalidDataException("The image could not be stored as a supported PNG.");
        string name = Convert.ToHexStringLower(SHA256.HashData(png)) + ".png";
        string file = AssetPath(name);
        if (!File.Exists(file))
            WriteAtomically(file, s => s.Write(png), null);
        return name;
    }

    public Atlas LoadOrCreate(Func<Atlas> create)
    {
        if (!File.Exists(Manifest) && !File.Exists(Previous))
        {
            var first = create();
            Save(first);
            return first;
        }

        try
        {
            return ReadAtlasFile(Manifest);
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
        {
            if (!File.Exists(Previous))
                throw new InvalidDataException("The saved atlas could not be opened. Its files have been kept in " + root, ex);
            var good = ReadAtlasFile(Previous);
            if (File.Exists(Manifest))
                File.Copy(Manifest, Path.Combine(root, "atlas.unreadable-" + Guid.NewGuid().ToString("N") + ".json"));
            WriteAtomically(Manifest, s => JsonSerializer.Serialize(s, good, Options), null);
            RecoveryNotice = "Recovered the previous save. The unreadable copy has been kept in the data folder.";
            return good;
        }
    }

    public void Save(Atlas atlas)
    {
        atlas.Validate();
        atlas.Version = Atlas.CurrentVersion;
        WriteAtomically(Manifest, s => JsonSerializer.Serialize(s, atlas, Options), Previous);
    }

    private static Atlas Decode(Stream stream)
    {
        var atlas = JsonSerializer.Deserialize<Atlas>(stream, Options) ?? throw new InvalidDataException("The atlas file is empty.");
        atlas.Validate();
        atlas.Version = Atlas.CurrentVersion;
        return atlas;
    }

    private Atlas ReadAtlasFile(string file)
    {
        using var s = File.OpenRead(file);
        var atlas = Decode(s);
        foreach (string asset in Images(atlas))
            if (!File.Exists(AssetPath(asset)))
                throw new InvalidDataException("A note image is missing.");
        return atlas;
    }

    internal static IEnumerable<string> Images(Atlas atlas) => atlas.Topics.SelectMany(t => t.Notes).Where(b => b.Type == BlockType.Image).Select(b => b.Asset!).Distinct(StringComparer.Ordinal);
    public void Export(string target, Atlas atlas)
    {
        atlas.Validate();
        atlas.Version = Atlas.CurrentVersion;
        WritePackage(target, atlas, null);
    }

    public void ExportShared(string target, Atlas atlas, ShareDetails details)
    {
        details.Validate();
        // Project a detached copy so the sender keeps their scores and camera position.
        using var memory = new MemoryStream();
        JsonSerializer.Serialize(memory, atlas, Options);
        memory.Position = 0;
        var copy = Decode(memory);
        StartFresh(copy);
        WritePackage(target, copy, details, JsonSerializer.SerializeToUtf8Bytes(copy, Options));
    }

    private static void StartFresh(Atlas atlas)
    {
        atlas.LastView = null;
        atlas.Plans.Clear();
        foreach (var topic in atlas.Topics) topic.ReadingPosition = null;
        foreach (var card in atlas.Topics.SelectMany(t => t.Cards()))
            card.Rating = RecallRating.Unreviewed;
    }

    private void WritePackage(string target, Atlas atlas, ShareDetails? details, byte[]? sharedManifest = null)
    {
        atlas.Validate();
        string[] images = Images(atlas).ToArray();
        byte[]? metadata = details == null ? null : JsonSerializer.SerializeToUtf8Bytes(details, Options);
        long remaining = SharedSizeLimit - (sharedManifest?.Length ?? 0) - (metadata?.Length ?? 0);
        if (sharedManifest?.LongLength > MaxManifest || (details != null && images.Length + 2 > SharedEntryLimit))
            throw new InvalidDataException("This atlas exceeds the supported shared file size or number of images.");
        WriteAtomically(target, stream =>
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);
            using (var json = zip.CreateEntry("atlas.json").Open())
            {
                if (sharedManifest != null) json.Write(sharedManifest);
                else JsonSerializer.Serialize(json, atlas, Options);
            }
            if (metadata != null)
            {
                using var meta = zip.CreateEntry("share.json").Open();
                meta.Write(metadata);
            }
            foreach (string asset in images)
            {
                using var image = File.OpenRead(AssetPath(asset));
                if (details != null)
                {
                    if (image.Length > MaxImage || image.Length > remaining)
                        throw new InvalidDataException("The shared atlas exceeds the size limit for its images.");
                    remaining -= image.Length;
                    CheckSharedImage(image, asset);
                }
                using var output = zip.CreateEntry("images/" + asset, CompressionLevel.NoCompression).Open();
                image.CopyTo(output);
            }
        }, null);
    }

    public Atlas Import(string source) => ReadPackage(source, false).Atlas;

    internal (Atlas Atlas, ShareDetails? Details) ReadPackage(string source, bool sharing)
    {
        using var file = File.OpenRead(source);
        if (sharing && file.Length > SharedSizeLimit + 8L * 1024 * 1024)
            throw new InvalidDataException("This shared file is larger than the 512 MB import limit.");
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        long remaining = SharedSizeLimit;
        if (sharing && zip.Entries.Count > SharedEntryLimit)
            throw new InvalidDataException("This shared file contains too many entries.");
        foreach (var e in zip.Entries)
        {
            if (!entries.TryAdd(e.FullName, e))
                throw new InvalidDataException("The package contains duplicate entries.");
            if (sharing)
            {
                if (e.Length > remaining || e.Length < 0)
                    throw new InvalidDataException("The expanded atlas exceeds the 512 MB import limit.");
                remaining -= e.Length;
            }
        }

        if (!entries.TryGetValue("atlas.json", out var entry))
            throw new InvalidDataException("This file does not contain a Known Sky atlas.");
        ShareDetails? details = null;
        if (sharing && entries.TryGetValue("share.json", out var meta))
        {
            using var json = BoundedCopy(meta, 16 * 1024);
            details = JsonSerializer.Deserialize<ShareDetails>(json, Options) ?? throw new InvalidDataException("The sharing details are missing.");
            details.Validate();
        }
        Atlas atlas;
        using (var json = BoundedCopy(entry, MaxManifest))
            atlas = Decode(json);
        foreach (string asset in Images(atlas))
        {
            if (!entries.TryGetValue("images/" + asset, out var image))
                throw new InvalidDataException("A note image is missing from the package.");
            using var data = BoundedCopy(image, Math.Min(MaxImage, image.Length));
            if (sharing) CheckSharedImage(data, asset);
            else if (Convert.ToHexStringLower(SHA256.HashData(data)) + ".png" != asset)
                throw new InvalidDataException("An image in this package is damaged.");
            StoreImage(data.ToArray());
        }
        if (sharing) StartFresh(atlas);
        Save(atlas);
        return (atlas, details);
    }

    private static void CheckSharedImage(Stream image, string asset)
    {
        if (image.Length < 45)
            throw new InvalidDataException("A shared image is incomplete.");
        Span<byte> header = stackalloc byte[24];
        image.ReadExactly(header);
        image.Seek(-8, SeekOrigin.End);
        Span<byte> end = stackalloc byte[4];
        image.ReadExactly(end);
        if (!header.StartsWith(PngHeader) || !header.Slice(12, 4).SequenceEqual("IHDR"u8) || !end.SequenceEqual("IEND"u8))
            throw new InvalidDataException("A shared image is incomplete.");
        int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
        int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
        if (width <= 0 || height <= 0 || (long)width * height > 100_000_000)
            throw new InvalidDataException("A shared image exceeds the 100 megapixel limit.");
        image.Position = 0;
        if (Convert.ToHexStringLower(SHA256.HashData(image)) + ".png" != asset)
            throw new InvalidDataException("An image in this package is damaged.");
        image.Position = 0;
    }

    private static MemoryStream BoundedCopy(ZipArchiveEntry entry, long limit)
    {
        if (entry.Length > limit)
            throw new InvalidDataException("An item in the backup exceeds the supported size.");
        using var input = entry.Open();
        var result = new MemoryStream();
        try
        {
            byte[] buffer = new byte[81920];
            int n;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (result.Length + n > Math.Min(limit, entry.Length))
                    throw new InvalidDataException("The backup item is too large.");
                result.Write(buffer, 0, n);
            }

            result.Position = 0;
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    internal static void WriteAtomically(string path, Action<FileStream> write, string? backup)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(true);
            }

            if (backup != null && File.Exists(path))
                File.Replace(temp, path, backup);
            else
                File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
}
