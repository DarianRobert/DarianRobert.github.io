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

internal sealed class ConstellationEditor : Sheet
{
    internal string SetName => name.Text.Trim();
    internal List<Guid> Members { get; }

    private readonly TextBox name = new();
    internal ConstellationEditor(Window owner, Atlas atlas, Constellation? set = null) : base(owner, set == null ? "New constellation" : "Edit constellation", 530, 535)
    {
        name.Text = set?.Name ?? "";
        Members = set == null ? [] : [..set.Members];
        Field("Name", name);
        var order = new ListBox { MaxHeight=125, MinHeight=45 };
        System.Windows.Automation.AutomationProperties.SetName(order,"Reading order");
        var adjust = new WrapPanel();
        Field("Reading order",order); UI.Add(BodyPanel,adjust,10);
        void DrawOrder(int index = -1)
        {
            order.ItemsSource = Members.Select((id,i)=>$"{i+1}. {atlas.Find(id)?.Title}").ToList();
            if(index>=0 && index<Members.Count) order.SelectedIndex=index;
        }
        foreach(var (caption,delta) in new[] { ("Move earlier",-1), ("Move later",1) })
        {
            var button=UI.Button(caption,()=>{
                int i=order.SelectedIndex, j=i+delta;
                if(i<0 || j<0 || j>=Members.Count)return;
                (Members[i],Members[j])=(Members[j],Members[i]); DrawOrder(j); order.ScrollIntoView(order.SelectedItem);
            },"Ghost"); adjust.Children.Add(button);
        }
        DrawOrder(); Height=Math.Min(655,SystemParameters.WorkArea.Height-20);
        var search = new TextBox();
        Field("Find members", search);
        var items = new StackPanel();
        UI.Add(BodyPanel, new ScrollViewer { Height = 210, Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void Display()
        {
            items.Children.Clear();
            string q = search.Text.Trim();
            foreach (var t in atlas.Topics.Where(t => t.Title.Contains(q, StringComparison.OrdinalIgnoreCase)))
            {
                string path = string.Join(" › ", atlas.PathTo(t).Select(n => n.Title));
                var check = new CheckBox
                {
                    Content = UI.Text(path, 14, "Soft"),
                    IsChecked = Members.Contains(t.Id),
                    Margin = new(0, 3, 0, 3)
                };
                check.Checked += (_, _) =>
                {
                    if (!Members.Contains(t.Id))
                        Members.Add(t.Id);
                    DrawOrder();
                };
                check.Unchecked += (_, _) => { Members.Remove(t.Id); DrawOrder(); };
                items.Children.Add(check);
            }
        }

        search.TextChanged += (_, _) => Display();
        Display();
        Footer("Save constellation", () =>
        {
            if (SetName.Length == 0 || Members.Count < 2)
                Error.Text = "Enter a name and choose at least two topics.";
            else
                Accept();
        });
        Loaded += (_, _) => name.Focus();
    }
}
