using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
internal sealed class MapSettingsSheet : Sheet
{
    internal MapSettingsSheet(Window owner) : base(owner, "Map motion and zoom", 525, 625)
    {
        var prefs = AppearanceManager.Current;
        var speed = Choice("Orbit speed", ["Static", "Slow", "Normal", "Fast"], [0, .35, 1, 1.7], prefs.OrbitSpeed);
        var camera = new CheckBox
        {
            Content = "Ease camera movement",
            IsChecked = prefs.CameraEasing
        };
        var sky = new CheckBox
        {
            Content = "Show background stars, grid and galaxy glow",
            IsChecked = prefs.BackgroundEffects
        };
        UI.Add(BodyPanel, camera, 7);
        UI.Add(BodyPanel, sky, 10);
        var presets = new WrapPanel();
        AddPreset("Quiet reading", 1, false, false);
        AddPreset("Low power", 0, false, false);
        AddPreset("Standard", 2, true, true);
        void AddPreset(string title, int index, bool motion, bool effects)
        {
            var button = UI.Button(title, () =>
            {
                speed.SelectedIndex = index;
                camera.IsChecked = motion;
                sky.IsChecked = effects;
            }, "Ghost");
            button.Margin = new(0, 0, 5, 5);
            presets.Children.Add(button);
        }

        UI.Add(BodyPanel, presets, 10);
        var wheel = Choice("Scroll sensitivity", ["Fine", "Normal", "Fast"], [1.10, 1.19, 1.34], prefs.WheelFactor);
        var enter = Choice("Zoom before entering a system", ["150%", "182%", "245%"], [1.5, 1.82, 2.45], prefs.EnterZoom);
        var exit = Choice("Zoom before leaving a system", ["42%", "51%", "70%"], [.42, .51, .7], prefs.LeaveZoom);
        UI.Add(BodyPanel, UI.Text("At either boundary the map names the destination. Scroll once more in the same direction to travel.", 14, "Quiet"));
        Footer("Save settings", () =>
        {
            try
            {
                AppearanceManager.Save(prefs with { OrbitSpeed = Value(speed), CameraEasing = camera.IsChecked == true, BackgroundEffects = sky.IsChecked == true, WheelFactor = Value(wheel), EnterZoom = Value(enter), LeaveZoom = Value(exit) });
                Accept();
            }
            catch (Exception ex)
            {
                Error.Text = ex.Message;
            }
        });
    }

    private static double Value(ComboBox box) => ((double[])box.Tag)[box.SelectedIndex];
    private ComboBox Choice(string name, string[] labels, double[] values, double current)
    {
        var control = new ComboBox
        {
            ItemsSource = labels,
            Tag = values,
            SelectedIndex = Enumerable.Range(0, values.Length).MinBy(i => Math.Abs(values[i] - current))
        };
        AutomationProperties.SetName(control, name);
        Field(name, control);
        return control;
    }
}
