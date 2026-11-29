using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ResvgSharp;

namespace KnownSky.Core;

public static class DiagramImport
{
    // Render a self-contained static SVG once so that the note and its backup
    // can display the diagram offline on any machine.
    public static byte[] RenderSvg(Stream file)
    {
        using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 8 * 1024 * 1024 });
        var doc = XDocument.Load(reader);
        if (doc.Root is not XElement svg || svg.Name != XName.Get("svg", "http://www.w3.org/2000/svg"))
            throw new InvalidDataException("This file does not contain an SVG diagram.");
        foreach (var e in svg.DescendantsAndSelf())
        {
            if (e.Name.LocalName == "script")
                throw new InvalidDataException("Export a static SVG or a PNG image.");
            foreach (var attr in e.Attributes())
            {
                if (attr.Name.LocalName is "href" or "src" && !LocalReference(attr.Value))
                    throw new InvalidDataException("Embed linked images in the SVG, or export it as PNG.");
                CheckStyle(attr.Value);
            }

            if (e.Name.LocalName == "style")
                CheckStyle(e.Value);
        }

        var vb = Regex.Split(((string? )svg.Attribute("viewBox") ?? "").Trim(), @"[\s,]+");
        double vw = vb.Length == 4 ? Number(vb[2]) : 0, vh = vb.Length == 4 ? Number(vb[3]) : 0;
        double w = Dimension((string? )svg.Attribute("width")), h = Dimension((string? )svg.Attribute("height"));
        if (w <= 0)
            w = h > 0 && vw > 0 && vh > 0 ? h * vw / vh : vw;
        if (h <= 0)
            h = w > 0 && vw > 0 && vh > 0 ? w * vh / vw : vh;
        if (w <= 0 || h <= 0 || !double.IsFinite(w) || !double.IsFinite(h))
            throw new InvalidDataException("Give the SVG a width and height or a viewBox before importing it.");
        double scale = Math.Clamp(Math.Max(w, h), 1800, 3600) / Math.Max(w, h);
        int width = (int)Math.Max(1, Math.Round(w * scale)), height = (int)Math.Max(1, Math.Round(h * scale));
        if (vw <= 0 || vh <= 0)
            svg.SetAttributeValue("viewBox", FormattableString.Invariant($"0 0 {w} {h}"));
        svg.SetAttributeValue("width", width);
        svg.SetAttributeValue("height", height);
        return Resvg.RenderToPng(svg.ToString(SaveOptions.DisableFormatting), new ResvgOptions { Width = width, Height = height, ExportAreaDrawing = false, ExportAreaPage = true });
    }

    private static bool LocalReference(string reference)
    {
        string s = reference.Trim();
        return s.Length == 0 || s.StartsWith('#') || s.StartsWith("data:image/png;", StringComparison.OrdinalIgnoreCase) || s.StartsWith("data:image/jpeg;", StringComparison.OrdinalIgnoreCase) || s.StartsWith("data:image/gif;", StringComparison.OrdinalIgnoreCase);
    }

    private static void CheckStyle(string s)
    {
        if (s.Contains("@import", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Embed the SVG styles before importing.");
        foreach (Match m in Regex.Matches(s, @"url\(\s*([^)]*)\)", RegexOptions.IgnoreCase))
            if (!LocalReference(m.Groups[1].Value.Trim().Trim('"', '\'')))
                throw new InvalidDataException("Embed linked resources in the SVG or export it as PNG.");
    }

    private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n) ? n : 0;
    private static double Dimension(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;
        var m = Regex.Match(text.Trim(), @"^([+\-\d.eE]+)\s*(px|pt|pc|in|cm|mm)?$", RegexOptions.IgnoreCase);
        if (!m.Success)
            return 0;
        return Number(m.Groups[1].Value) * (m.Groups[2].Value.ToLowerInvariant() switch
        {
            "pt" => 96 / 72.0,
            "pc" => 16,
            "in" => 96,
            "cm" => 96 / 2.54,
            "mm" => 96 / 25.4,
            _ => 1
        });
    }
}
