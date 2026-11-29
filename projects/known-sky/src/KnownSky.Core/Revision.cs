namespace KnownSky.Core;
public readonly record struct Coverage(int Covered, int Total)
{
    public bool Landed => Total > 0 && Covered == Total;
    public double Fraction => Total == 0 ? 0 : (double)Covered / Total;
    public string Description => Total == 0 ? "No questions yet" : Landed ? "Landed" : Covered == 0 ? "Holding orbit" : "On approach";

    public static Coverage operator +(Coverage a, Coverage b) => new(a.Covered + b.Covered, a.Total + b.Total);
}

public static class Revision
{
    public static IEnumerable<RecallCard> Cards(this Topic topic)
    {
        if (topic.Recall != null)
            yield return topic.Recall;
        foreach (var card in topic.AdditionalQuestions)
            yield return card;
    }

    public static void AddCard(this Topic topic, RecallCard card)
    {
        if (topic.Recall == null)
            topic.Recall = card;
        else
            topic.AdditionalQuestions.Add(card);
    }

    public static void RemoveCard(this Topic topic, RecallCard card)
    {
        if (topic.Recall != card)
        {
            topic.AdditionalQuestions.Remove(card);
            return;
        }

        topic.Recall = topic.AdditionalQuestions.FirstOrDefault();
        if (topic.Recall != null)
            topic.AdditionalQuestions.RemoveAt(0);
    }

    // Roll totals up through parentage once. Topic links and constellations are navigation aids.
    public static Dictionary<Guid, Coverage> Summarise(Atlas atlas)
    {
        var children = atlas.Topics.ToLookup(t => t.ParentId);
        var ordered = new List<Topic>(atlas.Topics.Count);
        var todo = new Stack<Topic>(children[null ]);
        while (todo.TryPop(out var node))
        {
            ordered.Add(node);
            foreach (var child in children[node.Id])
                todo.Push(child);
        }

        var totals = new Dictionary<Guid, Coverage>(ordered.Count);
        for (int i = ordered.Count - 1; i >= 0; --i)
        {
            var node = ordered[i];
            var sum = totals.GetValueOrDefault(node.Id);
            foreach (var card in node.Cards())
                sum += new Coverage(card.Rating == RecallRating.Confident ? 1 : 0, 1);
            totals[node.Id] = sum;
            if (node.ParentId is Guid parent)
                totals[parent] = totals.GetValueOrDefault(parent) + sum;
        }

        return totals;
    }

    public static List<(Topic Topic, RecallCard Card)> Queue(Atlas atlas, Guid root)
    {
        var branch = atlas.Branch(root);
        return atlas.Topics.Where(t => branch.Contains(t.Id)).SelectMany(t => t.Cards().Select(c => (Topic: t, Card: c))).OrderBy(x => x.Card.Rating == RecallRating.Confident).ToList();
    }
}

public sealed class RevisionFlight
{
    public double Progress { get; private set; }
    public double Target { get; private set; }
    public bool Moving => Progress != Target;

    public RevisionFlight(double progress) => Progress = Target = progress;
    public void Aim(double value, bool ease)
    {
        Target = Math.Clamp(value, 0, 1);
        if (!ease)
            Progress = Target;
    }

    public void Advance(double seconds)
    {
        if (!Moving || seconds <= 0)
            return;
        Progress += (Target - Progress) * (1 - Math.Exp(-5.5 * seconds));
        if (Math.Abs(Target - Progress) < .002)
            Progress = Target;
    }

    // Feet point radially inward. The final pose sits on the solid surface, including on ringed planets.
    public static Vec Foot(double progress, double time, double radius)
    {
        double clearance = (1 - progress) * (32 + Math.Sin(time * 1.4) * 3);
        return new Vec(.6, -.8) * (radius + clearance);
    }
}
