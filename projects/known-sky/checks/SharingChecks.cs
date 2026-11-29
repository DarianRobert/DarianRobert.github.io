using System.IO.Compression;
using System.Text.Json;
using KnownSky.Core;

internal static class SharingChecks
{
    internal static void Run(Action<bool, string> check, string root, byte[] png)
    {
        string home = Path.Combine(root, "sharing");
        var catalog = new ProfileCatalog(home);
        var pilot = catalog.Active;
        var other = catalog.Create("Classmate", MissionPatch.Signal);
        var shelf = catalog.AtlasesFor(pilot.Id);
        var theirs = catalog.AtlasesFor(other.Id);
        var local = catalog.OpenWorkspace(pilot.Id);
        var topic = local.Atlas.Add("My private revision");
        topic.Recall = new() { Question = "Saved?", Answer = "Yes.", Rating = RecallRating.Confident };
        local.Store.Save(local.Atlas);

        var sender = new AtlasStore(Path.Combine(root, "sender"));
        var asset = sender.StoreImage(png);
        var original = Sample.Create(asset);
        original.Levels.Add(new() { Name = "Lab finding", Body = Body.Moon });
        var first = original.Find(Sample.FirstPlanet)!;
        first.Notes.Add(new() { Text = "int total = 65;", IsCode = true });
        first.Recall!.Rating = RecallRating.Confident;
        original.LastView = new(first.Id, first.Id, null, true, true) { OrbitSeconds = 9 };
        sender.Save(original);
        var meta = new ShareDetails(1, "Algorithms", "A classmate", "Traces and worked examples");
        string exported = Path.Combine(root, "lesson.knownsky");
        sender.ExportShared(exported, original, meta);
        check(first.Recall.Rating == RecallRating.Confident && original.LastView.OrbitSeconds == 9,
            "Sharing leaves the sender’s own ratings and saved camera alone");
        using (var zip = ZipFile.OpenRead(exported))
            check(zip.Entries.Select(e => e.FullName).ToHashSet().SetEquals(["atlas.json", "share.json", "images/" + asset]),
                "Only study content, explicit sharing details and referenced images travel");

        using (var preview = shelf.Prepare(exported))
        {
            check(preview.Details == meta && preview.ImageCount == 1 && preview.QuestionCount == original.Topics.Sum(t => t.Cards().Count()),
                "Import previews the supplied author, title, diagram count and revision count");
            check(shelf.Entries().Count == 1, "An unconfirmed preview is invisible in My atlases");
        }
        string copies = Path.Combine(home, "SharedAtlases");
        check(!Directory.EnumerateDirectories(copies).Any(), "Cancelling discards all staged notes and images");
        using var pending = shelf.Prepare(exported);
        var received = pending.Add();
        shelf.Select(received.Entry.Id);
        check(received.Atlas.LastView == null && received.Atlas.Topics.SelectMany(t => t.Cards()).All(c => c.Rating == RecallRating.Unreviewed),
            "Every new learner starts at the atlas overview with fresh rockets");
        check(received.Atlas.Find(first.Id)!.Notes.Last().IsCode && received.Atlas.Levels.Last().Name == "Lab finding" &&
            File.ReadAllBytes(received.Store.AssetPath(asset)).SequenceEqual(png), "Code formatting, custom levels and the exact diagram survive transfer");
        check(new ProfileCatalog(home).OpenWorkspace(pilot.Id).Entry.Id == received.Entry.Id && theirs.Entries().Count == 1,
            "The last open atlas is remembered separately for each profile");
        var mine = shelf.Open(Guid.Empty);
        check(mine.Atlas.Topics.Single().Id == topic.Id && mine.Atlas.Topics.Single().Recall!.Rating == RecallRating.Confident,
            "Import preserves the pre-existing personal atlas and its progress");
        received.Atlas.Find(first.Id)!.Title = "My annotated copy";
        received.Store.Save(received.Atlas);
        using (var again = shelf.Prepare(exported))
        {
            var duplicate = again.Add();
            check(duplicate.Entry.Name == "Algorithms (2)" && duplicate.Entry.Id != received.Entry.Id &&
                duplicate.Atlas.Find(first.Id)!.Title == first.Title && shelf.Open(received.Entry.Id).Atlas.Find(first.Id)!.Title == "My annotated copy",
                "Importing the same file twice creates independently editable copies");
        }

        var legacy = Path.Combine(root, "Old handout.sidereal");
        sender.Export(legacy, original);
        using (var p = theirs.Prepare(legacy))
            check(p.Details.Title == "Old handout" && p.Atlas.LastView == null && p.Atlas.Find(first.Id)!.Recall!.Rating == RecallRating.Unreviewed,
                "An older backup imports as an additional atlas with a filename title and clean progress");
        var backup = new AtlasStore(Path.Combine(root, "traditional-backup")).Import(legacy);
        check(backup.LastView?.OrbitSeconds == 9 && backup.Find(first.Id)!.Recall!.Rating == RecallRating.Confident,
            "The original backup restore flow still recovers ratings and the saved view");

        void RejectCopy(string label, Action<ZipArchive> edit)
        {
            var bad = Path.Combine(root, "edited-" + Guid.NewGuid() + ".sidereal");
            File.Copy(exported, bad);
            using (var zip = ZipFile.Open(bad, ZipArchiveMode.Update)) edit(zip);
            bool failed = false;
            try { using var unexpected = shelf.Prepare(bad); }
            catch (Exception e) when (e is IOException or InvalidDataException or JsonException) { failed = true; }
            check(failed && shelf.Entries().Count == 3 && !Directory.EnumerateDirectories(copies, ".incoming-*").Any() &&
                catalog.OpenWorkspace(pilot.Id).Entry.Id == received.Entry.Id, label);
        }
        RejectCopy("A missing diagram is rejected without changing the collection", z => z.GetEntry("images/" + asset)!.Delete());
        RejectCopy("A changed diagram is rejected without changing the active atlas", z =>
        {
            z.GetEntry("images/" + asset)!.Delete();
            using var image = z.CreateEntry("images/" + asset).Open();
            image.Write(png.AsSpan(0, png.Length - 6));
        });
        RejectCopy("Duplicate manifests cannot produce an ambiguous import", z => z.CreateEntry("atlas.json"));
        RejectCopy("An unsupported sharing version is rejected before adding an atlas", z =>
        {
            z.GetEntry("share.json")!.Delete();
            using var m = z.CreateEntry("share.json").Open();
            JsonSerializer.Serialize(m, meta with { Version = 42 });
        });
        // A package may hold arbitrary extra entries. Only the manifest and its hash-addressed images are read.
        string extra = Path.Combine(root, "extra.sidereal");
        File.Copy(exported, extra);
        using (var z = ZipFile.Open(extra, ZipArchiveMode.Update)) z.CreateEntry("../unrelated.txt");
        using (var p = theirs.Prepare(extra)) p.Add();
        check(!Directory.EnumerateFiles(home, "unrelated.txt", SearchOption.AllDirectories).Any(),
            "Unrelated archive names never become files in a profile");

        string snapshot = Path.Combine(root, "chosen-file.sidereal");
        File.Copy(exported, snapshot);
        using (var chosen = theirs.Prepare(snapshot))
        {
            File.Delete(snapshot);
            check(chosen.Add().Atlas.Find(first.Id)!.Title == first.Title, "Confirmation uses the exact previewed contents even after the source file moves");
        }
        var importFolder = Path.Combine(copies, received.Entry.Id.ToString("N"));
        File.WriteAllText(Path.Combine(importFolder, "entry.json"), "{broken title");
        check(shelf.Entries().Any(e => e.Id == received.Entry.Id && e.Name.StartsWith("Recovered atlas")) &&
            shelf.Open(received.Entry.Id).Atlas.Find(first.Id)!.Title == "My annotated copy",
            "Losing a display title preserves the imported notes and access to other atlases");
        File.Delete(Path.Combine(importFolder, "atlas.json"));
        string previous = Path.Combine(importFolder, "atlas.previous.json");
        if (File.Exists(previous)) File.Delete(previous);
        var fallback = new ProfileCatalog(home).OpenWorkspace(pilot.Id);
        check(fallback.Entry.Id == Guid.Empty && fallback.Notice != null && fallback.Atlas.Topics.Single().Id == topic.Id && shelf.Entries().First().Id == Guid.Empty,
            "A missing last-opened atlas falls back to the existing personal workspace");

        var fresh = new ProfileCatalog(Path.Combine(root, "handbook-student"));
        var receiving = fresh.AtlasesFor(fresh.Active.Id);
        string handbook = Path.Combine(AppContext.BaseDirectory, "Examples", "Graduate_Software_Engineering_Handbook.knownsky");
        using var book = receiving.Prepare(handbook);
        var handbookCopy = book.Add();
        var a = handbookCopy.Atlas;
        check(a.Children(null).Count == 7 && a.Topics.Count(n => a.LevelOf(n).Body == Body.Star) == 32 &&
            book.QuestionCount == 77 && a.Constellations.Count == 5, "The real handbook opens with all seven sections, 32 lessons, 77 cards and five study routes");
        var imgs = a.Topics.SelectMany(t => t.Notes).Where(b => b.Type == BlockType.Image).ToArray();
        check(Enumerable.Range(1, 33).All(i => imgs.Count(b => b.Text.StartsWith($"Handbook · page {i} ·")) == 1)
            && book.ImageCount == 34, "Every handbook page and its separate graph are embedded");
        check(a.Topics.Where(t => t.Title.StartsWith("C#") || t.Title.StartsWith("Java")).All(t => t.Notes.Any(b => b.IsCode)) &&
            a.Topics.SelectMany(t => t.Notes).Any(b => b.IsCode && b.Text.Contains("TotalMinutes") && b.Text.Contains("    foreach")),
            "The handbook contains selectable C# and Java with source indentation");
        var demoCode = NoteBlock.Paragraph("leftRIGHT"); demoCode.IsCode = true;
        var blocks = new List<NoteBlock> { demoCode };
        NoteInsertion.AtCaret(blocks, demoCode, 4, 0, [NoteBlock.Picture(asset)]);
        check(blocks.Count == 3 && blocks[0].IsCode && blocks[2].IsCode, "Placing a diagram inside code preserves formatting on both sides");
        // The bundled handbook contains the original Sidereal archive, now under the new extension.
        string oldFile = Path.Combine(root, "original-handbook.sidereal");
        File.Copy(handbook, oldFile);
        using (var legacyPreview = theirs.Prepare(oldFile))
        {
            check(JsonSerializer.Serialize(legacyPreview.Atlas) == JsonSerializer.Serialize(book.Atlas),
                "The original .sidereal handbook and its .knownsky copy import the same lessons, diagrams and routes");
        }
        string reexport = Path.Combine(root, "handbook-reshared.knownsky");
        handbookCopy.Store.ExportShared(reexport, a, book.Details);
        using var next = theirs.Prepare(reexport);
        var roundTrip = next.Add();
        check(JsonSerializer.Serialize(a) == JsonSerializer.Serialize(roundTrip.Atlas) && next.Details == book.Details &&
            imgs.All(b => File.ReadAllBytes(handbookCopy.Store.AssetPath(b.Asset!)).SequenceEqual(File.ReadAllBytes(roundTrip.Store.AssetPath(b.Asset!)))),
            "Re-exporting the actual handbook into a different profile preserves every note, question, connection and image byte");
    }
}
