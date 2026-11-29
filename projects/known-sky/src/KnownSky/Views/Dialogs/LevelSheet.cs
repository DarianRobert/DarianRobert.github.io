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

internal sealed class LevelSheet : Sheet
{
    internal List<Level> Result { get; }

    private readonly ListBox list = new()
    {
        Height = 129,
        DisplayMemberPath = "Name"
    };
    private readonly TextBox name = new();
    private readonly ComboBox body = new()
    {
        ItemsSource = Enum.GetValues<Body>(),
        MinHeight = 32
    };
    private bool changing;
    internal LevelSheet(Window owner, Atlas atlas) : base(owner, "Study levels", 490, 575)
    {
        Result = atlas.Levels.Select(l => l.Copy()).ToList();
        UI.Add(BodyPanel, UI.Text("Set the names, objects and default order. Branches can end anywhere or keep growing beyond the last level.", 15, "Soft"), 12);
        UI.Add(BodyPanel, list, 6);
        var tools = new WrapPanel();
        void Tool(string text, Action action)
        {
            var b = UI.Button(text, action);
            b.Margin = new(0, 0, 5, 0);
            tools.Children.Add(b);
        }

        Tool("Add level", () =>
        {
            var l = new Level
            {
                Name = "New level",
                Body = Body.Moon
            };
            Result.Add(l);
            ShowList(Result.Count - 1);
            name.Focus();
            name.SelectAll();
        });
        Tool("Move up", () => Shift(-1));
        Tool("Move down", () => Shift(1));
        Tool("Remove", () =>
        {
            if (list.SelectedItem is not Level l)
                return;
            if (Result.Count == 1)
            {
                Error.Text = "Keep at least one level.";
                return;
            }

            if (atlas.Topics.Any(t => t.LevelId == l.Id))
            {
                Error.Text = "This level has topics. Change their level before removing it.";
                return;
            }

            int i = list.SelectedIndex;
            Result.RemoveAt(i);
            ShowList(Math.Min(i, Result.Count - 1));
        });
        UI.Add(BodyPanel, tools, 13);
        Field("Level name", name);
        Field("Map object", body);
        list.SelectionChanged += (_, _) =>
        {
            if (changing || list.SelectedItem is not Level l)
                return;
            changing = true;
            name.Text = l.Name;
            body.SelectedItem = l.Body;
            changing = false;
            Error.Text = "";
        };
        name.TextChanged += (_, _) =>
        {
            if (!changing && list.SelectedItem is Level l)
            {
                l.Name = name.Text;
            }
        };
        body.SelectionChanged += (_, _) =>
        {
            if (!changing && list.SelectedItem is Level l && body.SelectedItem is Body shape)
                l.Body = shape;
        };
        ShowList(0);
        Footer("Save levels", () =>
        {
            if (Result.Any(l => string.IsNullOrWhiteSpace(l.Name)) || Result.Select(l => l.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Result.Count)
            {
                Error.Text = "Give each level a distinct name.";
                return;
            }

            foreach (var l in Result)
                l.Name = l.Name.Trim();
            Accept();
        });
    }

    private void ShowList(int i)
    {
        list.ItemsSource = null;
        list.ItemsSource = Result;
        list.SelectedIndex = i;
    }

    private void Shift(int d)
    {
        int at = list.SelectedIndex, to = at + d;
        if (at < 0 || to < 0 || to >= Result.Count)
            return;
        (Result[at], Result[to]) = (Result[to], Result[at]);
        ShowList(to);
    }
}
