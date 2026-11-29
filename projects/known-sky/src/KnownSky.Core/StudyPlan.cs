namespace KnownSky.Core;
public sealed class StudySession
{
    public Guid TopicId { get; set; }
    public bool Revision { get; set; }
    public DateOnly Day { get; set; }
    public bool Done { get; set; }

    public StudySession Copy() => (StudySession)MemberwiseClone();
}

public sealed class StudyPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public DateOnly Assessment { get; set; }
    public int Weekdays { get; set; }
    public List<StudySession> Sessions { get; set; } = [];

    public bool ValidFor(ISet<Guid> topics) => Id != Guid.Empty && !string.IsNullOrWhiteSpace(Name) && Weekdays is> 0 and < 128 && Sessions is { Count: > 0 } && Sessions.All(s => s != null && topics.Contains(s.TopicId) && s.Day < Assessment && IsAvailable(s.Day)) && Sessions.GroupBy(s => s.TopicId).All(group => group.Count() == 2 && group.Count(s => s.Revision) == 1 && group.First(s => !s.Revision).Day <= group.First(s => s.Revision).Day);
    public StudyPlan Copy() => new()
    {
        Id = Id,
        Name = Name,
        Assessment = Assessment,
        Weekdays = Weekdays,
        Sessions = Sessions.Select(s => s.Copy()).ToList()
    };
    public bool IsAvailable(DateOnly day) => (Weekdays & (1 << (int)day.DayOfWeek)) != 0;
    public static StudyPlan Create(string name, DateOnly firstDay, DateOnly assessment, int weekdays, IEnumerable<Guid> topics)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Give the assessment a name.");
        if (weekdays is <= 0 or > 127)
            throw new ArgumentException("Choose at least one available day.");
        var ids = topics.Distinct().ToList();
        if (ids.Count == 0)
            throw new ArgumentException("Choose at least one topic.");
        var plan = new StudyPlan
        {
            Name = name.Trim(),
            Assessment = assessment,
            Weekdays = weekdays
        };
        foreach (bool revision in new[]
        {
            false,
            true
        }

        )
            plan.Sessions.AddRange(ids.Select(id => new StudySession { TopicId = id, Revision = revision }));
        plan.Reschedule(firstDay);
        return plan;
    }

    // A completed session keeps its date. Later unfinished sessions share the remaining evenings.
    public void Reschedule(DateOnly firstDay, StudySession? startingWith = null)
    {
        int start = startingWith == null ? 0 : Sessions.IndexOf(startingWith);
        if (start < 0 || startingWith?.Done == true)
            throw new ArgumentException("Choose an unfinished session.");
        if (startingWith != null && !IsAvailable(firstDay))
            throw new ArgumentException("Choose one of your available weekdays.");
        var pending = Sessions.Skip(start).Where(s => !s.Done).ToList();
        if (pending.Count == 0)
            return;
        if (start > 0)
        {
            var preceding = Sessions.Take(start).Where(s => !s.Done).Select(s => s.Day);
            if (preceding.Any(d => d > firstDay))
                throw new ArgumentException("Choose a date after the preceding session, or reschedule all remaining work.");
        }

        int span = Assessment.DayNumber - firstDay.DayNumber;
        if (span <= 0) throw new ArgumentException("Choose study dates before the assessment.");
        var offsets = Enumerable.Range(0, 7)
            .Where(i => (Weekdays & (1 << (((int)firstDay.DayOfWeek + i) % 7))) != 0).ToArray();
        int dateCount = (span / 7) * offsets.Length + offsets.Count(i => i < span % 7);
        if (dateCount == 0)
            throw new ArgumentException("There are no available study days before this assessment.");
        var proposed = new Dictionary<StudySession, DateOnly>();
        for (int i = 0; i < pending.Count; i++)
        {
            int slot = pending.Count == 1 ? 0 : (int)((long)i * (dateCount - 1) / (pending.Count - 1));
            proposed[pending[i]] = firstDay.AddDays(slot / offsets.Length * 7 + offsets[slot % offsets.Length]);
        }

        foreach (var pair in Sessions.GroupBy(s => s.TopicId))
        {
            var study = pair.First(s => !s.Revision);
            var review = pair.First(s => s.Revision);
            if (proposed.GetValueOrDefault(study, study.Day) > proposed.GetValueOrDefault(review, review.Day))
                throw new ArgumentException("The revision must follow the study session for each topic.");
        }

        foreach (var(session, day)in proposed)
            session.Day = day;
    }
}
