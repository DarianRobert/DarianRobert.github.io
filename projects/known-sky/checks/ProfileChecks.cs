using System.Collections.Concurrent;
using System.Text.Json;
using KnownSky.Core;

internal static class ProfileChecks
{
    internal static void Run(Action<bool, string> check, string directory, byte[] picture)
    {
        string root = Path.Combine(directory, "shared-device");
        var catalog = new ProfileCatalog(root);
        var first = catalog.Active;
        var original = catalog.OpenWorkspace(first.Id);
        check(first.Id == ProfileCatalog.OriginalProfile && catalog.Profiles.Count == 1, "The first launch creates a stable original profile");
        check(original.Atlas.Topics.Count == 0 && original.Atlas.NextLevel(null).Body == Body.Galaxy, "A new profile can start its own galaxy without copying practice topics");
        var galaxy = original.Atlas.Add("Darian’s algorithms");
        var star = original.Atlas.Add("Recursion", galaxy.Id);
        var image = original.Store.StoreImage(picture);
        star.Notes.Add(NoteBlock.Paragraph("Predict the next call."));
        star.Notes.Add(NoteBlock.Picture(image, "Call stack"));
        star.AddCard(new() { Question = "What stops the recursion?", Answer = "The base case.", Rating = RecallRating.Confident });
        original.Atlas.Link(star.Id, galaxy.Id, "Part of");
        original.Atlas.LastView = new(galaxy.Id, star.Id, null, false, true) { Motion = OrbitMode.Paused, OrbitSeconds = 23 };
        original.Store.Save(original.Atlas);
        var prefs = new Preferences { Mode = AppearanceMode.Light, Launch = LaunchStyle.Off, GuideEdition = FirstFlight.Edition, TourStep = 4 };
        prefs.Save(original.PreferencesPath);

        var second = catalog.Create("  Sam  ", MissionPatch.Signal);
        var other = catalog.OpenWorkspace(second.Id);
        catalog.Select(second.Id);
        check(second.Name == "Sam" && other.Atlas.Topics.Count == 0 && other.Atlas.LastView == null, "Another person opens an empty atlas with an independent saved view");
        check(other.PreferencesPath != original.PreferencesPath && Preferences.Read(other.PreferencesPath) == new Preferences(), "A second profile receives its own theme, animation choice and tutorial");
        check(!File.Exists(other.Store.AssetPath(image)) && other.Store.AssetPath(image) != original.Store.AssetPath(image), "Note diagrams have independent per-profile files");
        var different = other.Atlas.Add("Astronomy");
        different.AddCard(new() { Question = "Name a star.", Answer = "The Sun." });
        other.Store.Save(other.Atlas);
        FirstFlight.AtStep(new Preferences { Mode = AppearanceMode.Custom }, -1).Save(other.PreferencesPath);
        check(Revision.Summarise(other.Atlas)[different.Id] == new Coverage(0, 1), "Another profile begins with its own revision scores");

        var again = new ProfileCatalog(root);
        check(again.Active.Id == second.Id && again.Profiles.Count == 2, "The profile chooser remembers the last opened profile across restarts");
        var changed = again.Edit(first.Id, "Personal / algorithms", MissionPatch.Comet);
        var reopened = again.OpenWorkspace(changed.Id);
        check(changed.Id == first.Id && reopened.Store.AssetPath(image) == original.Store.AssetPath(image), "Renaming a profile or changing its patch keeps its atlas and images in place");
        check(File.ReadAllBytes(reopened.Store.AssetPath(image)).SequenceEqual(picture) &&
            reopened.Atlas.Find(star.Id)!.Notes[1].Text == "Call stack" && reopened.Atlas.Links.Count == 1 &&
            reopened.Atlas.Find(different.Id) == null, "Reopening the original restores only its notes, captions, image bytes and links");
        check(reopened.Atlas.LastView == original.Atlas.LastView && Revision.Summarise(reopened.Atlas)[star.Id].Landed &&
            Preferences.Read(reopened.PreferencesPath) == prefs, "Returning to a profile restores its view, landed rocket, theme and paused tutorial");

        bool Invalid(Action action)
        {
            try { action(); return false; }
            catch (ArgumentException) { return true; }
        }
        check(Invalid(() => again.Create("  sAM ", MissionPatch.Lander)) &&
              Invalid(() => again.Edit(first.Id, "Sam", MissionPatch.Orbiter)), "Duplicate profile names are rejected on create and rename");
        check(Invalid(() => again.Create("   ", MissionPatch.Comet)) && Invalid(() => again.Create("one\ntwo", MissionPatch.Comet)) &&
              Invalid(() => again.Create(new string('n',41), MissionPatch.Comet)), "Blank, multiline and oversized names cannot enter the chooser");

        string portable = Path.Combine(directory, "profile-export.sidereal");
        reopened.Store.Export(portable, reopened.Atlas);
        byte[] saved = File.ReadAllBytes(Path.Combine(root, "Atlas", "atlas.json"));
        var restoredOther = other.Store.Import(portable);
        restoredOther.Find(star.Id)!.Title = "Sam's copy";
        other.Store.Save(restoredOther);
        check(File.ReadAllBytes(Path.Combine(root, "Atlas", "atlas.json")).SequenceEqual(saved) &&
              again.OpenWorkspace(first.Id).Atlas.Find(star.Id)!.Title == "Recursion", "Restoring a backup into one profile preserves the other profile's saved atlas");
        check(Preferences.Read(other.PreferencesPath).TourStep == -1 && Preferences.Read(original.PreferencesPath).TourStep == 4,
            "An atlas restore preserves both people's tutorial and appearance settings");

        var broken = again.Create("Repair test", MissionPatch.Lander);
        var brokenWorkspace = again.OpenWorkspace(broken.Id);
        string badPath = Path.Combine(Path.GetDirectoryName(brokenWorkspace.PreferencesPath)!, "Atlas", "atlas.json");
        File.WriteAllText(badPath, "unreadable");
        bool rejected = false;
        try { again.OpenWorkspace(broken.Id); } catch (InvalidDataException) { rejected = true; }
        check(rejected && new ProfileCatalog(root).Active.Id == second.Id && File.ReadAllText(badPath)=="unreadable",
            "A damaged target atlas cannot change the selected profile or overwrite its existing data");

        // Old installations could save -1 and suppress a walkthrough that was never visible.
        var old = JsonSerializer.Deserialize<Preferences>("""{"PlayLaunch":false,"TourStep":-1}""")!;
        check(FirstFlight.ShouldOffer(old) && FirstFlight.ResumeAt(old) == 0 && Startup.Presentation(old, true, false)==LaunchPresentation.Hidden,
            "An existing 1.2 skip flag and disabled launch still open the new tutorial welcome");
        check(FirstFlight.ShouldOffer(new Preferences()) && FirstFlight.ResumeAt(new Preferences()) == 0, "Every fresh profile receives the tutorial");
        var paused = FirstFlight.AtStep(new Preferences(), 5);
        check(FirstFlight.ShouldOffer(paused) && FirstFlight.ResumeAt(paused)==5, "An interrupted tutorial resumes at its saved stop");
        var done = FirstFlight.AtStep(paused, -1);
        check(!FirstFlight.ShouldOffer(done) && FirstFlight.ResumeAt(done)==0, "Finishing or skipping hides the automatic welcome and keeps manual replay available");
        check(Startup.Presentation(new Preferences(),false,false)==LaunchPresentation.Still &&
              Startup.Presentation(new Preferences {Launch=LaunchStyle.Animated}, false, false)==LaunchPresentation.Film &&
              Startup.Presentation(new Preferences {Launch=LaunchStyle.Off},true,true)==LaunchPresentation.Film,
              "Reduced motion offers a static launch, with explicit full animation and replay choices");
        var film = new LaunchSequence(LaunchPresentation.Film);
        film.Tick(TimeSpan.FromSeconds(45),true);
        check(film.Frame==0 && film.Fraction==0, "Cold startup time cannot consume the first visible launch frame");
        film.Tick(TimeSpan.FromSeconds(53),true);
        check(!film.Done && film.Fraction<.04, "A stalled UI tick cannot jump past the launch animation");
        film.Tick(TimeSpan.FromSeconds(54),false);
        double before=film.Fraction;
        film.Tick(TimeSpan.FromSeconds(100),true);
        check(film.Fraction==before, "Minimising or suspending Known Sky preserves the launch position");
        var seen = new HashSet<int>();
        for(int i=1;i<=172;i++) { film.Tick(TimeSpan.FromSeconds(100+i/60d),true); seen.Add(film.Frame); }
        check(film.Done && film.Frame==LaunchSequence.Frames-1 && seen.Count>=46, "The rocket traverses its film frames and releases the welcome screen");
        var still = new LaunchSequence(LaunchPresentation.Still);
        var hidden = new LaunchSequence(LaunchPresentation.Hidden);
        for(int i=0;i<=80;i++) still.Tick(TimeSpan.FromSeconds(i/50d),true);
        check(still.Done && still.Frame==0 && hidden.Done, "Static and disabled launch modes can both continue into onboarding");

        string parallelRoot = Path.Combine(directory, "concurrent-profiles");
        var names = new ConcurrentBag<Guid>();
        Parallel.For(0,6,i => names.Add(new ProfileCatalog(parallelRoot).Create("Person "+i,MissionPatch.Signal).Id));
        check(new ProfileCatalog(parallelRoot).Profiles.Count==7 && names.Distinct().Count()==6,
            "Overlapping catalog updates keep each person's profile");
        var recovery = new ProfileCatalog(parallelRoot);
        recovery.Select(names.First());
        File.WriteAllText(Path.Combine(parallelRoot,"profiles.json"),"{");
        var recovered = new ProfileCatalog(parallelRoot);
        check(recovered.Profiles.Count==7 && Directory.GetFiles(parallelRoot,"profiles.json.unreadable-*").Length==1,
            "The previous complete profile catalog recovers a damaged index");
    }
}
