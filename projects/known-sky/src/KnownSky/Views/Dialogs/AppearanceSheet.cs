using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
internal sealed class AppearanceSheet : Sheet
{
    private readonly Preferences original = AppearanceManager.Current;
    private readonly ComboBox mode = new();
    private readonly TextBox background = new(), accent = new(), highlight = new();
    private readonly ComboBox intro = new() { ItemsSource = new[] { "Follow Windows", "Always animate", "Off" } };
    private readonly StackPanel custom = new();
    private bool ready;
    public AppearanceSheet(Window owner) : base(owner, "Appearance", 500, 585)
    {
        mode.ItemsSource = new[]
        {
            "Dark",
            "Light",
            "Custom",
            "High contrast"
        };
        mode.SelectedIndex = (int)original.Mode;
        Field("Theme", mode);
        UI.Add(custom, UI.Text("Custom colours", 17, "Ink", true), 7);
        var presets = new WrapPanel();
        foreach (var(name, bg, a, h)in new[]
        {
            ("Aurora", "#151628", "#96E5C9", "#E9ABDB"),
            ("Mars", "#27191B", "#FFA57A", "#ECCD95"),
            ("Lunar paper", "#E9EBE5", "#1E655A", "#853E5A")
        }

        )
        {
            var button = UI.Button(name, () =>
            {
                ready = false;
                background.Text = bg;
                accent.Text = a;
                highlight.Text = h;
                ready = true;
                Preview();
            }, "Ghost");
            button.Margin = new(0, 0, 5, 5);
            presets.Children.Add(button);
        }

        UI.Add(custom, presets, 8);
        foreach (var(label, box, text)in new[]
        {
            ("Background", background, original.Background),
            ("Accent", accent, original.Accent),
            ("Selection", highlight, original.Highlight)
        }

        )
        {
            UI.Add(custom, UI.Text(label, 13, "Soft"), 3);
            box.Text = text;
            UI.Add(custom, box, 8);
            box.TextChanged += (_, _) => Preview();
        }

        UI.Add(BodyPanel, custom, 6);
        intro.SelectedIndex = (int)(original.Launch ?? (original.PlayLaunch ? LaunchStyle.FollowWindows : LaunchStyle.Off));
        Field("Launch animation", intro);
        mode.SelectionChanged += (_, _) => Preview();
        ready = true;
        Preview();
        Footer("Apply theme", () =>
        {
            if (!Get(out var value))
                return;
            try
            {
                AppearanceManager.Save(value);
                Accept();
            }
            catch (Exception ex)
            {
                Error.Text = ex.Message;
            }
        });
        Closed += (_, _) =>
        {
            if (DialogResult != true)
                AppearanceManager.Apply(original);
        };
    }

    private bool Get(out Preferences value)
    {
        value = original with
        {
            Mode = (AppearanceMode)Math.Max(0, mode.SelectedIndex),
            Launch = (LaunchStyle)Math.Max(0, intro.SelectedIndex),
            PlayLaunch = intro.SelectedIndex != (int)LaunchStyle.Off
        };
        if (new[]
        {
            background.Text,
            accent.Text,
            highlight.Text
        }.All(Palette.IsHex))
            value = value with
            {
                Background = background.Text,
                Accent = accent.Text,
                Highlight = highlight.Text
            };
        else if (value.Mode == AppearanceMode.Custom)
        {
            Error.Text = "Use a six-digit colour, for example #91DEDF.";
            return false;
        }

        Error.Text = "";
        return true;
    }

    private void Preview()
    {
        if (!ready)
            return;
        custom.Visibility = mode.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (Get(out var value))
            AppearanceManager.Apply(value);
    }
}
