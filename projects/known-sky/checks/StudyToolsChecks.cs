using System.IO.Compression;
using System.Text.Json;
using KnownSky.Core;

internal static class StudyToolsChecks
{
    internal static void Run(Action<bool, string> check, string root, byte[] image)
    {
        bool Reject(Action act)
        {
            try
            {
                act();
                return false;
            }
            catch (Exception e)when (e is ArgumentException or InvalidDataException)
            {
                return true;
            }
        }

        var atlas = Atlas.CreateEmpty();
        var subject = atlas.Add("Algorithms");
        var first = atlas.Add("BFS", subject.Id);
        var second = atlas.Add("Hash maps", subject.Id);
        var third = atlas.Add("Two sum", subject.Id);
        var sender = new AtlasStore(Path.Combine(root, "v15-sender"));
        var key = sender.StoreImage(image);
        var diagram = NoteBlock.Picture(key, "Graph");
        diagram.Marks = [new(DiagramTool.Arrow, [new(.1, .3), new(.8, .7)], "", 0), new(DiagramTool.Label, [new(.4, .2)], "First visit", 1), new(DiagramTool.Highlight, [new(.21, .44), new(.72, .87)], "", 2), new(DiagramTool.Pen, [new(.3, .25), new(.23, .5), new(.11, .8)], "", 3)];
        first.Notes.Add(diagram);
        first.ReadingPosition = new(0, .43);
        subject.Art = new(3, 2, 1);
        var route = new Constellation
        {
            Name = "Interview route",
            Members = [first.Id, third.Id, second.Id]
        };
        atlas.Constellations.Add(route);
        atlas.Link(first.Id, third.Id, "Precedes");
        var cloze = new RecallCard
        {
            Format = QuestionFormat.Cloze,
            Question = "A ___ JOIN retains the left rows.",
            Answer = "left",
            Explanation = "Unmatched right columns receive NULL.",
            Rating = RecallRating.Confident
        };
        var choice = new RecallCard
        {
            Format = QuestionFormat.MultipleChoice,
            Question = "Which status means Created?",
            Answer = "201",
            Choices = ["200", "201", "204"],
            Explanation = "201 reports creation."
        };
        first.AddCard(cloze);
        second.AddCard(choice);
        check(QuestionRules.Error(cloze) == null && cloze.Matches("  LeFt ") && !cloze.Matches("right"), "Fill-in-the-blank checks case and whitespace and catches a different answer");
        check(QuestionRules.Error(new RecallCard { Format = QuestionFormat.Cloze, Question = "Missing marker", Answer = "left" }) != null, "An incomplete cloze prompt is rejected");
        check(QuestionRules.Error(choice) == null && choice.Matches("201") && !choice.Matches("200"), "Multiple-choice has exactly one correct response");
        check(QuestionRules.Error(new RecallCard { Format = QuestionFormat.MultipleChoice, Question = "Pick", Answer = "A", Choices = ["A", "a"] }) != null && QuestionRules.Error(new RecallCard { Format = QuestionFormat.MultipleChoice, Question = "Pick", Answer = "C", Choices = ["A", "B"] }) != null, "Ambiguous or absent correct options are rejected");
        var wheel = new WheelNavigation();
        check(wheel.Step(true, 1.85, first.Id, null, 1.82, .51) == WheelAction.PreviewEnter && wheel.Step(true, 1.85, first.Id, null, 1.82, .51) == WheelAction.Enter, "The destination is previewed before crossing the entry boundary");
        check(wheel.Step(false, .9, null, first.Id, 1.82, .51) == WheelAction.Zoom && wheel.Step(false, .48, null, first.Id, 1.82, .51) == WheelAction.PreviewLeave && wheel.Step(false, .48, null, first.Id, 1.82, .51) == WheelAction.Leave, "A small reverse scroll stays in the new system, with a separate exit threshold");
        wheel.Step(true, 2, first.Id, null, 1.5, .7);
        check(wheel.Step(true, 2, second.Id, null, 1.5, .7) == WheelAction.PreviewEnter, "Changing the target requires its own zoom preview");
        var crowded = Atlas.CreateEmpty();
        var planet = crowded.Add("Home");
        for (int i = 0; i < 40; i++)
            crowded.Add("Object " + i, planet.Id);
        var scene = new OrbitScene(crowded, planet.Id, null);
        check(scene.Bodies.Count(x => x.Role == MapRole.Primary) == 40 && MapDetail.GroupSize(40, .7) > MapDetail.GroupSize(40, 1.22) && MapDetail.GroupSize(40, 2) == 1, "A crowded system retains all 40 objects and progressively reduces its grouping");
        var camera = new Camera();
        camera.Pan(new(210, -140));
        camera.ZoomAt(new(0, 0), new(100, 80), 1.7);
        camera.AimAt(new(325, 460), .72, false);
        check(camera.Screen(new(325, 460), new(100, 80), .72) == new Vec(100, 80), "A distant edited object is centred exactly, including with camera motion off");
        var clock = new MapClock();
        clock.Tick(TimeSpan.Zero, true, .35);
        clock.Tick(TimeSpan.FromSeconds(.25), true, .35);
        check(Math.Abs(clock.Seconds - .0875) < 1e-10, "Slow orbits do not slow down the camera or revision animation clock");
        var friday = new DateOnly(2026, 12, 4);
        int evenings = (1 << (int)DayOfWeek.Monday) | (1 << (int)DayOfWeek.Wednesday) | (1 << (int)DayOfWeek.Thursday);
        var plan = StudyPlan.Create("Friday interview", friday.AddDays(-4), friday, evenings, [first.Id, second.Id, third.Id]);
        atlas.Plans.Add(plan);
        check(plan.Sessions.Select(s => s.Day).Distinct().SequenceEqual(new[] { friday.AddDays(-4), friday.AddDays(-2), friday.AddDays(-1) }) && plan.Sessions.Count == 6 && plan.Sessions.All(s => s.Day < friday), "Three available evenings hold study and recall before a Friday interview");
        var completed = plan.Sessions[0];
        completed.Done = true;
        var originalDay = completed.Day;
        plan.Reschedule(friday.AddDays(-2));
        check(completed.Day == originalDay && plan.Sessions.Where(s => !s.Done).All(s => s.Day >= friday.AddDays(-2)), "Rescheduling a missed session keeps finished sessions intact");
        plan.Reschedule(friday.AddDays(-1), plan.Sessions[2]);
        check(plan.Sessions.Skip(2).All(s => s.Day == friday.AddDays(-1)) && plan.Sessions[1].Day == friday.AddDays(-2), "Moving one session redistributes its unfinished successors");
        var before = plan.Sessions.Select(s => s.Day).ToList();
        check(Reject(() => plan.Reschedule(friday)) && before.SequenceEqual(plan.Sessions.Select(s => s.Day)), "An impossible reschedule reports the issue and preserves every date");
        check(Reject(() => StudyPlan.Create("Exam", friday, friday, evenings, [first.Id])) && Reject(() => StudyPlan.Create("Exam", friday.AddDays(-1), friday, 0, [first.Id])), "A plan needs available time before the assessment");
        atlas.Validate();
        sender.Save(atlas);
        var reopened = sender.LoadOrCreate(() => throw new Exception("Lost v1.5 atlas"));
        check(reopened.Find(first.Id)!.ReadingPosition == new ReadingPlace(0, .43) && reopened.Plans.Single().Sessions.Count == 6, "Reading location and personal study schedule survive a restart");
        check(reopened.Constellations.Single().Members.SequenceEqual(new[] { first.Id, third.Id, second.Id }) && new OrbitScene(reopened, null, reopened.Constellations[0]).Bodies.Select(b => b.Topic.Id).SequenceEqual(route.Members), "Constellation order reaches the rendered scene unchanged");
        check(SubjectArt.For(reopened.Find(subject.Id)!) == subject.Art && reopened.Find(first.Id)!.Notes[0].Marks.Count == 4, "Subject artwork and four distinct drawing tools survive saving");
        var backup = Path.Combine(root, "v15-backup.sidereal");
        sender.Export(backup, atlas);
        var restored = new AtlasStore(Path.Combine(root, "v15-restored")).Import(backup);
        check(restored.Plans[0].Sessions[0].Done && restored.Find(first.Id)!.ReadingPosition == first.ReadingPosition, "Personal backups include assessment completion and reading position");
        var path = Path.Combine(root, "current-shared.knownsky");
        sender.ExportShared(path, atlas, new ShareDetails(1, "Algorithms"));
        var catalog = new ProfileCatalog(Path.Combine(root, "v15-recipient"));
        var shelf = catalog.AtlasesFor(catalog.Active.Id);
        using var preview = shelf.Prepare(path);
        var received = preview.Add();
        var copy = received.Atlas.Find(first.Id)!;
        check(copy.Notes[0].Marks.Select(m => (m.Tool, m.Label, m.Colour)).SequenceEqual(diagram.Marks.Select(m => (m.Tool, m.Label, m.Colour))) && copy.Notes[0].Marks.SelectMany(m => m.Points).SequenceEqual(diagram.Marks.SelectMany(m => m.Points)) && File.ReadAllBytes(received.Store.AssetPath(key)).SequenceEqual(image), "A classmate gets all diagram marks at the correct positions and the byte-identical original");
        check(copy.Recall!.Format == QuestionFormat.Cloze && copy.Recall.Explanation == cloze.Explanation && received.Atlas.Find(second.Id)!.Recall!.Choices.SequenceEqual(choice.Choices), "Question formats, answer choices and explanations travel with a shared atlas");
        check(received.Atlas.Plans.Count == 0 && copy.ReadingPosition == null && copy.Recall.Rating == RecallRating.Unreviewed && atlas.Plans.Count == 1 && first.ReadingPosition != null && first.Recall!.Rating == RecallRating.Confident, "Sharing omits personal plans and reading positions without changing the sender");
        var old = Path.Combine(AppContext.BaseDirectory, "Examples", "Graduate_Software_Engineering_Handbook.knownsky");
        using var legacy = shelf.Prepare(old);
        var oldRoute = legacy.Atlas.Constellations.Single(r => r.Name == "First 30 minutes");
        var originalPages = oldRoute.Members.Select(id => legacy.Atlas.Find(id)!).Select(t => string.Join(" ", t.Notes.Select(b => b.Text))).ToArray();
        check(originalPages.Length == 3 && new[] { 2, 4, 15 }.Select((page, i) => originalPages[i].Contains("page " + page, StringComparison.OrdinalIgnoreCase)).All(ok => ok), "The released 1.4 handbook opens its numbered route to pages 2, 4 and 15");
        check(legacy.Atlas.Topics.SelectMany(t => t.Cards()).All(c => c.Format == QuestionFormat.Recall) && legacy.Atlas.Version == Atlas.CurrentVersion, "Legacy questions stay free-response on upgrade");
        atlas.DeleteBranch(second.Id);
        atlas.Validate();
        check(atlas.Plans.Single().Sessions.All(s => s.TopicId != second.Id), "Deleting a topic removes its planned sessions cleanly");
        diagram.Marks.Add(new(DiagramTool.Arrow, [new(0, 0), new(2, 1)], "", 0));
        check(Reject(atlas.Validate), "Out-of-image annotation positions are rejected during import and save");
        var prefPath = Path.Combine(root, "v15-display", "preferences.json");
        new Preferences
        {
            OrbitSpeed = .35,
            CameraEasing = false,
            BackgroundEffects = false,
            WheelFactor = 1.34,
            EnterZoom = 2.45,
            LeaveZoom = .42,
            ReadingSize = 23,
            Mode = AppearanceMode.HighContrast
        }.Save(prefPath);
        var prefs = Preferences.Read(prefPath);
        check(prefs.OrbitSpeed == .35 && !prefs.CameraEasing && !prefs.BackgroundEffects && prefs.WheelFactor == 1.34 && prefs.EnterZoom == 2.45 && prefs.LeaveZoom == .42 && prefs.ReadingSize == 23, "Independent orbit, camera, background, zoom and reader settings persist");
        foreach (var theme in new[]
        {
            new Preferences(),
            new Preferences
            {
                Mode = AppearanceMode.Light
            },
            new Preferences
            {
                Mode = AppearanceMode.Custom,
                Background = "#FAF8F0",
                Accent = "#EBE7D2"
            },
            prefs
        }

        )
        {
            var palette = Palette.Build(theme);
            check(new[] { "Ink", "Soft", "Quiet", "DisabledInk", "Gold", "Mint" }.All(ink => new[] { "Page", "PopupSurface", "FieldSurface", "ActiveSurface", "HoverSurface" }.All(bg => Palette.Contrast(palette[ink], palette[bg]) >= 4.5)) && Palette.Contrast(palette["Gold"], palette["OnAccent"]) >= 4.5, $"Normal, focused, selected and disabled text contrast in the {theme.Mode} palette");
        }
    }
}
