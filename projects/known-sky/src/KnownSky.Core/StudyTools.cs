namespace KnownSky.Core;
public enum QuestionFormat
{
    Recall,
    Cloze,
    MultipleChoice
}

public static class QuestionRules
{
    public static string? Error(RecallCard card)
    {
        if (!Enum.IsDefined(card.Format) || string.IsNullOrWhiteSpace(card.Question) || string.IsNullOrWhiteSpace(card.Answer) || card.Explanation == null || card.Choices == null)
            return "Enter a question and its answer.";
        if (card.Format == QuestionFormat.Cloze && !card.Question.Contains("___", StringComparison.Ordinal))
            return "Put ___ in the sentence where the answer belongs.";
        if (card.Format == QuestionFormat.MultipleChoice && (card.Choices.Count is < 2 or > 8 || card.Choices.Any(string.IsNullOrWhiteSpace) || card.Choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() != card.Choices.Count || !card.Choices.Contains(card.Answer, StringComparer.OrdinalIgnoreCase)))
            return "Enter two to eight different choices and use one of them as the answer.";
        return null;
    }

    public static bool Matches(this RecallCard card, string response) => string.Equals(Normalise(response), Normalise(card.Answer), StringComparison.OrdinalIgnoreCase);
    private static string Normalise(string text) => string.Join(" ", text.Split((char[]? )null, StringSplitOptions.RemoveEmptyEntries));
}

public enum DiagramTool
{
    Arrow,
    Label,
    Highlight,
    Pen
}

public sealed record DiagramMark(DiagramTool Tool, List<Vec> Points, string Label, int Colour)
{
    public bool IsValid => Enum.IsDefined(Tool) && Points is { Count: > 0 and <= 8192 } && Points.All(p => p.X is >= 0 and <= 1 && p.Y is >= 0 and <= 1) && Colour is >= 0 and < 4 && Label != null && (Tool == DiagramTool.Label ? !string.IsNullOrWhiteSpace(Label) && Label.Length <= 120 : Points.Count >= 2);
}

public sealed record ReadingPlace(int Block, double Fraction);
public sealed record SubjectArt(int Palette, int Emblem, int Pattern)
{
    public bool IsValid => Palette is >= 0 and < 5 && Emblem is >= 0 and < 5 && Pattern is >= 0 and < 4;

    public static SubjectArt For(Topic root)
    {
        var seed = root.Id.ToByteArray();
        return root.Art ?? new(seed[0] % 5, seed[3] % 5, seed[7] % 4);
    }
}

public enum WheelAction
{
    Zoom,
    PreviewEnter,
    Enter,
    PreviewLeave,
    Leave
}

public sealed class WheelNavigation
{
    private (bool Enter, Guid Destination)? armed;
    public void Reset() => armed = null;
    public WheelAction Step(bool inward, double nextZoom, Guid? enter, Guid? leave, double enterAt, double leaveAt)
    {
        Guid? destination = inward ? enter : leave;
        if (destination == null || (inward ? nextZoom < enterAt : nextZoom > leaveAt))
        {
            Reset();
            return WheelAction.Zoom;
        }

        var key = (inward, destination.Value);
        if (armed == key)
        {
            Reset();
            return inward ? WheelAction.Enter : WheelAction.Leave;
        }

        armed = key;
        return inward ? WheelAction.PreviewEnter : WheelAction.PreviewLeave;
    }
}

public static class MapDetail
{
    public static int GroupSize(int primaryCount, double zoom)
    {
        if (primaryCount < 16 || zoom >= 1.85)
            return 1;
        int budget = Math.Max(5, (int)Math.Round(12 * zoom));
        return Math.Max(1, (int)Math.Ceiling(primaryCount / (double)budget));
    }
}
