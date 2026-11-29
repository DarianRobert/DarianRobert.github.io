namespace KnownSky.Core;

public enum LaunchStyle { FollowWindows, Animated, Off }
public enum LaunchPresentation { Film, Still, Hidden }

public static class Startup
{
    public static LaunchPresentation Presentation(Preferences prefs, bool windowsMotion, bool replay)
    {
        if (replay) return LaunchPresentation.Film;
        var style = prefs.Launch ?? (prefs.PlayLaunch ? LaunchStyle.FollowWindows : LaunchStyle.Off);
        return style switch
        {
            LaunchStyle.Off => LaunchPresentation.Hidden,
            LaunchStyle.Animated => LaunchPresentation.Film,
            _ => windowsMotion ? LaunchPresentation.Film : LaunchPresentation.Still
        };
    }
}

// Advance on visible UI ticks. Loading assets, minimising the window or a slow initial repaint cannot consume the film.
public sealed class LaunchSequence(LaunchPresentation presentation)
{
    public const int Frames = 48;
    private double shown;
    private TimeSpan? last;
    public double Duration => presentation switch { LaunchPresentation.Film => 2.7, LaunchPresentation.Still => 1.1, _ => 0 };
    public double Fraction => Duration == 0 ? 1 : Math.Min(1, shown / Duration);
    public int Frame => presentation == LaunchPresentation.Film ? Math.Min(Frames - 1, (int)(Fraction * Frames)) : 0;
    public bool Done => Fraction >= 1;

    public void Tick(TimeSpan timestamp, bool visible)
    {
        if (!visible) { last = null; return; }
        if (last is TimeSpan previous)
            shown += Math.Clamp((timestamp - previous).TotalSeconds, 0, .08);
        last = timestamp;
    }
}
