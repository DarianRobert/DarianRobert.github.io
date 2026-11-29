using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;

internal sealed class TopicPicker : Sheet
{
    private readonly ListBox matches = new()
    {
        Height = 265
    };
    internal Guid? Picked { get; private set; }

    private sealed record Row(Guid? Id, string Title, string Path, string Search);
    internal TopicPicker(Window owner, Atlas atlas, string heading, string action, IEnumerable<Topic> topics, bool root = false) : base(owner, heading, 560, 475)
    {
        var search = new TextBox();
        Field("Search topics and notes", search);
        UI.Add(BodyPanel, matches);
        var all = topics.Select(t => new Row(t.Id, t.Title, string.Join("  ›  ", atlas.PathTo(t).SkipLast(1).Select(n => n.Title)), t.Title + " " + string.Join(" ", t.Notes.Select(b => b.Text)))).ToList();
        if (root)
            all.Insert(0, new(null, "Atlas", "Top level", "Atlas top level"));
        void Results()
        {
            string q = search.Text.Trim();
            matches.Items.Clear();
            foreach (var r in all.Where(x => q.Length == 0 || x.Search.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Path.Contains(q, StringComparison.OrdinalIgnoreCase)))
            {
                var line = new StackPanel();
                line.Children.Add(UI.Text(r.Title, 16, "Ink", true));
                line.Children.Add(UI.Text(r.Path.Length == 0 ? "Atlas" : r.Path, 12, "Quiet"));
                matches.Items.Add(new ListBoxItem { Content = line, Tag = r });
            }

            if (matches.Items.Count > 0)
                matches.SelectedIndex = 0;
        }

        void Pick()
        {
            if (matches.SelectedItem is ListBoxItem { Tag: Row r })
            {
                Picked = r.Id;
                Accept();
            }
        }

        search.TextChanged += (_, _) => Results();
        matches.MouseDoubleClick += (_, _) => Pick();
        search.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && matches.Items.Count > 0)
            {
                matches.Focus();
                e.Handled = true;
            }
        };
        Footer(action, Pick);
        Results();
        Loaded += (_, _) => search.Focus();
    }
}
