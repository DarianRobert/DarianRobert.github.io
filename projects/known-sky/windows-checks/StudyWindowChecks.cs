using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using KnownSky;
using KnownSky.Core;

internal static partial class Program
{
    private static readonly Guid firstStudyTopic = new("d313c8c2-37f3-45fb-a574-519726603125");
    private static void SeedStudy(Atlas atlas, Topic subject)
    {
        var lessons = Enumerable.Range(1, 40).Select(i => atlas.Add("Orbit " + i, subject.Id)).ToList();
        var first = lessons[0];
        first.Id = firstStudyTopic;
        for (int i = 1; i <= 32; i++)
            first.Notes.Add(NoteBlock.Paragraph("Paragraph " + i + ". " + string.Join(" ", Enumerable.Repeat("Walk the queue and record the visited vertices.", 6))));
        first.AddCard(new RecallCard { Format = QuestionFormat.Cloze, Question = "Breadth-first search uses a ___.", Answer = "queue", Explanation = "The first inserted vertex is processed first." });
        atlas.Link(first.Id, lessons[1].Id, "compares");
        atlas.LastView = new(subject.Id, first.Id, null, false, false)
        {
            Motion = OrbitMode.Paused
        };
    }

    private static async Task ExerciseStudy(MainWindow host)
    {
        var map = (StarMap)host.FindName("Map");
        var notes = (ContentControl)host.FindName("NotesHost");
        Button ButtonIn(DependencyObject parent, string text) => Descendants<Button>(parent).Single(b => Equals(b.Content, text));
        async Task<Window> Dialog(string title)
        {
            await Until(() => Application.Current.Windows.OfType<Window>().Any(w => w.IsVisible && w.Title == title), title);
            return Application.Current.Windows.OfType<Window>().Single(w => w.IsVisible && w.Title == title);
        }

        var peer = UIElementAutomationPeer.CreatePeerForElement(map);
        var objects = peer.GetChildren();
        Must(objects.Count == 41, "all 40 crowded orbits and the centre appear in UI Automation");
        var first = objects.Single(p => p.GetAutomationId() == "topic-" + firstStudyTopic.ToString("N"));
        Must(first.GetName().Contains("0 of 1") && first.GetName().Contains("Topic"), "topic name, level and coverage are exposed");
        ((ISelectionItemProvider)first.GetPattern(PatternInterface.SelectionItem)!).Select();
        var remove = Descendants<Button>(notes).Single(b => Equals(b.ToolTip, "Remove connection"));
        int initialLines = map.VisibleConnectionCount;
        Click(remove);
        var confirm = await Dialog("Remove connection");
        Click(ButtonIn(confirm, "Continue"));
        await Until(() => map.VisibleConnectionCount == initialLines - 1, "removing a connection immediately refreshes the displayed map");
        Must(map.SelectedObject == firstStudyTopic, "removing a line preserves selection");
        Click(ButtonIn(notes, "Expand"));
        await Until(() => !map.IsVisible, "full-width notes");
        var scroll = Descendants<ScrollViewer>(notes).First();
        scroll.ScrollToVerticalOffset(700);
        await Task.Delay(100);
        Click(ButtonIn(notes, "A+"));
        await Until(() => scroll.VerticalOffset > 100, "reading position survives a font size change");
        Click(ButtonIn(notes, "Back to map"));
        await Until(() => map.IsVisible, "return to map");
        ((ISelectionItemProvider)objects.First(p => p.GetName().StartsWith("Orbit 2,")).GetPattern(PatternInterface.SelectionItem)!).Select();
        ((ISelectionItemProvider)first.GetPattern(PatternInterface.SelectionItem)!).Select();
        await Until(() => scroll.VerticalOffset > 100, "reopening the topic restores the reading position");
        var review = first.GetChildren().Single(p => p.GetName().StartsWith("Revise "));
        ((IInvokeProvider)review.GetPattern(PatternInterface.Invoke)!).Invoke();
        var flight = await Dialog("Revision flight");
        Descendants<TextBox>(flight).Single().Text = "Queue";
        Click(ButtonIn(flight, "Check answer"));
        await Until(() => Descendants<TextBlock>(flight).Any(t => t.Text.Contains("✓ Correct")), "cloze feedback");
        Click(ButtonIn(flight, "Log answer and continue"));
        await Until(() => Descendants<TextBlock>(flight).Any(t => t.Text == "Cleared for landing"), "flight complete");
        Click(ButtonIn(flight, "Return to atlas"));
        await Until(() => ((TextBlock)host.FindName("MapHint")).Text.Contains("Landed"), "targeted touchdown cue on the atlas");
        Must(first.GetName().Contains("1 of 1"), "accessibility peers reflect new coverage");
    }
}
