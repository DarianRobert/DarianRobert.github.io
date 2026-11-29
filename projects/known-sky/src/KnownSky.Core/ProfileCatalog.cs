using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KnownSky.Core;

public enum MissionPatch { Orbiter, Lander, Signal, Comet }
public sealed record StudyProfile(Guid Id, string Name, MissionPatch Patch);
public sealed record ProfileWorkspace(StudyProfile Profile, AtlasStore Store, Atlas Atlas, string PreferencesPath, AtlasEntry Entry, string? Notice = null);

public sealed class ProfileCatalog
{
    // This profile keeps the original data directory, even after it is renamed.
    public static readonly Guid OriginalProfile = new("2fdd7611-395b-4a62-83b4-d02d13c95518");
    private sealed record Index(int Version, Guid Active, List<StudyProfile> Profiles);
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string root;
    private string Manifest => Path.Combine(root, "profiles.json");
    private string Previous => Path.Combine(root, "profiles.previous.json");
    private Index index;

    public IReadOnlyList<StudyProfile> Profiles => index.Profiles.AsReadOnly();
    public StudyProfile Active => Find(index.Active);

    public ProfileCatalog(string directory)
    {
        root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        using var lease = Lock();
        index = Read();
    }

    public StudyProfile Create(string name, MissionPatch patch)
    {
        using var lease = Lock();
        var latest = Read();
        var profile = new StudyProfile(Guid.NewGuid(), ValidName(latest, name), ValidPatch(patch));
        Write(latest with { Profiles = [..latest.Profiles, profile] });
        return profile;
    }

    public StudyProfile Edit(Guid id, string name, MissionPatch patch)
    {
        using var lease = Lock();
        var latest = Read();
        var old = Find(latest, id);
        var changed = old with { Name = ValidName(latest, name, id), Patch = ValidPatch(patch) };
        if (old != changed)
            Write(latest with { Profiles = latest.Profiles.Select(p => p.Id == id ? changed : p).ToList() });
        else index = latest;
        return changed;
    }

    public void Select(Guid id)
    {
        using var lease = Lock();
        var latest = Read();
        Find(latest, id);
        if (id != latest.Active) Write(latest with { Active = id });
        else index = latest;
    }

    public StudyProfile Find(Guid id) => Find(index, id);
    private static StudyProfile Find(Index data, Guid id) => data.Profiles.FirstOrDefault(p => p.Id == id)
        ?? throw new InvalidDataException("This profile could not be found.");

    private string Home(Guid id) => Find(id).Id == OriginalProfile ? root : Path.Combine(root, "Profiles", id.ToString("N"));
    public string PreferencesFor(Guid id) => Path.Combine(Home(id), "preferences.json");

    public AtlasCollection AtlasesFor(Guid id) => new(Home(id));

    // Opening a damaged atlas must not select it, write to the previous atlas, or discard unsaved edits.
    public ProfileWorkspace OpenWorkspace(Guid id)
    {
        var shelf = AtlasesFor(id);
        var selected = shelf.LastSelected();
        AtlasContents opened;
        string? notice = null;
        try { opened = shelf.Open(selected); }
        catch (Exception e) when (selected != Guid.Empty && (e is IOException or InvalidDataException or JsonException))
        {
            opened = shelf.Open(Guid.Empty);
            shelf.Select(Guid.Empty);
            notice = "The last imported atlas could not open. Your personal atlas is open. " + e.Message;
        }
        return new(Find(id), opened.Store, opened.Atlas, PreferencesFor(id), opened.Entry, notice);
    }

    private static MissionPatch ValidPatch(MissionPatch patch) => Enum.IsDefined(patch) ? patch
        : throw new ArgumentException("Choose one of the mission patches.");

    private static string ValidName(Index data, string value, Guid? except = null)
    {
        string name = (value ?? "").Trim().Normalize(NormalizationForm.FormC);
        if (name.Length is < 1 or > 40 || name.Any(char.IsControl))
            throw new ArgumentException("Enter a profile name of 1 to 40 characters.");
        if (data.Profiles.Any(p => p.Id != except && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A profile already uses that name.");
        return name;
    }

    private FileStream Lock() => AcquireLock(Path.Combine(root, "profiles.lock"));

    internal static FileStream AcquireLock(string path)
    {
        for (int retry = 0; ; retry++)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (retry < 35) { Thread.Sleep(15); }
        }
    }

    private Index Read()
    {
        if (!File.Exists(Manifest) && !File.Exists(Previous))
        {
            var first = new Index(1, OriginalProfile, [new(OriginalProfile, "My atlas", MissionPatch.Orbiter)]);
            Write(first);
            return first;
        }
        try { return Decode(Manifest); }
        catch (Exception e) when (e is FileNotFoundException or JsonException or InvalidDataException)
        {
            if (!File.Exists(Previous))
                throw new InvalidDataException("Known Sky could not read the list of profiles. Your atlas files are still on this PC.", e);
            var recovered = Decode(Previous);
            if (File.Exists(Manifest)) File.Copy(Manifest, Manifest + ".unreadable-" + Guid.NewGuid().ToString("N"));
            Write(recovered, recovering: true);
            return recovered;
        }
    }

    private static Index Decode(string path)
    {
        var data = JsonSerializer.Deserialize<Index>(File.ReadAllText(path), Json);
        if (data is not { Version: 1, Profiles.Count: > 0 } ||
            data.Profiles.Any(p => p is null || p.Id == Guid.Empty || string.IsNullOrWhiteSpace(p.Name) || !Enum.IsDefined(p.Patch)) ||
            data.Profiles.Select(p => p.Id).Distinct().Count() != data.Profiles.Count ||
            data.Profiles.All(p => p.Id != OriginalProfile) || data.Profiles.All(p => p.Id != data.Active))
            throw new InvalidDataException("The profile index is incomplete.");
        return data;
    }

    private void Write(Index next, bool recovering = false)
    {
        string temp = Manifest + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, next, Json);
                stream.Flush(true);
            }
            if (File.Exists(Manifest) && !recovering) File.Replace(temp, Manifest, Previous);
            else File.Move(temp, Manifest, true);
            index = next;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
