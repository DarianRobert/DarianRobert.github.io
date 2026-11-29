using System.Globalization;
using System.Xml.Linq;

internal static class ThemeChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var doc = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "theme.xaml"));
        XNamespace w = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement Style(string target) => doc.Root!.Elements(w + "Style")
            .Single(e => (string?)e.Attribute("TargetType") == target && e.Attribute(x + "Key") == null);
        string? Setter(XElement style, string name) => (string?)style.Elements(w + "Setter")
            .SingleOrDefault(e => (string?)e.Attribute("Property") == name)?.Attribute("Value");
        bool HasTrigger(string style, string name) => Style(style).Descendants(w + "Trigger")
            .Any(e => (string?)e.Attribute("Property") == name);
        var brushes = doc.Root!.Elements(w + "SolidColorBrush").ToDictionary(e => (string)e.Attribute(x + "Key")!, e => (string)e.Attribute("Color")!);
        static double Luminance(string hex)
        {
            double Linear(int i)
            {
                double v = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber) / 255.0;
                return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
            }
            return .2126 * Linear(1) + .7152 * Linear(3) + .0722 * Linear(5);
        }
        double Ratio(string fg, string bg) => (Luminance(brushes[fg]) + .05) / (Luminance(brushes[bg]) + .05);

        check(new[] { "ContextMenu", "MenuItem", "ComboBox", "ComboBoxItem" }.All(t =>
            Setter(Style(t), "Foreground") == "{DynamicResource Ink}" &&
            Setter(Style(t), "Background") == (t == "ComboBox" ? "{DynamicResource FieldSurface}" : "{DynamicResource PopupSurface}") &&
            Style(t).Descendants(w + "ControlTemplate").Any()),
            "Application menus and dropdowns explicitly own their themed text, popup surfaces and templates");
        check(Setter(Style("TextBlock"), "Foreground") == null &&
              new[] { "MenuItem", "ComboBox", "ComboBoxItem" }.All(t => Style(t).Descendants(w + "ContentPresenter").Any(e =>
                  (string?)e.Attribute("TextElement.Foreground") == "{TemplateBinding Foreground}")),
            "Generated item and selection text inherits the foreground of the displayed state");
        var surfaces = new[] { "PopupSurface", "FieldSurface", "HoverSurface", "ActiveSurface" };
        var inks = new[] { "Ink", "Soft", "DisabledInk", "Mint" };
        check(surfaces.All(bg => inks.All(fg => Ratio(fg, bg) >= 4.5)),
            "Text, shortcuts and checkmarks on all four menu surfaces meet 4.5:1 contrast");
        check(HasTrigger("MenuItem", "IsHighlighted") && HasTrigger("MenuItem", "IsKeyboardFocused") &&
              HasTrigger("MenuItem", "IsChecked") && HasTrigger("MenuItem", "IsSubmenuOpen") &&
              HasTrigger("ComboBoxItem", "IsHighlighted") && HasTrigger("ComboBoxItem", "IsSelected") &&
              HasTrigger("ComboBox", "IsDropDownOpen") && HasTrigger("ComboBox", "IsKeyboardFocusWithin") &&
              new[] { "MenuItem", "ComboBoxItem", "ComboBox" }.All(t => HasTrigger(t, "IsEnabled")),
            "Popup templates define highlighted, focused, selected, open and disabled states");
        var editMenu = doc.Root!.Elements(w + "ContextMenu").Single(e => (string?)e.Attribute(x + "Key") == "EditMenu");
        check(Setter(Style("TextBox"), "ContextMenu") == "{DynamicResource EditMenu}" &&
              editMenu.Elements(w + "MenuItem").All(e => e.Attribute("Command") != null && ((string?)e.Attribute("CommandTarget"))?.Contains("PlacementTarget") == true),
            "The note editing menu uses the same theme and directs commands to the originating text field");
    }
}
