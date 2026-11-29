namespace KnownSky.Core;

public static class NoteInsertion
{
    // The editor supplies a caret in the last active text block.
    // Images elsewhere in the document keep their order and their captions.
    public static void AtCaret(List<NoteBlock> blocks, NoteBlock? target, int caret, int selection, IEnumerable<NoteBlock> additions)
    {
        var insert = additions.ToList();
        if (insert.Count == 0)
            return;
        int index = target == null ? -1 : blocks.IndexOf(target);
        if (index < 0)
        {
            blocks.AddRange(insert);
            return;
        }

        if (target!.Type == BlockType.Image)
        {
            blocks.InsertRange(index + 1, insert);
            return;
        }

        string original = target.Text;
        int start = Math.Clamp(caret, 0, original.Length);
        int end = start + Math.Clamp(selection, 0, original.Length - start);
        string before = original[..start], after = original[end..];
        blocks.RemoveAt(index);
        if (before.Length > 0)
        {
            target.Text = before;
            insert.Insert(0, target);
        }

        if (after.Length > 0)
            insert.Add(new() { Type = target.Type, Text = after, IsCode = target.IsCode });
        blocks.InsertRange(index, insert);
    }
}
