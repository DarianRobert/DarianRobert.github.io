using KnownSky.Core;

internal static class FlightChecks
{
    internal static void Run(Action<bool, string> check, string directory, byte[] png)
    {
        var atlas = Sample.Create();
        var planet = atlas.Find(Sample.FirstPlanet)!;
        var branch = Revision.Queue(atlas, planet.Id);
        Coverage Progress() => Revision.Summarise(atlas)[planet.Id];
        check(Progress() == new Coverage(2, 3), "The example flight includes two planet questions and one moon question");
        check(branch.Count == 3 && branch[0].Card.Rating != RecallRating.Confident && branch[^1].Card.Rating == RecallRating.Confident, "A flight presents outstanding questions first");
        branch[0].Card.Rating = RecallRating.Confident;
        check(Progress().Landed && Revision.Summarise(atlas)[planet.ParentId!.Value].Covered >= 3, "Completing a flight lands its rocket and updates its ancestors");
        branch[1].Card.Rating = RecallRating.NeedsPractice;
        check(!Progress().Landed && Progress().Covered == 2, "A new needs-practice rating reopens a landing");
        var linked = atlas.Links.Find(l => l.From == planet.Id)!;
        atlas.Find(linked.To)!.AddCard(new() { Question = "Unrelated question", Answer = "Other topic" });
        check(Progress().Total == 3, "Cross-links never duplicate questions or block another planet's landing");
        var leaf = atlas.Topics.First(t => t.Title == "Worked split");
        check(Revision.Summarise(atlas)[leaf.Id] == default && !default(Coverage).Landed, "A topic without questions has no landed flight");
        var old = planet.Recall!;
        var next = planet.AdditionalQuestions[0];
        planet.RemoveCard(old);
        check(planet.Recall == next && planet.AdditionalQuestions.Count == 0 && Progress().Total == 2, "Deleting the first question preserves the rest and recomputes coverage");
        var ship = new RevisionFlight(.4);
        ship.Aim(1, true);
        ship.Advance(.1);
        check(ship.Moving && ship.Progress > .4 && ship.Progress < 1, "The rocket glides between revision states");
        for (int i = 0; i < 150; i++)
            ship.Advance(1 / 60d);
        var foot = RevisionFlight.Foot(ship.Progress, 10, 20);
        check(!ship.Moving && ship.Progress == 1 && Math.Abs(foot.X * foot.X + foot.Y * foot.Y - 400) < .0001, "Landed feet touch the surface and no longer bob");
        ship.Aim(.3, false);
        check(ship.Progress == .3 && !ship.Moving, "Paused motion applies the destination immediately");
        var root = new OrbitScene(atlas, null, null);
        int iStar = root.Bodies.FindIndex(x => x.Topic.Id == Sample.FirstSystem), iPlanet = root.Bodies.FindIndex(x => x.Topic.Id == planet.Id);
        check(iStar >= 0 && iPlanet >= 0 && root.Bodies[iPlanet].ParentIndex == iStar, "An overview shows a planet following a moving star around a moving galaxy");
        var ringed = new OrbitScene(atlas, Sample.FirstSystem, null).Bodies.First(b => b.Topic.Title == "Nearest neighbours");
        check(ringed.DockRadius < ringed.VisibleRadius && ringed.DockRadius / ringed.Diameter is> .28 and < .31, "A ringed planet lands the rocket on its globe inside the rings");
        check(atlas.PathTo(atlas.Topics.Single(t => t.Title == "Trace a list access")).Count == 6 && FirstFlight.Stops.Count == 8, "The tour includes a six-level C# example and eight stops");
        double length(Vec v) => Math.Sqrt(v.X * v.X + v.Y * v.Y);
        foreach (int v in new[]
        {
            0,
            1
        }

        )
        {
            double tilt = GalaxySpin.Tilt(v), flat = GalaxySpin.Flattening(v);
            var major = new Vec(Math.Cos(tilt), Math.Sin(tilt));
            var quarter = GalaxySpin.At(v, GalaxySpin.Period(v) / 4).Project(major);
            check(Math.Abs(length(quarter) - flat) < 1e-7 && Math.Abs(quarter.X * major.X + quarter.Y * major.Y) < 1e-7, $"Galaxy {v + 1} spins through its inclined plane while its disc keeps its orientation");
            check(length(GalaxySpin.At(v, GalaxySpin.Period(v)).Project(major) - major) < 1e-7, $"Galaxy {v + 1} loops continuously at one revolution");
        }

        var only = new Atlas();
        only.Levels.Add(new() { Name = "Subject", Body = Body.Galaxy });
        only.Add("Solo");
        var solo = new OrbitScene(only, null, null);
        var soloPoints = new Vec[1];
        solo.PositionsAt(12, soloPoints);
        check(solo.HasOrbits && soloPoints[0] == default, "A single galaxy stays centred and its spiral can still animate");
        var rng = new Random(583);
        string Colour() => $"#{rng.Next(1 << 24):X6}";
        bool readable = true;
        foreach (var prefs in new[]
        {
            new Preferences(),
            new Preferences
            {
                Mode = AppearanceMode.Light
            }
        }.Concat(Enumerable.Range(0, 300).Select(_ => new Preferences { Mode = AppearanceMode.Custom, Background = Colour(), Accent = Colour(), Highlight = Colour() })))
        {
            var palette = Palette.Build(prefs);
            readable &= new[]
            {
                "Page",
                "Panel",
                "Card",
                "PopupSurface",
                "FieldSurface",
                "HoverSurface",
                "ActiveSurface"
            }.All(bg => new[] { "Ink", "Soft", "Quiet", "Mint", "Gold", "DisabledInk" }.All(fg => Palette.Contrast(palette[fg], palette[bg]) >= 4.5));
            readable &= Palette.Contrast(palette["Gold"], palette["OnAccent"]) >= 4.5;
        }

        check(readable, "Text and accent buttons meet 4.5 to 1 contrast across dark, light and 300 custom palettes");
        string path = Path.Combine(directory, "prefs.json");
        var settings = new Preferences
        {
            Mode = AppearanceMode.Custom,
            Background = "#212B34",
            PlayLaunch = false,
            TourStep = 5
        };
        settings.Save(path);
        check(Preferences.Read(path) == settings, "A custom theme, launch preference and unfinished tour survive a restart");
        File.WriteAllText(path, "broken");
        check(Preferences.Read(path) == new Preferences() && !Palette.IsHex("#12X456"), "Invalid preferences fall back to a usable first launch");
        var actual = new AtlasStore(Path.Combine(directory, "own"));
        var own = actual.LoadOrCreate(() => Sample.Create(actual.StoreImage(png)));
        var before = File.ReadAllBytes(Path.Combine(directory, "own", "atlas.json"));
        string examplePath;
        using (var demo = new PracticeWorkspace(png))
        {
            var t = demo.Atlas.Find(Sample.FirstPlanet)!;
            t.Title = "Practice edits";
            t.Notes.Clear();
            demo.Store.Save(demo.Atlas);
            examplePath = demo.Store.AssetPath(demo.Store.StoreImage(png));
            check(File.Exists(examplePath) && examplePath != actual.AssetPath(actual.StoreImage(png)) && own.Find(Sample.FirstPlanet)!.Title == "Decision trees", "Practice edits and pictures use a separate live atlas");
        }

        check(!File.Exists(examplePath) && File.Exists(actual.AssetPath(actual.StoreImage(png))) && File.ReadAllBytes(Path.Combine(directory, "own", "atlas.json")).SequenceEqual(before), "Leaving practice removes its temporary files and preserves the personal atlas byte for byte");
    }
}
