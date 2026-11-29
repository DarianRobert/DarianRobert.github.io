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

internal sealed class NameSheet : Sheet
{
    private readonly TextBox value;
    internal string Value => value.Text.Trim();

    internal NameSheet(Window owner, string title, string label, string initial, string button) : base(owner, title, 435, 255)
    {
        value = new()
        {
            Text = initial
        };
        Field(label, value);
        Footer(button, () =>
        {
            if (Value.Length > 0)
                Accept();
            else
                Error.Text = "Enter a name.";
        });
        Loaded += (_, _) =>
        {
            value.Focus();
            value.SelectAll();
        };
    }
}
