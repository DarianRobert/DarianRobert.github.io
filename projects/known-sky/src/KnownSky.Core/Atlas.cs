using System.Diagnostics.CodeAnalysis;

namespace KnownSky.Core;

public sealed class Atlas
{
    public AtlasView? LastView { get; set; }
    public const int CurrentVersion = 3;
    public int Version { get; set; } = CurrentVersion;
    public List<Level> Levels { get; set; } = [];
    public List<Topic> Topics { get; set; } = [];
    public List<StudyPlan> Plans { get; set; } = [];
    public List<Connection> Links { get; set; } = [];
    public List<Constellation> Constellations { get; set; } = [];

    public static Atlas CreateEmpty() => new()
    {
        Levels =
        [
            new() { Name = "Subject", Body = Body.Galaxy },
            new() { Name = "Topic", Body = Body.Star },
            new() { Name = "Subtopic", Body = Body.Planet },
            new() { Name = "Concept", Body = Body.Moon },
            new() { Name = "Detail", Body = Body.Asteroid }
        ]
    };

    public Topic? Find(Guid? id) => id is null ? null : Topics.Find(n => n.Id == id);
    public Level LevelOf(Topic topic) => Levels.First(l => l.Id == topic.LevelId);
    public List<Topic> Children(Guid? parent) => Topics.Where(n => n.ParentId == parent).ToList();
    public List<Topic> PathTo(Topic topic)
    {
        var path = new List<Topic>();
        var byId = Topics.ToDictionary(x => x.Id);
        for (Topic? n = topic; n != null; n = n.ParentId.HasValue ? byId.GetValueOrDefault(n.ParentId.Value) : null)
            path.Add(n);
        path.Reverse();
        return path;
    }

    public Level NextLevel(Guid? parent)
    {
        var item = Find(parent);
        int i = item == null ? 0 : Levels.FindIndex(l => l.Id == item.LevelId) + 1;
        return Levels[Math.Min(i, Levels.Count - 1)];
    }

    public Topic Add(string title, Guid? parent = null, Guid? level = null, int? variant = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Give the topic a name.");
        if (parent.HasValue && Find(parent) == null)
            throw new InvalidDataException("Parent topic is missing.");
        var type = level ?? NextLevel(parent).Id;
        if (!Levels.Any(x => x.Id == type))
            throw new InvalidDataException("Level is missing.");
        var topic = new Topic
        {
            Title = title.Trim(),
            ParentId = parent,
            LevelId = type,
            Variant = variant ?? Random.Shared.Next(4)
        };
        Topics.Add(topic);
        return topic;
    }

    public HashSet<Guid> Branch(Guid id)
    {
        var children = Topics.ToLookup(n => n.ParentId);
        var result = new HashSet<Guid>();
        var todo = new Stack<Guid>();
        todo.Push(id);
        while (todo.TryPop(out var next))
            if (result.Add(next))
                foreach (var child in children[next])
                    todo.Push(child.Id);
        return result;
    }

    public void Move(Guid id, Guid? parent)
    {
        var topic = Find(id) ?? throw new InvalidDataException("Topic is missing.");
        if (parent.HasValue && (Find(parent) == null || Branch(id).Contains(parent.Value)))
            throw new InvalidOperationException("Choose a parent outside this branch.");
        topic.ParentId = parent;
    }

    public void DeleteBranch(Guid id)
    {
        var gone = Branch(id);
        Topics.RemoveAll(n => gone.Contains(n.Id));
        Links.RemoveAll(l => gone.Contains(l.From) || gone.Contains(l.To));
        foreach (var c in Constellations)
            c.Members.RemoveAll(gone.Contains);
        Constellations.RemoveAll(c => c.Members.Count < 2);
        foreach (var plan in Plans) plan.Sessions.RemoveAll(s => gone.Contains(s.TopicId));
        Plans.RemoveAll(p => p.Sessions.Count == 0);
    }

    public void Link(Guid from, Guid to, string label)
    {
        if (from == to || Find(from) == null || Find(to) == null || string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Choose another topic and give the connection a name.");
        if (!Links.Any(l => l.From == from && l.To == to && l.Label.Equals(label.Trim(), StringComparison.OrdinalIgnoreCase)))
            Links.Add(new() { From = from, To = to, Label = label.Trim() });
    }

    public void Validate()
    {
        static void Require([DoesNotReturnIf(false)] bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
        }

        Require(Version is >= 1 and <= CurrentVersion, "This atlas uses an unsupported file version.");
        Require(Levels is { Count: > 0 } && Topics != null && Links != null && Constellations != null, "Atlas lists are missing.");
        var ids = new HashSet<Guid>();
        var levelIds = new HashSet<Guid>();
        foreach (var l in Levels!)
            Require(l != null && l.Id != Guid.Empty && levelIds.Add(l.Id) && !string.IsNullOrWhiteSpace(l.Name) && Enum.IsDefined(l.Body), "Invalid study level.");
        foreach (var n in Topics!)
        {
            Require(n != null && n.Id != Guid.Empty && ids.Add(n.Id) && levelIds.Contains(n.LevelId) && !string.IsNullOrWhiteSpace(n.Title) && n.Notes != null, "Invalid topic.");
            Require(n.AdditionalQuestions != null && (n.Art == null || n.Art.IsValid) &&
                    (n.ReadingPosition == null || n.ReadingPosition is { Block: >= 0, Fraction: >= 0 and <= 1 }), "Invalid topic settings.");
            foreach (var card in n.Cards())
                Require(card != null && QuestionRules.Error(card) == null && Enum.IsDefined(card.Rating), "Invalid recall question.");
            foreach (var b in n.Notes)
                Require(b != null && b.Text != null && Enum.IsDefined(b.Type) && b.Marks != null && b.Marks.All(m => m != null && m.IsValid) && (b.Type != BlockType.Image || AtlasStore.IsAssetName(b.Asset)), "Invalid note or image reference.");
        }

        var byId = Topics.ToDictionary(n => n.Id);
        var complete = new HashSet<Guid>();
        foreach (var n in Topics)
        {
            if (complete.Contains(n.Id))
                continue;
            var path = new HashSet<Guid>();
            for (Topic? here = n; here != null && !complete.Contains(here.Id);)
            {
                Require(path.Add(here.Id), "This atlas contains a circular hierarchy.");
                if (here.ParentId is not Guid parent)
                    break;
                Require(byId.TryGetValue(parent, out here), "A parent topic is missing.");
            }

            complete.UnionWith(path);
        }

        foreach (var l in Links!)
            Require(l != null && ids.Contains(l.From) && ids.Contains(l.To) && l.From != l.To && !string.IsNullOrWhiteSpace(l.Label), "Invalid topic link.");
        Require(Plans != null && Plans.All(p => p != null && p.ValidFor(ids)) && Plans.Select(p => p.Id).Distinct().Count() == Plans.Count, "Invalid study plan.");
        var sets = new HashSet<Guid>();
        foreach (var c in Constellations!)
            Require(c != null && c.Id != Guid.Empty && sets.Add(c.Id) && !string.IsNullOrWhiteSpace(c.Name) && c.Members is { Count: >= 2 } && c.Members.All(ids.Contains) && c.Members.Distinct().Count() == c.Members.Count, "Invalid constellation.");
    }
}
