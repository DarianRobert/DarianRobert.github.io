using System.IO.Compression;
using System.Text.Json;
using KnownSky.Core;

var work = Path.Combine(Path.GetTempPath(), "knownsky-checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(work);
int count = 0;
void Check(bool condition, string label)
{
    if (!condition)
        throw new Exception(label);
    Console.WriteLine("PASS  " + label);
    count++;
}

void Reject(Action action, string label)
{
    try
    {
        action();
    }
    catch (Exception e) when (e is InvalidDataException or InvalidOperationException)
    {
        Check(true, label);
        return;
    }

    throw new Exception("Expected rejection: " + label);
}

try
{
    var first = new AtlasStore(Path.Combine(work, "first"));
    var sampleFile = Path.Combine(AppContext.BaseDirectory, "sample.png");
    byte[] picture = File.ReadAllBytes(sampleFile);
    string image = first.StoreImage(picture);
    var svgText = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 600 300"><rect width="600" height="300" fill="teal"/><text x="20" y="60">Revision diagram</text></svg>""";
    using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgText));
    byte[] rendered = DiagramImport.RenderSvg(svg);
    Check(first.StoreImage(rendered).EndsWith(".png") && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(rendered.AsSpan(16, 4)) == 1800 && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(rendered.AsSpan(20, 4)) == 900, "A vector diagram renders offline at high resolution with the correct aspect ratio");
    var atlas = first.LoadOrCreate(() => Sample.Create(image));
    var planet = atlas.Find(Sample.FirstPlanet)!;
    Check(atlas.LevelOf(planet).Body == Body.Planet && atlas.PathTo(planet).Count == 3, "A sample planet is inside its star and galaxy");
    var extra = new Level
    {
        Name = "Derivation",
        Body = Body.Asteroid
    };
    atlas.Levels.Add(extra);
    var deep = planet;
    for (int i = 0; i < 35; i++)
        deep = atlas.Add("Part " + i, deep.Id);
    Check(atlas.LevelOf(deep).Name == "Derivation" && atlas.PathTo(deep).Count == 38, "A 38-level branch uses custom levels beyond the last preset");
    extra.Name = "Evidence";
    atlas.Levels.Reverse();
    Check(atlas.LevelOf(deep).Name == "Evidence", "Renaming or reordering a level preserves topic assignments");
    Reject(() => atlas.Move(planet.Id, deep.Id), "A topic cannot be moved into a descendant");
    atlas.Move(deep.Id, null);
    Check(atlas.Find(deep.Id)!.ParentId == null, "Move a nested note to the atlas root");
    var paragraph = NoteBlock.Paragraph("BeforemiddleAfter");
    deep.Notes.Add(paragraph);
    NoteInsertion.AtCaret(deep.Notes, paragraph, 6, 6, [NoteBlock.Picture(image, "A diagram"), NoteBlock.Heading("Details")]);
    Check(deep.Notes.Count == 4 && deep.Notes[0].Text == "Before" && deep.Notes[1].Type == BlockType.Image && deep.Notes[^1].Text == "After", "Insert an image and heading inside a paragraph, replacing only the selection");
    NoteInsertion.AtCaret(deep.Notes, deep.Notes[1], 0, 0, [NoteBlock.Paragraph("Between")]);
    Check(deep.Notes[2].Text == "Between" && deep.Notes[1].Text == "A diagram", "Text can be inserted immediately after a captioned image");
    var head = NoteBlock.Paragraph("abc");
    var trial = new List<NoteBlock>
    {
        head
    };
    NoteInsertion.AtCaret(trial, head, 0, 0, [NoteBlock.Picture(image)]);
    NoteInsertion.AtCaret(trial, trial[^1], 3, 0, [NoteBlock.Picture(image)]);
    Check(trial.Select(b => b.Type).SequenceEqual(new[] { BlockType.Image, BlockType.Paragraph, BlockType.Image }), "Images can be inserted at either boundary of a paragraph");
    var anchor = new Vec(296, 207);
    var centre = new Vec(220, 150);
    var camera = new Camera();
    camera.Pan(new(31, -9));
    var world = (anchor - centre - camera.Offset) * (1 / 1.24);
    camera.ZoomAt(anchor, centre, 1.72);
    var projected = camera.Screen(world, centre, 1.24);
    Check(Math.Abs(projected.X - anchor.X) < 1e-9 && Math.Abs(projected.Y - anchor.Y) < 1e-9, "Cursor-centred zoom preserves the point under the mouse after panning");
    camera.ZoomAt(anchor, centre, 1000);
    camera.Fit();
    Check(camera.Zoom == 1 && camera.Offset == default, "Fit restores the original map scale and position");
    Check(Enumerable.Range(0, 100).Select(i => OrbitLayout.Place(i, 100, true).Position).Distinct().Count() == 100, "100 siblings occupy distinct places");
    var p = OrbitLayout.Place(2, 4, true);
    Check((OrbitLayout.Drift(p, Math.Tau) - p.Position) is var delta && Math.Abs(delta.X) + Math.Abs(delta.Y) < .001, "An animated orbit returns to its starting position");
    MotionChecks.Run(Check);
    ThemeChecks.Run(Check);
    FlightChecks.Run(Check,work,picture);
    ProfileChecks.Run(Check,work,picture);
    SharingChecks.Run(Check,work,picture);
    StudyToolsChecks.Run(Check,work,picture);
    atlas.LastView = new AtlasView(deep.Id, deep.Id, null, false, false) { Motion = OrbitMode.Paused, OrbitSeconds = 37.25 };
    planet.Recall!.Rating = RecallRating.NeedsPractice;
    first.Save(atlas);
    var loaded = first.LoadOrCreate(() => throw new Exception("Unexpected fresh workspace"));
    Check(loaded.Find(deep.Id)!.Notes[1].Asset == image && loaded.LastView?.Focus == deep.Id, "Reopening preserves embedded images, note order and the last view");
    Check(AtlasView.ReadMotion(loaded.LastView) == OrbitMode.Paused && loaded.LastView!.OrbitSeconds == 37.25, "An explicit pause and its orbital phase survive a save and restart");
    Check(loaded.Find(planet.Id)!.Recall is { Rating: RecallRating.NeedsPractice } card && card.Answer.Contains("class"), "A recall question, answer and self-assessment survive a restart");
    string backup = Path.Combine(work, "portable.sidereal");
    first.Export(backup, loaded);
    using (var z = ZipFile.OpenRead(backup))
        Check(z.Entries.Count(e => e.FullName.StartsWith("images/")) == 1, "A backup embeds one copy of a reused image");
    var second = new AtlasStore(Path.Combine(work, "second"));
    second.LoadOrCreate(() => Sample.Create());
    var restored = second.Import(backup);
    Check(File.ReadAllBytes(second.AssetPath(image)).SequenceEqual(picture) && restored.Find(deep.Id)!.Notes[1].Text == "A diagram", "A new workspace restores the full-resolution image and its caption");
    var broken = Path.Combine(work, "broken.sidereal");
    File.Copy(backup, broken);
    using (var z = ZipFile.Open(broken, ZipArchiveMode.Update))
    {
        z.GetEntry("images/" + image)!.Delete();
    }

    Reject(() => second.Import(broken), "An incomplete image backup is rejected");
    Check(second.LoadOrCreate(() => throw new Exception()).Find(deep.Id) != null, "A failed restore preserves the live workspace");
    var a = restored.Find(Sample.FirstSystem)!;
    var other = restored.Topics.First(n => n.ParentId == null && n.Id != deep.Id);
    restored.Link(deep.Id, a.Id, "Builds on");
    restored.Constellations.Add(new() { Name = "Review", Members = [deep.Id, a.Id, other.Id] });
    restored.DeleteBranch(a.Id);
    Check(restored.Find(planet.Id) == null && restored.Find(deep.Id) != null && restored.Links.All(l => l.From != a.Id && l.To != a.Id) && restored.Constellations.All(c => !c.Members.Contains(a.Id)), "Deletion cleans up descendants, links and memberships while keeping a moved branch");
    second.Save(restored);
    File.WriteAllText(Path.Combine(work, "second", "atlas.json"), "{broken");
    var recovered = second.LoadOrCreate(() => throw new Exception());
    Check(second.RecoveryNotice != null && recovered.Find(Sample.FirstSystem) != null, "A damaged current save recovers the previous working atlas");
    Check(!AtlasStore.IsAssetName("../image.png") && !AtlasStore.IsAssetName("x" + image), "Invalid asset paths are rejected");
    var cyclic = Sample.Create();
    var child = cyclic.Find(Sample.FirstSystem)!;
    child.ParentId = cyclic.Find(Sample.FirstPlanet)!.Id;
    Reject(cyclic.Validate, "A circular imported hierarchy is rejected");
    Console.WriteLine($"{count} checks passed.");
}
finally
{
    Directory.Delete(work, true);
}
