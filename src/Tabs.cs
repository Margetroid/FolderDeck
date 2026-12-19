using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using System.Globalization;

public partial class Deck : Window
{
    void Menu()
    {
        var menu = BuildMenu();
        menu.PlacementTarget = addBtn;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.HorizontalOffset = -158;
        menu.VerticalOffset = 5;
        menuOpen = true;
        delay.Stop();
        menu.Closed += delegate
        {
            menuOpen = false;
            Arm();
        };
        menu.IsOpen = true;
    }
    static string DisplayName(FileSystemInfo f)
    {
        if (f is DirectoryInfo)
            return f.Name;
        int dot = f.Name.LastIndexOf('.');
        return dot > 0 ? f.Name.Substring(0, dot) : f.Name;
    }
    void Paint()
    {
        var accent = (SolidColorBrush)B(colors[tint]);
        count.Foreground = accent;
        arrow.Children.Clear();
        arrow.Children.Add(StrokeIcon("M4,7 L9,12 14,7", B("#F0F6FA")));
        addBtn.Background = Rest(addBtn);
        addBtn.Child = StrokeIcon("M3,9 L15,9 M9,3 L9,15", accent);
        var col = accent.Color;
        header.Background = new LinearGradientBrush(Color.FromArgb(25, col.R, col.G, col.B),
                                                    Color.FromArgb(12, col.R, col.G, col.B), 0);
        badge.Background = B("#440A101C");
        byte alpha = glass ? (byte)(255 * (100 - transparency) / 100) : (byte)241;
        frame.Background = new LinearGradientBrush(
            Color.FromArgb(alpha, (byte)(23 + col.R / 12), (byte)(27 + col.G / 12), (byte)(35 + col.B / 12)),
            Color.FromArgb((byte)(alpha - 2), 22, 26, 37), 65);
    }
    string group = Guid.NewGuid().ToString("N");
    int rank;
    List<Deck> StackCards()
    {
        return cards.Where(c => c.group == group).OrderBy(c => c.rank).ToList();
    }
    void SetFold(bool value)
    {
        folded = value;
        Height = value ? 60 : expanded;
        LayoutCard();
    }
    bool active = true;
    StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
    ScrollViewer tabs = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                                           VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                           VerticalAlignment = VerticalAlignment.Center };
    void DrawTabs()
    {
        row.Children.Clear();
        var list = StackCards();
        BadgeMode(list.Count);
        double w = Math.Max(78, Math.Min(158, (Width - 158) / list.Count));
        foreach (var entry in list)
        {
            var target = entry;
            var label = new TextBlock { Text = target.folder == "" ? "新标签页" : new DirectoryInfo(target.folder).Name,
                                        TextTrimming = TextTrimming.CharacterEllipsis,
                                        VerticalAlignment = VerticalAlignment.Center,
                                        HorizontalAlignment = HorizontalAlignment.Center,
                                        FontSize = 13,
                                        FontWeight = target == this ? FontWeights.SemiBold : FontWeights.Normal };
            var tab = Box(label, 9);
            tab.Width = w - 4;
            tab.Height = 35;
            tab.Margin = new Thickness(2, 0, 2, 0);
            tab.Padding = new Thickness(7, 0, 7, 0);
            tab.Cursor = Cursors.Hand;
            tab.ToolTip = target.folder == "" ? "选择文件夹" : target.folder;
            tab.Background = target == this ? B("#21FFFFFF") : Brushes.Transparent;
            label.Foreground = B(target == this ? colors[tint] : "#D2DFE5EE");

            tab.MouseEnter += delegate
            {
                if (target != this)
                    Tint(tab, B("#10FFFFFF"));
            };
            tab.MouseLeave += delegate
            {
                if (target != this)
                    Tint(tab, B("#00FFFFFF"));
            };
            tab.MouseLeftButtonDown += (s, e) =>
            { e.Handled = true; };
            tab.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                target.SelectTab();
            };
            row.Children.Add(tab);
            if (target == this)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                                                                             {
                                                                                 if (tab.Parent == row)
                                                                                     tab.BringIntoView();
                                                                             }));
        }
    }
    void BadgeMode(int n)
    {
        badge.Visibility = n == 1 && folder != "" ? Visibility.Visible : Visibility.Collapsed;
    }
    void ArrangeStack()
    {
        foreach (var c in StackCards())
        {
            c.active = c == this;
            if (c != this)
            {
                c.ClearLip();
                c.Topmost = false;
                c.edge = edge;
                c.Hide();
                c.Left = Left;
                c.Top = Top;
                c.Width = Width;
                c.expanded = expanded;
                c.SetFold(folded);
            }
        }
        DrawTabs();
        ClearLip();
        if (!IsVisible)
            Show();
        Snap(false);
        Arm();
    }
    void SelectTab()
    {
        var host = StackCards().FirstOrDefault(c => c.active) ?? this;
        if (host != this)
        {
            string path = host.folder;
            host.folder = folder;
            folder = path;
            int order = host.rank;
            host.rank = rank;
            rank = order;
            Bind();
            host.Bind();
            host.scroll.ScrollToTop();
            host.EnterContent(host.rank > order ? 1 : -1);
        }
        host.SetFold(false);
        host.ArrangeStack();
        host.Activate();
        Save();
    }
    void Fold()
    {
        SetFold(!folded);
        ArrangeStack();
        if (Motion)
        {
            var rot = (RotateTransform)arrow.RenderTransform;
            rot.BeginAnimation(RotateTransform.AngleProperty, Ease(folded ? 0 : -90, folded ? -90 : 0, 160));
            if (!folded)
                EnterContent(0);
        }
        Save();
    }
    void PickTab()
    {
        try
        {
            busy = true;
            ChooseTab();
        }
        finally
        {
            busy = false;
            Arm();
        }
    }
    void ChooseTab()
    {
        using (var picker =
                   new Forms.FolderBrowserDialog { Description = "添加文件夹标签", ShowNewFolderButton = false })
        {
            if (picker.ShowDialog() == Forms.DialogResult.OK)
                AddTab(picker.SelectedPath);
        }
    }
    void AddTab(string path)
    {
        var match = StackCards().FirstOrDefault(c => String.Equals(c.folder, path, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            match.SelectTab();
            return;
        }
        if (folder == "")
        {
            folder = path;
            Bind();
            SelectTab();
            return;
        }
        var tab = new Deck(path, null);
        tab.Join(this);
        tab.SelectTab();
    }
    void Join(Deck target)
    {
        if (group == target.group)
            return;
        int next = target.StackCards().Max(c => c.rank) + 1;
        foreach (var c in StackCards())
        {
            c.group = target.group;
            c.rank = next++;
        }
        target.ArrangeStack();
        Save();
    }
    void Separate()
    {
        var old = StackCards().First(c => c != this);
        group = Guid.NewGuid().ToString("N");
        rank = 0;
        edge = "";
        Topmost = false;
        old.ArrangeStack();
        SetFold(false);
        Place(SystemParameters.WorkArea);
        ArrangeStack();
        Save();
    }
    void StackAll()
    {
        int index = 0;
        var all = StackCards().Concat(cards.Where(c => c.group != group).OrderBy(c => c.rank)).ToList();
        foreach (var c in all)
        {
            c.group = group;
            c.rank = index++;
        }
        ArrangeStack();
        Save();
    }
    void EnableHeader(Border strip)
    {
        Point start = new Point();
        bool moving = false;
        double x = 0, y = 0;
        Deck anchor = null, hit = null;
        Action clear = () =>
        {
            if (hit != null)
            {
                hit.header.BorderBrush = B("#00FFFFFF");
                hit = null;
            }
        };
        strip.MouseLeftButtonDown += (s, e) =>
        {
            start = PointToScreen(e.GetPosition(this));
            anchor = this;
            x = anchor.Left;
            y = anchor.Top;
            moving = false;
            strip.CaptureMouse();
            e.Handled = true;
        };
        strip.MouseMove += (s, e) =>
        {
            if (!strip.IsMouseCaptured)
                return;
            var cursor = PointToScreen(e.GetPosition(this));
            var delta =
                PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(cursor - start);
            if (!moving && delta.Length < 5)
                return;
            if (!moving)
                foreach (var c in StackCards())
                    c.Opacity = 0.65;
            moving = true;
            anchor.Left = x + delta.X;
            anchor.Top = y + delta.Y;
            foreach (var c in StackCards())
            {
                c.Left = anchor.Left;
                c.Top = anchor.Top;
            }
            clear();
            foreach (var c in cards.Where(c => c.group != group && c.IsVisible))
            {
                var pt = c.PointFromScreen(cursor);
                if (pt.X >= 0 && pt.X < c.Width && pt.Y >= 0 && pt.Y < 58)
                {
                    hit = c;
                    c.header.BorderBrush = Brushes.Aquamarine;
                    break;
                }
            }
        };
        strip.MouseLeftButtonUp += (s, e) =>
        {
            if (!strip.IsMouseCaptured)
                return;
            var target = hit;
            strip.ReleaseMouseCapture();
            e.Handled = true;
            if (moving && target != null)
                Join(target);
            else
            {
                if (moving)
                    Snap(true);
                Arm();
                Save();
            }
        };
        strip.LostMouseCapture += delegate
        {
            foreach (var c in StackCards())
                c.Opacity = 1;
            clear();
        };
    }
    void LayoutCard()
    {
        header.CornerRadius = folded ? new CornerRadius(19) : new CornerRadius(19, 19, 0, 0);
        header.BorderThickness = new Thickness(0, 0, 0, folded ? 0 : 1);
        arrow.RenderTransformOrigin = new Point(0.5, 0.5);
        arrow.RenderTransform = new RotateTransform(folded ? -90 : 0);
        rail.Visibility = scroll.Visibility = grip.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
    }
}
