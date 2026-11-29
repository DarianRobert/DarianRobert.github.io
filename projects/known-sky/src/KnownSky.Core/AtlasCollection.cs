using System.Text.Json;

namespace KnownSky.Core;

public sealed record ShareDetails(int Version, string Title, string Author = "", string Description = "")
{
    public void Validate()
    {
        if (Version != 1 || string.IsNullOrWhiteSpace(Title) || !Fits(Title, 96) ||
            !Fits(Author, 80) || !Fits(Description, 360))
            throw new InvalidDataException("Use an atlas title of up to 96 characters, an optional author of up to 80 and a description of up to 360. Each field uses one line.");
    }

    private static bool Fits(string? value, int limit) => value != null && value.Length <= limit && !value.Any(char.IsControl);
}

public sealed record AtlasEntry(Guid Id, string Name, ShareDetails Details);
public sealed record AtlasContents(AtlasEntry Entry, AtlasStore Store, Atlas Atlas);

public sealed class AtlasCollection
{
    public static readonly AtlasEntry Personal = new(Guid.Empty, "Personal atlas", new(1, "Personal atlas"));
    private readonly string home;
    private string Copies => Path.Combine(home, "SharedAtlases");
    private string Selection => Path.Combine(home, "active-atlas.txt");

    internal AtlasCollection(string home) => this.home = home;
    private string Folder(Guid id) => id == Guid.Empty ? Path.Combine(home, "Atlas") : Path.Combine(Copies, id.ToString("N"));

    public IReadOnlyList<AtlasEntry> Entries()
    {
        var entries = new List<AtlasEntry> { Personal };
        if (Directory.Exists(Copies))
        {
            var imports = new List<AtlasEntry>();
            foreach (var directory in Directory.EnumerateDirectories(Copies))
                if (Guid.TryParseExact(Path.GetFileName(directory), "N", out var id) && id != Guid.Empty)
                    imports.Add(ReadEntry(id));
            entries.AddRange(imports.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Id));
        }
        return entries;
    }

    private AtlasEntry ReadEntry(Guid id)
    {
        if (id == Guid.Empty) return Personal;
        var path = Path.Combine(Folder(id), "entry.json");
        try
        {
            var entry = JsonSerializer.Deserialize<AtlasEntry>(File.ReadAllText(path));
            if (entry?.Id != id || string.IsNullOrWhiteSpace(entry.Name) || entry.Details == null)
                throw new InvalidDataException("Could not read the details of this atlas.");
            entry.Details.Validate();
            return entry;
        }
        catch (Exception e) when ((e is FileNotFoundException or InvalidDataException or JsonException) &&
            Directory.Exists(Folder(id)))
        {
            // A damaged title must not hide an otherwise usable atlas or block unrelated imports.
            string name = "Recovered atlas " + id.ToString("N")[..8];
            return new(id, name, new(1, name));
        }
    }

    internal Guid LastSelected()
    {
        if (!File.Exists(Selection) || !Guid.TryParseExact(File.ReadAllText(Selection), "N", out var id))
            return Guid.Empty;
        return id == Guid.Empty || Directory.Exists(Folder(id)) ? id : Guid.Empty;
    }

    public AtlasContents Open(Guid id)
    {
        var entry = ReadEntry(id);
        var store = new AtlasStore(Folder(id));
        var atlas = store.LoadOrCreate(() => id == Guid.Empty ? Atlas.CreateEmpty() : throw new InvalidDataException("The imported atlas is missing its saved notes."));
        return new(entry, store, atlas);
    }

    public void Select(Guid id)
    {
        ReadEntry(id);
        AtlasStore.WriteAtomically(Selection, s => s.Write(System.Text.Encoding.ASCII.GetBytes(id.ToString("N"))), null);
    }

    public PendingImport Prepare(string file)
    {
        Directory.CreateDirectory(Copies);
        var id = Guid.NewGuid();
        string stage = Path.Combine(Copies, ".incoming-" + id.ToString("N"));
        try
        {
            var store = new AtlasStore(stage);
            var (atlas, details) = store.ReadPackage(file, true);
            string name = new string(Path.GetFileNameWithoutExtension(file).Where(c => !char.IsControl(c)).Take(96).ToArray()).Trim();
            var info = details ?? new(1, name.Length == 0 ? "Imported atlas" : name);
            return new(this, id, stage, info, atlas);
        }
        catch { RemoveStage(stage); throw; }
    }

    private static void RemoveStage(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, true);
    }

    public sealed class PendingImport : IDisposable
    {
        private readonly AtlasCollection owner;
        private readonly Guid id;
        private readonly string stage;
        private bool ended;
        public ShareDetails Details { get; }
        public Atlas Atlas { get; }
        public int ImageCount => AtlasStore.Images(Atlas).Count();
        public int QuestionCount => Atlas.Topics.Sum(t => t.Cards().Count());

        internal PendingImport(AtlasCollection owner, Guid id, string stage, ShareDetails details, Atlas atlas)
        {
            this.owner = owner;
            this.id = id;
            this.stage = stage;
            Details = details;
            Atlas = atlas;
        }

        public AtlasContents Add()
        {
            if (ended) throw new InvalidOperationException("This import has already finished.");
            // Serialise naming and publication across windows sharing this Windows account.
            using var lease = ProfileCatalog.AcquireLock(Path.Combine(owner.Copies, "collection.lock"));
            var names = owner.Entries().Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string name = Details.Title;
            for (int n = 2; names.Contains(name); n++) name = $"{Details.Title} ({n})";
            var entry = new AtlasEntry(id, name, Details);
            AtlasStore.WriteAtomically(Path.Combine(stage, "entry.json"), s => JsonSerializer.Serialize(s, entry), null);
            Directory.Move(stage, owner.Folder(id));
            ended = true;
            return new(entry, new AtlasStore(owner.Folder(id)), Atlas);
        }

        public void Dispose()
        {
            if (!ended) RemoveStage(stage);
            ended = true;
        }
    }
}
