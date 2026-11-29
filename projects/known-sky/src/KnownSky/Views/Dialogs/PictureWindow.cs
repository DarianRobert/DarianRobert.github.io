using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;
internal sealed class PictureWindow : Window
{
    internal List<DiagramMark> Marks { get; }

    internal PictureWindow(Window owner, string path, NoteBlock block)
    {
        Owner = owner;
        Icon = owner.Icon;
        Title = string.IsNullOrWhiteSpace(block.Text) ? "Note diagram" : block.Text;
        Style = (Style)FindResource(typeof(Window));
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Chrome.DarkTitle(this);
        Width = Math.Min(1000, SystemParameters.WorkArea.Width * .91);
        Height = Math.Min(765, SystemParameters.WorkArea.Height * .88);
        Marks = [..block.Marks];
        var bitmap = UI.Bitmap(path);
        var surface = new DiagramSurface(bitmap, Marks)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(surface, Title);
        var scroll = new ScrollViewer
        {
            Content = surface,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var dock = new DockPanel
        {
            Margin = new(12)
        };
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        var bottom = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new(0, 8, 0, 0)
        };
        DockPanel.SetDock(bottom, Dock.Bottom);
        dock.Children.Add(bottom);
        dock.Children.Add(scroll);
        Content = dock;
        var toolbar = new WrapPanel();
        UI.Add(top, toolbar, 5);
        double factor = 1;
        void Zoom(double value)
        {
            factor = Math.Clamp(value, .25, 12);
            double fit = Math.Min(Math.Max(1, scroll.ActualWidth - 20) / bitmap.PixelWidth, Math.Max(1, scroll.ActualHeight - 20) / bitmap.PixelHeight);
            surface.Width = bitmap.PixelWidth * fit * factor;
            surface.Height = bitmap.PixelHeight * fit * factor;
        }

        void Add(Panel row, Control c)
        {
            c.Margin = new(0, 0, 6, 4);
            row.Children.Add(c);
        }

        Add(toolbar, UI.Button("−", () => Zoom(factor / 1.3), null, "Zoom out"));
        Add(toolbar, UI.Button("Fit", () => Zoom(1)));
        Add(toolbar, UI.Button("+", () => Zoom(factor * 1.3), null, "Zoom in"));
        var tool = new ComboBox
        {
            ItemsSource = new[]
            {
                "View",
                "Arrow",
                "Label",
                "Highlight",
                "Pen"
            },
            SelectedIndex = 0,
            MinWidth = 110
        };
        AutomationProperties.SetName(tool, "Annotation tool");
        Add(toolbar, tool);
        var colours = new ComboBox
        {
            ItemsSource = new[]
            {
                "Coral",
                "Blue",
                "Gold",
                "Green"
            },
            SelectedIndex = 0,
            MinWidth = 88
        };
        AutomationProperties.SetName(colours, "Mark colour");
        Add(toolbar, colours);
        var show = new CheckBox
        {
            Content = "Show annotations",
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        Add(toolbar, show);
        var text = new TextBox
        {
            MaxLength = 120,
            MinWidth = 150,
            Visibility = Visibility.Collapsed,
            Margin = new(0, 0, 0, 5)
        };
        AutomationProperties.SetName(text, "Label to place");
        top.Children.Add(text);
        var guidance = UI.Text("", 14, "Quiet");
        UI.Add(top, guidance, 7);
        var undo = new Button
        {
            Content = "Undo last mark",
            Style = (Style)FindResource("Ghost")
        };
        undo.Click += (_, _) =>
        {
            if (Marks.Count > 0)
                Marks.RemoveAt(Marks.Count - 1);
            surface.InvalidateVisual();
            Update();
        };
        Add(bottom, undo);
        var cancel = UI.Button("Close", () => DialogResult = false, "Ghost");
        cancel.IsCancel = true;
        Add(bottom, cancel);
        Add(bottom, UI.Button("Save annotations", () => DialogResult = true, "Accent"));
        void Update()
        {
            surface.LayersVisible = show.IsChecked == true;
            tool.IsEnabled = surface.LayersVisible;
            surface.Tool = tool.SelectedIndex <= 0 || !surface.LayersVisible ? null : (DiagramTool)(tool.SelectedIndex - 1);
            surface.Colour = Math.Max(0, colours.SelectedIndex);
            surface.Label = text.Text;
            undo.IsEnabled = Marks.Count > 0;
            text.Visibility = surface.Tool == DiagramTool.Label ? Visibility.Visible : Visibility.Collapsed;
            guidance.Text = surface.Tool switch
            {
                DiagramTool.Label => "Type a label above, then click its position on the diagram.",
                DiagramTool.Pen => "Drag to draw on the diagram.",
                DiagramTool.Arrow => "Drag from the tail to the arrowhead.",
                DiagramTool.Highlight => "Drag across the area to highlight.",
                _ => surface.LayersVisible ? $"{Marks.Count} annotations · Choose a tool to mark the diagram." : "Original diagram"
            };
            surface.Cursor = surface.Tool == null ? Cursors.Arrow : Cursors.Cross;
            surface.InvalidateVisual();
        }

        Update();
        tool.SelectionChanged += (_, _) => Update();
        colours.SelectionChanged += (_, _) => Update();
        text.TextChanged += (_, _) => Update();
        show.Click += (_, _) => Update();
        surface.Edited += Update;
        scroll.SizeChanged += (_, _) => Zoom(factor);
        scroll.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control || surface.Tool == null)
            {
                Zoom(factor * (e.Delta > 0 ? 1.18 : 1 / 1.18));
                e.Handled = true;
            }
        };
    }
}
