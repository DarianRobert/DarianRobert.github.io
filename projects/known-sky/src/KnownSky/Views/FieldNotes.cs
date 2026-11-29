using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using KnownSky.Core;

namespace KnownSky;

internal sealed class FieldNotes : DockPanel
{
    private AtlasStore store;
    private readonly StackPanel header = new()
    {
        Margin = new(21, 19, 21, 0)
    };
    private readonly StackPanel body = new()
    {
        Margin = new(21, 2, 21, 22)
    };
    private readonly ScrollViewer scroll;
    private Atlas? atlas;
    private Topic? topic;
    private bool editing, wide, restoring;
    private int renderGeneration;
    private readonly List<FrameworkElement> readingBlocks = [];
    internal event Action? Expand;
    internal event Action? ConnectionsChanged;
    internal void SetWide(bool value)
    {
        if (wide == value) return;
        wide = value;
        header.MaxWidth = body.MaxWidth = wide ? 840 : double.PositiveInfinity;
        Render();
    }
    private void SetReadingSize(int amount)
    {
        try { AppearanceManager.Save(AppearanceManager.Current with { ReadingSize = Math.Clamp(AppearanceManager.Current.ReadingSize + amount,13,28) }); }
        catch (Exception ex) { Sheet.Notice(Window.GetWindow(this),ex.Message); return; }
        Render();
    }
    private void CapturePosition()
    {
        if (restoring || topic == null || readingBlocks.Count == 0 || !IsVisible || !scroll.IsLoaded) return;
        double offset = scroll.VerticalOffset;
        for (int i = readingBlocks.Count-1; i>=0; i--)
        {
            var row = readingBlocks[i];
            double y = row.TranslatePoint(new Point(),body).Y;
            if (offset < y && i > 0) continue;
            var place = new ReadingPlace(i, Math.Clamp((offset-y)/Math.Max(1,row.ActualHeight),0,1));
            if (topic.ReadingPosition != place) { topic.ReadingPosition = place; Changed?.Invoke(); }
            return;
        }
    }
    private NoteBlock? anchor;
    private TextBox? anchorBox;
    private readonly Dictionary<NoteBlock, TextBox> boxes = [];
    internal event Action? Changed, MapDetailsChanged, AddChild, EditTopic, MoveTopic, DeleteTopic, LinkTopic;
    internal event Action<Guid>? Explore, Locate, Review;
    internal Func<Guid,Coverage>? GetCoverage;
    internal void ChangeStore(AtlasStore next) { store=next; topic=null; editing=false; anchor=null; }
    internal FieldNotes(AtlasStore store)
    {
        this.store = store;
        SetResourceReference(BackgroundProperty, "Panel");
        SetDock(header, Dock.Top);
        Children.Add(header);
        scroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Children.Add(scroll);
        scroll.ScrollChanged += (_,e) => { if (e.VerticalChange != 0 && e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0) CapturePosition(); };
        AllowDrop = true;
        PreviewDragOver += (_, e) =>
        {
            if (!editing || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        };
        PreviewDrop += (_, e) =>
        {
            if (!editing || e.Data.GetData(DataFormats.FileDrop) is not string[] files)
                return;
            e.Handled = true;
            foreach (var pair in boxes)
            {
                var box = pair.Value;
                var p = e.GetPosition(box);
                if (p.X < 0 || p.Y < 0 || p.X > box.ActualWidth || p.Y > box.ActualHeight)
                    continue;
                int at = box.GetCharacterIndexFromPoint(p, true);
                box.Focus();
                box.Select(Math.Clamp(at, 0, box.Text.Length), 0);
                break;
            }

            ImportImages(files);
        };
        PreviewKeyDown += (_, e) =>
        {
            if (editing && e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                try
                {
                    if (Clipboard.ContainsImage())
                    {
                        PasteImage();
                        e.Handled = true;
                    }
                }
                catch (Exception ex)
                {
                    Warn(ex);
                }
            }
        };
    }

    internal void Show(Atlas data, Topic? selected)
    {
        atlas = data;
        if (topic?.Id != selected?.Id)
        {
            editing = false;
            anchor = null;
            anchorBox = null;
            restoring = true;
        }

        topic = selected;
        Render();
    }

    internal void Edit()
    {
        if (topic == null)
            return;
        editing = true;
        if (topic.Notes.Count == 0)
        {
            topic.Notes.Add(NoteBlock.Paragraph());
            Changed?.Invoke();
        }

        Render();
        var first = topic.Notes.FirstOrDefault(b => b.Type != BlockType.Image);
        if (first != null && boxes.TryGetValue(first, out var box))
            box.Focus();
    }

    private void Render()
    {
        restoring = true;
        int generation = ++renderGeneration;
        var place = topic?.ReadingPosition;
        readingBlocks.Clear();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            if (generation != renderGeneration) return;
            UpdateLayout();
            if (place != null && readingBlocks.Count > 0)
            {
                var row = readingBlocks[Math.Clamp(place.Block,0,readingBlocks.Count-1)];
                scroll.ScrollToVerticalOffset(row.TranslatePoint(new Point(),body).Y + Math.Clamp(place.Fraction,0,1)*row.ActualHeight);
            }
            else scroll.ScrollToTop();
            UpdateLayout();
            restoring = false;
        }));
        header.Children.Clear();
        body.Children.Clear();
        boxes.Clear();
        anchorBox = null;
        if (topic == null || atlas == null)
        {
            UI.Add(header, UI.Tag("Field notes"), 11);
            UI.Add(header, UI.Text("Choose an object", 25, "Ink", true), 10);
            UI.Add(body, UI.Text("Select a galaxy, star or planet to open its notes.", 16, "Soft"));
            return;
        }

        var level = atlas.LevelOf(topic);
        var tag = UI.Tag(level.Body.ToString() + "   /   " + level.Name);
        var subject = atlas.PathTo(topic)[0];
        var artwork = SubjectArt.For(subject);
        var identity = new StackPanel { Orientation = Orientation.Horizontal };
        var badge = new Image { Source = SubjectBadge.Get(artwork), Width = 21, Height = 21, Margin = new(0,0,7,0), ToolTip = subject.Title + " · " + SubjectBadge.Name(artwork) };
        RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.NearestNeighbor);
        System.Windows.Automation.AutomationProperties.SetName(badge, (string)badge.ToolTip);
        identity.Children.Add(badge); tag.VerticalAlignment = VerticalAlignment.Center; identity.Children.Add(tag);
        UI.Add(header,identity,6);
        var title = UI.Text(topic.Title, 27, "Ink", true);
        title.MaxHeight = 80;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = topic.Title;
        UI.Add(header, title, 11);
        var bar = new WrapPanel();
        AddTool(bar, editing ? "Done editing" : "Edit note", () =>
        {
            if (editing)
            {
                editing = false;
                Render();
            }
            else
                Edit();
        }, editing ? "Accent" : null);
        AddTool(bar, wide ? "Back to map" : "Expand", () => Expand?.Invoke(), "Ghost", "Toggle full-width notes (F11)");
        if (wide) {
            AddTool(bar,"A−",()=>SetReadingSize(-1),"Ghost","Decrease reading text size");
            AddTool(bar,"A+",()=>SetReadingSize(1),"Ghost","Increase reading text size");
        }
        AddTool(bar, "Explore", () => Explore?.Invoke(topic.Id), "Ghost", "Open this object’s system");
        if (!editing && GetCoverage?.Invoke(topic.Id).Total > 0)
            AddTool(bar, "Revise", () => Review?.Invoke(topic.Id), "Ghost", "Review questions on this topic and its children");
        var more = UI.Button("···", () =>
        {
        }, "Ghost", "Topic actions");
        more.Click += (_, _) => Menu(more);
        bar.Children.Add(more);
        UI.Add(header, bar);
        UI.Add(header, UI.Rule());
        if (editing)
        {
            var tools = new WrapPanel();
            AddTool(tools, "+ Text", () => Insert([NoteBlock.Paragraph()]), null, "Insert a paragraph at the caret");
            AddTool(tools, "+ Heading", () => Insert([NoteBlock.Heading("")]), null, "Insert a heading at the caret");
            AddTool(tools, "+ Code", () => Insert([new NoteBlock { IsCode = true }]), null, "Insert selectable, monospaced code");
            AddTool(tools, "+ Image", ChooseImage, "Accent", "Insert an image or diagram at the caret");
            UI.Add(body, tools, 5);
            UI.Add(body, UI.Text("Place the cursor where the image should appear. You can also paste a screenshot.", 13, "Quiet"), 12);
        }
        else
            UI.Add(body, UI.Tag("Field notes"), 10);
        foreach (var block in topic.Notes)
            DrawBlock(block);
        if (!editing && (topic.Notes.Count == 0 || topic.Notes.All(b => b.Type != BlockType.Image && string.IsNullOrWhiteSpace(b.Text))))
            UI.Add(body, UI.Text("Your notes for this topic go here.", 15, "Quiet"), 10);
        if (!editing)
        {
            Recall();
            Relationships();
        }
    }

    private static void AddTool(Panel row, string text, Action action, string? style = null, string? help = null)
    {
        var b = UI.Button(text, action, style, help);
        b.Padding = new(9, 5, 9, 5);
        b.Margin = new(0, 0, 4, 4);
        row.Children.Add(b);
    }

    private void Menu(Button b)
    {
        var menu = new ContextMenu();
        void Add(string text, Action action)
        {
            var item = new MenuItem
            {
                Header = text
            };
            Transitions.MenuAction(item, menu, action);
            menu.Items.Add(item);
        }

        Add("Add child topic", () => AddChild?.Invoke());
        Add("Rename or change level", () => EditTopic?.Invoke());
        Add("Move to another parent", () => MoveTopic?.Invoke());
        Add("Link to another topic", () => LinkTopic?.Invoke());
        menu.Items.Add(new Separator());
        Add("Delete this branch…", () => DeleteTopic?.Invoke());
        UI.OpenMenu(menu, b);
    }

    private void DrawBlock(NoteBlock block)
    {
        var card = new StackPanel();
        if (editing)
        {
            var row = new DockPanel();
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };
            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
            void Tiny(string title, string help, Action act)
            {
                var b = UI.Button(title, act, "Ghost", help);
                b.Padding = new(7, 1, 7, 1);
                b.FontSize = 14;
                actions.Children.Add(b);
            }

            Tiny("↑", "Move block up", () => MoveBlock(block, -1));
            Tiny("↓", "Move block down", () => MoveBlock(block, 1));
            Tiny("×", "Remove block", () =>
            {
                if (Sheet.Confirm(Window.GetWindow(this), "Remove this block from the note?", "Remove block", "Remove"))
                {
                    topic!.Notes.Remove(block);
                    anchor = null;
                    Rebuild();
                }
            });
            row.Children.Add(UI.Text(block.IsCode ? "Code" : block.Type.ToString(), 12, "Quiet", true));
            UI.Add(card, row, 3);
        }

        if (block.Type == BlockType.Image)
        {
            try
            {
                var path = store.AssetPath(block.Asset!);
                var bitmap = UI.Bitmap(path, wide ? 1200 : 690);
                var surface = new DiagramSurface(bitmap, block.Marks) { Width = 550, Height = 550.0 * bitmap.PixelHeight / bitmap.PixelWidth, IsHitTestVisible = false };
                var img = new Viewbox { Child = surface, Stretch = Stretch.Uniform, MaxHeight = wide ? 460 : 220, HorizontalAlignment = HorizontalAlignment.Center };
                var open = UI.Button("", () =>
                {
                    anchor = block;
                    anchorBox = null;
                    var viewer = new PictureWindow(Window.GetWindow(this), path, block);
                    if (viewer.ShowDialog() == true)
                    {
                        block.Marks = viewer.Marks;
                        Rebuild();
                    }
                }, null, "Enlarge or annotate diagram");
                open.Padding = new(2);
                open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                open.Content = img;
                UI.Add(card, open, 4);
            }
            catch (Exception)
            {
                UI.Add(card, UI.Text("Image unavailable", 14, "Gold"), 4);
            }

            if (editing)
            {
                var caption = EditBox(block, true);
                caption.ToolTip = "Image caption";
                UI.Add(card, caption, 4);
            }
            else if (block.Text.Length != 0)
            {
                var cap = UI.Text(block.Text, 13, "Quiet");
                cap.FontStyle = FontStyles.Italic;
                UI.Add(card, cap, 2);
            }
        }
        else if (editing)
            UI.Add(card, EditBox(block, false));
        else if (block.IsCode)
        {
            var code = new TextBox
            {
                Text = block.Text, IsReadOnly = true, FontFamily = UI.Font("Mono"), FontSize = wide ? AppearanceManager.Current.ReadingSize - 2 : 13,
                TextWrapping = TextWrapping.NoWrap, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new(9, 7, 9, 7)
            };
            System.Windows.Automation.AutomationProperties.SetName(code, "Code example");
            UI.Add(card, code);
        }
        else if (!string.IsNullOrWhiteSpace(block.Text))
        {
            var t = UI.Text(block.Text, block.Type == BlockType.Heading ? (wide ? AppearanceManager.Current.ReadingSize+5 : 19) : (wide ? AppearanceManager.Current.ReadingSize : 16), block.Type == BlockType.Heading ? "Ink" : "Soft", block.Type == BlockType.Heading);
            if (block.Type == BlockType.Paragraph)
                t.LineHeight = wide ? Math.Ceiling(AppearanceManager.Current.ReadingSize * 1.5) : 23;
            UI.Add(card, t);
        }

        readingBlocks.Add(card);
        UI.Add(body, card, editing ? 13 : 11);
    }

    private TextBox EditBox(NoteBlock block, bool caption)
    {
        var box = new TextBox
        {
            Text = block.Text,
            FontSize = wide ? AppearanceManager.Current.ReadingSize : 15,
            AcceptsReturn = !caption,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = caption ? 31 : 41,
            FontWeight = block.Type == BlockType.Heading ? FontWeights.SemiBold : FontWeights.Normal
        };
        if (block.IsCode)
        {
            box.FontFamily = UI.Font("Mono");
            box.FontSize = wide ? AppearanceManager.Current.ReadingSize - 2 : 13;
            box.TextWrapping = TextWrapping.NoWrap;
            box.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        box.GotKeyboardFocus += (_, _) =>
        {
            anchor = block;
            anchorBox = box;
        };
        box.TextChanged += (_, _) =>
        {
            block.Text = box.Text;
            Changed?.Invoke();
        };
        boxes[block] = box;
        return box;
    }

    private void MoveBlock(NoteBlock block, int shift)
    {
        if (topic == null)
            return;
        int at = topic.Notes.IndexOf(block), to = at + shift;
        if (to < 0 || to >= topic.Notes.Count)
            return;
        (topic.Notes[at], topic.Notes[to]) = (topic.Notes[to], topic.Notes[at]);
        anchor = block;
        Rebuild();
    }

    private void Rebuild()
    {
        Changed?.Invoke();
        Render();
    }

    private void Insert(List<NoteBlock> insert)
    {
        if (topic == null || insert.Count == 0)
            return;
        int pos = anchorBox?.SelectionStart ?? anchor?.Text.Length ?? 0, length = anchorBox?.SelectionLength ?? 0;
        NoteInsertion.AtCaret(topic.Notes, anchor, pos, length, insert);
        anchor = insert[^1];
        Rebuild();
        if (boxes.TryGetValue(anchor, out var field))
        {
            field.Focus();
            field.BringIntoView();
        }
    }

    private void ChooseImage()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Insert an image or diagram",
            Filter = "Images and diagrams|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.svg|All files|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        ImportImages(dialog.FileNames);
    }

    private void ImportImages(IEnumerable<string> paths)
    {
        try
        {
            var added = new List<NoteBlock>();
            foreach (var file in paths)
            {
                using var stream = File.OpenRead(file);
                if (Path.GetExtension(file).Equals(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    added.Add(NoteBlock.Picture(store.StoreImage(DiagramImport.RenderSvg(stream))));
                    continue;
                }

                var dec = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
                added.Add(NoteBlock.Picture(SaveBitmap(dec.Frames[0])));
            }

            Insert(added);
        }
        catch (Exception ex)
        {
            Warn(ex);
        }
    }

    private string SaveBitmap(BitmapSource image)
    {
        if ((long)image.PixelWidth * image.PixelHeight > 52_000_000)
            throw new InvalidDataException("Resize this image to 52 megapixels or less, then try again.");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var data = new MemoryStream();
        encoder.Save(data);
        return store.StoreImage(data.ToArray());
    }

    private void PasteImage()
    {
        var img = Clipboard.GetImage();
        if (img != null)
            Insert([NoteBlock.Picture(SaveBitmap(img))]);
    }

    private void Warn(Exception e) => Sheet.Notice(Window.GetWindow(this), "Could not insert the image. " + e.Message);
    private void Recall()
    {
        if (topic == null) return;
        var current = topic;
        var coverage = GetCoverage?.Invoke(current.Id) ?? default;
        UI.Add(body, UI.Rule());
        UI.Add(body, UI.Tag("Revision flight"), 7);
        if (coverage.Total > 0)
        {
            UI.Add(body, UI.Text($"{coverage.Description}   ·   {coverage.Covered} of {coverage.Total} covered", 16, "Ink", true), 4);
            UI.Add(body, UI.Text("Includes this topic and its children.", 13, "Quiet"), 9);
        }
        else UI.Add(body, UI.Text("Add a question to send a rocket to this topic.", 14, "Soft"), 9);
        foreach (var card in current.Cards())
        {
            string kind = card.Format switch { QuestionFormat.Cloze=>"Fill in the blank", QuestionFormat.MultipleChoice=>"Multiple choice", _=>"Recall" };
            UI.Add(body, UI.Text(kind+" · "+card.Question, 15), 3);
            var controls = new WrapPanel();
            AddTool(controls,"Edit question",()=>EditCard(card),"Ghost");
            AddTool(controls,"Remove",()=>{
                if (!Sheet.Confirm(Window.GetWindow(this), "Remove this question from the flight?", "Remove question", "Remove")) return;
                current.RemoveCard(card); MapDetailsChanged?.Invoke(); Rebuild();
            },"Ghost");
            UI.Add(body,controls,5);
        }
        var actions = new WrapPanel();
        if (coverage.Total>0) AddTool(actions,"Start revision",()=>Review?.Invoke(current.Id),"Accent");
        AddTool(actions,"+ Question",()=>EditCard(null),"Ghost");
        UI.Add(body,actions);
        void EditCard(RecallCard? card)
        {
            var dialog = new CardEditor(Window.GetWindow(this),card);
            if (dialog.ShowDialog()!=true) return;
            var result = dialog.Result;
            if (card == null) current.AddCard(result);
            else
            {
                if (card.Question != result.Question || card.Answer != result.Answer || card.Format != result.Format || !card.Choices.SequenceEqual(result.Choices))
                    card.Rating = RecallRating.Unreviewed;
                card.Question = result.Question; card.Answer = result.Answer;
                card.Format = result.Format; card.Choices = result.Choices; card.Explanation = result.Explanation;
            }
            MapDetailsChanged?.Invoke(); Rebuild();
        }
    }

    private void Relationships()
    {
        if (topic == null || atlas == null)
            return;
        UI.Add(body, UI.Rule());
        var children = atlas.Children(topic.Id);
        UI.Add(body, UI.Tag("Orbiting topics  ·  " + children.Count), 7);
        foreach (var c in children)
        {
            var b = UI.Button(UI.Glyph(atlas.LevelOf(c).Body) + "   " + c.Title, () => Locate?.Invoke(c.Id), "Ghost");
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            UI.Add(body, b, 2);
        }

        var add = UI.Button("+ Child topic", () => AddChild?.Invoke());
        add.HorizontalAlignment = HorizontalAlignment.Left;
        UI.Add(body, add, 10);
        UI.Add(body, UI.Rule());
        UI.Add(body, UI.Tag("Connections"), 7);
        foreach (var l in atlas.Links.Where(l => l.From == topic.Id || l.To == topic.Id))
        {
            bool outgoing = l.From == topic.Id;
            Guid other = outgoing ? l.To : l.From;
            var row = new DockPanel();
            var remove = UI.Button("×", () =>
            {
                if (Sheet.Confirm(Window.GetWindow(this), "Remove this connection?", "Remove connection"))
                {
                    atlas.Links.Remove(l);
                    ConnectionsChanged?.Invoke();
                    Rebuild();
                }
            }, "Ghost", "Remove connection");
            remove.Padding = new(5, 0, 5, 0);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            var link = UI.Button("", () => Locate?.Invoke(other), "Ghost");
            link.Content = UI.Text((outgoing ? "→ " : "← ") + l.Label + " · " + atlas.Find(other)!.Title, 14, "Mint");
            link.HorizontalContentAlignment = HorizontalAlignment.Left;
            row.Children.Add(link);
            UI.Add(body, row, 2);
        }

        var connect = UI.Button("+ Link topic", () => LinkTopic?.Invoke());
        connect.HorizontalAlignment = HorizontalAlignment.Left;
        UI.Add(body, connect);
    }
}
