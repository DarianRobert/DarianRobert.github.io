namespace KnownSky.Core;
public sealed record GuideStop(string Title, string Instructions, string Action);
public static class FirstFlight
{
    public const int Edition = 1;
    public static bool ShouldOffer(Preferences prefs) => prefs.GuideEdition < Edition || prefs.TourStep >= 0;
    public static int ResumeAt(Preferences prefs) => Math.Clamp(prefs.TourStep, 0, Stops.Count - 1);
    public static Preferences AtStep(Preferences prefs, int step) => prefs with
    {
        GuideEdition = Edition,
        TourStep = Math.Clamp(step, -1, Stops.Count - 1)
    };

    public static IReadOnlyList<GuideStop> Stops { get; } = new GuideStop[]
    {
        new("Find your bearings", "These galaxies are subjects. Drag the sky to pan, scroll under your pointer to zoom and double-click a galaxy to enter it. You can experiment in this separate example atlas.", "Enter a galaxy"),
        new("Follow a star", "Stars are topics. Classification has four planets. Enter the star, select a planet once for its notes, or double-click to explore its moons.", "Explore Classification"),
        new("Put a diagram inside a note", "Decision trees has a diagram between two paragraphs. Choose Edit note, put the caret inside a paragraph and use + Image, drop a file or paste a screenshot.", "Edit sample note"),
        new("Land a revision rocket", "Decision trees already has two of three questions covered. Reveal the remaining answer and choose I knew it if you recalled it. Return to the atlas to watch the landing.", "Start revision"),
        new("Connect distant topics", "Exam revision joins stars from two galaxies. A labelled connection also takes you from Naïve Bayes to Bayes’ theorem in Statistics. Select the link in its notes.", "Open linked example"),
        new("Try a sixth study level", "The C# example goes six levels deep, down to tracing a list access. Add, rename or reorder levels in Workspace, then assign them to your own topics.", "Customise levels"),
        new("Choose your colours", "Try daylight or build a custom palette. The map, notes and menus update together. Appearance also controls whether the launch animation plays.", "Open appearance"),
        new("Take your atlas with you", "Export bundles notes, questions, links and original diagrams into one backup. You can save this practice atlas before returning to your own. Reopen the tutorial with Guide in the top bar.", "Export example")
    };
}
