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

internal class Sheet : Window
{
    protected readonly StackPanel BodyPanel = new();
    protected readonly StackPanel Actions = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Right
    };
    protected readonly TextBlock Error = UI.Text("", 13, "Gold");
    protected Sheet(Window owner, string title, double width = 465, double height = 400)
    {
        Owner = owner;
        Title = title;
        Style = (Style)FindResource(typeof(Window));
        Icon = owner.Icon;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        MinWidth = 330;
        MinHeight = 240;
        Width = Math.Min(width, SystemParameters.WorkArea.Width - 12);
        Height = Math.Min(height, SystemParameters.WorkArea.Height - 20);
        Chrome.DarkTitle(this);
        var shell = new DockPanel
        {
            Margin = new(22, 18, 22, 18)
        };
        var titleBlock = UI.Text(title, 25, "Ink", true);
        titleBlock.Margin = new(0, 0, 0, 15);
        DockPanel.SetDock(titleBlock, Dock.Top);
        shell.Children.Add(titleBlock);
        var bottom = new StackPanel
        {
            Margin = new(0, 12, 0, 0)
        };
        Error.TextWrapping = TextWrapping.Wrap;
        bottom.Children.Add(Error);
        bottom.Children.Add(Actions);
        DockPanel.SetDock(bottom, Dock.Bottom);
        shell.Children.Add(bottom);
        shell.Children.Add(new ScrollViewer { Content = BodyPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = shell;
        Loaded += (_, _) => Transitions.Enter(shell);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                var combo = Mouse.Captured as ComboBox ?? Keyboard.FocusedElement as ComboBox;
                if (combo?.IsDropDownOpen == true)
                    combo.IsDropDownOpen = false;
                else
                    DialogResult = false;
                e.Handled = true;
            }
        };
    }

    protected void Footer(string verb, Action submit)
    {
        var cancel = UI.Button("Cancel", () => DialogResult = false, "Ghost");
        cancel.IsCancel = true;
        Actions.Children.Add(cancel);
        var yes = UI.Button(verb, submit, "Accent");
        yes.IsDefault = true;
        yes.Margin = new(8, 0, 0, 0);
        Actions.Children.Add(yes);
    }

    protected void Field(string name, UIElement field)
    {
        UI.Add(BodyPanel, UI.Text(name, 13, "Soft", true), 5);
        UI.Add(BodyPanel, field, 12);
    }

    protected void Accept() => DialogResult = true;
    internal static void Notice(Window owner, string message)
    {
        var sheet = new Sheet(owner, "Known Sky", 460, 250);
        UI.Add(sheet.BodyPanel, UI.Text(message, 16, "Soft"));
        var close = UI.Button("OK", sheet.Accept, "Accent");
        close.IsDefault = true;
        sheet.Actions.Children.Add(close);
        sheet.ShowDialog();
    }

    internal static bool Confirm(Window owner, string message, string title, string verb = "Continue")
    {
        var sheet = new Sheet(owner, title, 470, 260);
        UI.Add(sheet.BodyPanel, UI.Text(message, 16, "Soft"));
        var cancel = UI.Button("Cancel", () => sheet.DialogResult = false, "Ghost");
        cancel.IsCancel = true;
        cancel.IsDefault = true;
        sheet.Actions.Children.Add(cancel);
        var confirm = UI.Button(verb, sheet.Accept, "Accent");
        confirm.Margin = new(8, 0, 0, 0);
        sheet.Actions.Children.Add(confirm);
        sheet.Loaded += (_, _) => cancel.Focus();
        return sheet.ShowDialog() == true;
    }
}
