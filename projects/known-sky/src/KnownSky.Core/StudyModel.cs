using System.ComponentModel;

namespace KnownSky.Core;

public enum Body
{
    Galaxy,
    Star,
    Planet,
    Moon,
    Asteroid
}

public enum BlockType
{
    Paragraph,
    Heading,
    Image
}

public sealed class Level : INotifyPropertyChanged
{
    private string name = "Topic";
    public event PropertyChangedEventHandler? PropertyChanged;
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => name;
        set
        {
            if (name == value)
                return;
            name = value;
            PropertyChanged?.Invoke(this, new(nameof(Name)));
        }
    }

    public Body Body { get; set; } = Body.Star;

    public Level Copy() => new()
    {
        Id = Id,
        Name = Name,
        Body = Body
    };
}

public sealed class NoteBlock
{
    public BlockType Type { get; set; }
    public string Text { get; set; } = ""; // Caption for an image.
    public string? Asset { get; set; }
    public List<DiagramMark> Marks { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsCode { get; set; }

    public static NoteBlock Paragraph(string text = "") => new()
    {
        Text = text
    };
    public static NoteBlock Heading(string text) => new()
    {
        Type = BlockType.Heading,
        Text = text
    };
    public static NoteBlock Picture(string asset, string caption = "") => new()
    {
        Type = BlockType.Image,
        Asset = asset,
        Text = caption
    };
}

public enum RecallRating
{
    Unreviewed,
    NeedsPractice,
    Confident
}

public sealed class RecallCard
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public RecallRating Rating { get; set; }
    public QuestionFormat Format { get; set; }
    public List<string> Choices { get; set; } = [];
    public string Explanation { get; set; } = "";
}

public sealed class Topic
{
    public RecallCard? Recall { get; set; }
    public List<RecallCard> AdditionalQuestions { get; set; } = [];
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public Guid LevelId { get; set; }
    public string Title { get; set; } = "";
    public int Variant { get; set; }
    public SubjectArt? Art { get; set; }
    public ReadingPlace? ReadingPosition { get; set; }
    public List<NoteBlock> Notes { get; set; } = [];
}

public sealed class Connection
{
    public Guid From { get; set; }
    public Guid To { get; set; }
    public string Label { get; set; } = "Related to";
}

public sealed class Constellation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public List<Guid> Members { get; set; } = [];
}

public enum OrbitMode { System, On, Paused }

public sealed record AtlasView(Guid? Focus, Guid? Selected, Guid? Constellation, bool AnimateOrbits, bool HideNotes)
{
    // Version 1.0 wrote false even when the user had never chosen an orbit setting.
    public OrbitMode? Motion { get; init; }
    public double OrbitSeconds { get; init; }

    public static OrbitMode ReadMotion(AtlasView? view) =>
        view?.Motion ?? (view?.AnimateOrbits == true ? OrbitMode.On : OrbitMode.System);

    public static bool MotionEnabled(OrbitMode mode, bool systemAnimations) =>
        mode == OrbitMode.On || (mode == OrbitMode.System && systemAnimations);
}
