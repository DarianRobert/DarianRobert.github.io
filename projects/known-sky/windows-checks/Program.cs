using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KnownSky;
using KnownSky.Core;

internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0) return RunScenarios();
        string root = Path.Combine(Path.GetTempPath(), "KnownSky-window-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        int exit = 0;
        try
        {
            var catalog = new ProfileCatalog(root);
            var original = catalog.OpenWorkspace(catalog.Active.Id);
            var subject = original.Atlas.Add("Personal algorithms");
            if (args[0]=="study") SeedStudy(original.Atlas,subject);
            original.Store.Save(original.Atlas);
            if (args[0] == "cold") new Preferences { Launch = LaunchStyle.Animated }.Save(original.PreferencesPath);
            else File.WriteAllText(original.PreferencesPath, """{"PlayLaunch":false,"TourStep":-1}""");
            if (args[0] == "shared") catalog.Create("Second pilot", MissionPatch.Signal);

            var app = new App(root, @"Local\KnownSky.WindowCheck." + Guid.NewGuid().ToString("N"));
            app.InitializeComponent();
            app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(async () =>
            {
                try
                {
                    var window = (MainWindow)app.MainWindow;
                    window.Activate();
                    await Exercise(window, args[0], root);
                    Console.WriteLine("PASS  Native WPF " + args[0]);
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); exit = 1; }
                finally { app.Shutdown(exit); }
            }));
            app.Run();
            return exit;
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static int RunScenarios()
    {
        foreach (string scenario in new[] { "cold", "upgrade", "shared", "exchange", "study" })
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(typeof(Program).Assembly.Location);
            start.ArgumentList.Add(scenario);
            using var child = Process.Start(start)!;
            if (!child.WaitForExit(60000)) { child.Kill(entireProcessTree: true); return 1; }
            if (child.ExitCode != 0) return child.ExitCode;
        }
        return 0;
    }

    private static async Task Exercise(MainWindow window, string scenario, string root)
    {
        T Control<T>(string name) where T : FrameworkElement => (T)window.FindName(name);
        if (scenario == "cold")
        {
            var launch = Control<LaunchScreen>("StartupLayer");
            var image = (Image)launch.FindName("Film");
            await Until(() => launch.IsVisible && image.Source != null, "launch became visible");
            var first = image.Source;
            await Until(() => launch.IsVisible && !ReferenceEquals(first, image.Source), "an actual launch frame advanced");
            await Until(() => !launch.IsVisible, "the film ended without a user click");
        }
        if (scenario == "shared")
        {
            await Until(() => Control<StackPanel>("ProfilesPane").IsVisible, "profile chooser before personal content");
            Must(!Control<Grid>("AtlasSurface").IsVisible, "profile selection covers personal notes");
            var list = Control<ListBox>("CrewList");
            list.SelectedIndex = 1;
            Click(Control<Button>("UseProfile"));
            await Until(() => Control<StackPanel>("WelcomePane").IsVisible, "second pilot gets a first flight");
            Must(Control<TextBlock>("WelcomePilot").Text == "Second pilot", "selected profile owns the welcome");
        }
        await Until(() => Control<StackPanel>("WelcomePane").IsVisible, "persistent tutorial welcome");
        await Task.Delay(350);
        Must(Control<StackPanel>("WelcomePane").IsVisible, "welcome waits for the learner");
        Click(Control<Button>("BeginTour"));
        await Until(() => Control<Border>("GuideBand").IsVisible && Control<TextBlock>("GuideKicker").Text.Contains("01 OF 08"), "live first tutorial step");
        Click(Control<Button>("GuideNext"));
        await Until(() => Control<TextBlock>("GuideKicker").Text.Contains("02 OF 08"), "advance guide");
        Click(Control<Button>("GuideExit"));
        await Until(() => !Control<Border>("GuideBand").IsVisible, "pause guide");
        Click(Control<Button>("GuideTop"));
        await Until(() => Equals(Control<Button>("BeginTour").Content, "Resume tutorial"), "persistent Guide button resumes the correct stop");
        Click(Control<Button>("ReplayFilm"));
        await Until(() => Control<LaunchScreen>("StartupLayer").IsVisible, "replay launch even when normal launch is off");
        Click((Button)Control<LaunchScreen>("StartupLayer").FindName("SkipButton"));
        await Until(() => Control<StackPanel>("WelcomePane").IsVisible, "skipping only the film returns to the tutorial");
        Click(Control<Button>("OpenPersonal"));
        await Until(() => Control<Grid>("AtlasSurface").IsVisible && !Control<Border>("GuideBand").IsVisible, "open personal atlas");

        if (scenario == "study") await ExerciseStudy(window);
        if (scenario == "exchange")
        {
            async Task<Window> Dialog(string title)
            {
                await Until(() => Application.Current.Windows.OfType<Window>().Any(w => w.IsVisible && w.Title == title), title);
                return Application.Current.Windows.OfType<Window>().Single(w => w.IsVisible && w.Title == title);
            }
            Button Action(Window sheet, string text) => Descendants<Button>(sheet).Single(b => Equals(b.Content, text));
            Click(Control<Button>("ShelfButton"));
            var shelf = await Dialog("My atlases");
            Click(Action(shelf, "Import handbook example"));
            var preview = await Dialog("Import shared atlas");
            Must(Descendants<TextBlock>(preview).Any(t => t.Text.Contains("77 revision questions")), "preview the real handbook");
            Click(Action(preview, "Cancel"));
            await Until(() => !Control<Grid>("BusyLayer").IsVisible && Control<Button>("ShelfButton").IsEnabled, "cancel the preview");
            var catalog = new ProfileCatalog(root);
            Must(catalog.AtlasesFor(catalog.Active.Id).Entries().Count == 1, "cancel leaves the profile unchanged");
            Click(Control<Button>("ShelfButton"));
            shelf = await Dialog("My atlases");
            Click(Action(shelf, "Import handbook example"));
            preview = await Dialog("Import shared atlas");
            Click(Action(preview, "Add and open"));
            await Until(() => window.Title.Contains("Graduate Software Engineering Handbook") && !Control<Grid>("BusyLayer").IsVisible, "handbook arrives");
            Click(Control<Button>("ShelfButton"));
            shelf = await Dialog("My atlases");
            Click(Action(shelf, "Share open atlas…"));
            var export = await Dialog("Share this atlas");
            Must(Descendants<TextBox>(export).Any(t => t.Text == "Graduate Software Engineering Handbook"), "share form remembers the atlas title");
            Click(Action(export, "Cancel"));
            await Until(() => !export.IsVisible, "leave the share form");
            Click(Control<Button>("ShelfButton"));
            shelf = await Dialog("My atlases");
            Descendants<ListBox>(shelf).Single().SelectedIndex = 0;
            Click(Action(shelf, "Open atlas"));
            await Until(() => !window.Title.Contains("Graduate Software Engineering Handbook") && !Control<Grid>("BusyLayer").IsVisible, "return to personal atlas");
            Must(catalog.OpenWorkspace(catalog.Active.Id).Atlas.Topics.Single().Title == "Personal algorithms", "personal notes survive the handbook round trip");
        }
        if (scenario == "upgrade")
        {
            Click(Control<Button>("ProfilesTop"));
            await Until(() => Control<StackPanel>("ProfilesPane").IsVisible, "open profile picker from the atlas");
            Click(Descendants<Button>(window).Single(b => AutomationProperties.GetAutomationId(b) == "NewProfile"));
            await Until(() => Application.Current.Windows.OfType<Window>().Any(w => w.Title == "Create a profile"), "new-profile editor");
            var editor = Application.Current.Windows.OfType<Window>().Single(w => w.Title == "Create a profile");
            Descendants<TextBox>(editor).Single().Text = "Night shift";
            Click(Descendants<Button>(editor).Single(b => Equals(b.Content, "Create profile")));
            await Until(() => Control<StackPanel>("WelcomePane").IsVisible && Control<TextBlock>("WelcomePilot").Text == "Night shift", "new person's tutorial");
            var catalog = new ProfileCatalog(root);
            Must(catalog.OpenWorkspace(catalog.Active.Id).Atlas.Topics.Count == 0, "new profile has its own empty atlas");
            Click(Control<Button>("OpenPersonal"));
            await Until(() => Control<Grid>("AtlasSurface").IsVisible, "new profile atlas");
            Click(Control<Button>("ProfilesTop"));
            await Until(() => Control<StackPanel>("ProfilesPane").IsVisible, "switch back");
            Control<ListBox>("CrewList").SelectedIndex = 0;
            Click(Control<Button>("UseProfile"));
            await Until(() => Control<Grid>("AtlasSurface").IsVisible && window.Title.Contains("My atlas"), "original personal atlas reopened");
            Must(new ProfileCatalog(root).OpenWorkspace(ProfileCatalog.OriginalProfile).Atlas.Topics.Single().Title == "Personal algorithms", "original data survives the complete UI round trip");
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    // Use the same routed Click events the controls raise for a mouse or keyboard action.
    private static void Click(Button button) => button.Dispatcher.BeginInvoke(new Action(() =>
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button))));

    private static async Task Until(Func<bool> predicate, string description)
    {
        var clock = Stopwatch.StartNew();
        while (!predicate() && clock.Elapsed < TimeSpan.FromSeconds(9)) await Task.Delay(25);
        Must(predicate(), description);
    }

    private static void Must(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("Desktop check failed: " + description);
    }
}
