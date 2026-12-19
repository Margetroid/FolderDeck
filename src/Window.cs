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
    public Deck(string path, string[] state)
    {
        folder = path;
        Title = "FolderDeck";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        Foreground = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.Manual;
        var area = SystemParameters.WorkArea;
        Width = 410;
        Left = area.Right - Width - 30 - (cards.Count % 3) * 36;
        Top = area.Top + 36 + (cards.Count % 7) * 62;
        tint = cards.Count % 4;
        if (state == null)
            Place(area);
        if (state != null)
        {
            Func<int, double> num = i => Double.Parse(state[i], CultureInfo.InvariantCulture);
            Left = num(0);
            Top = num(1);
            Width = Math.Max(290, num(2));
            expanded = Math.Max(160, num(3));
            folded = Boolean.Parse(state[4]);
            tint = int.Parse(state[5]) % 4;
            if (state.Length > 12 && "LRTB".Contains(state[12]) && state[12].Length == 1)
                edge = state[12];
            active = state.Length > 11 ? state[11] == "True" : !folded;
            if (state.Length >= 11)
            {
                group = state[9];
                int.TryParse(state[10], out rank);
            }
            if (state.Length >= 9)
            {
                glass = state[7] == "True";
                int value;
                if (int.TryParse(state[8], out value))
                    transparency = Math.Max(15, Math.Min(75, value));
            }
        }
        Height = folded ? 60 : expanded;
        if (Left + 100 > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth ||
            Left < SystemParameters.VirtualScreenLeft || Top < SystemParameters.VirtualScreenTop ||
            Top + 55 > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
        {
            Left = area.Right - Width - 24;
            Top = area.Top + 30;
        }
        frame.CornerRadius = new CornerRadius(19);
        frame.BorderThickness = new Thickness(0);
        Icon = Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle, Int32Rect.Empty,
                                                   System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        SourceInitialized += delegate
        {
            ApplyGlass();
        };
        SizeChanged += delegate
        {
            ClipGlass();
        };
        var surface = new Grid { Background = Brushes.Transparent, ClipToBounds = true };
        surface.Children.Add(frame);
        Content = surface;
        var root = new Grid();
        frame.Child = root;
        var bar = new DockPanel { Height = 58, VerticalAlignment = VerticalAlignment.Top,
                                  Margin = new Thickness(11, 0, 11, 0), Background = Brushes.Transparent };
        header.Child = bar;
        header.Height = 58;
        header.VerticalAlignment = VerticalAlignment.Top;
        header.BorderBrush = B("#00FFFFFF");
        root.Children.Add(header);
        Action<Border, Dock> put = (b, d) =>
        {
            b.Width = 33;
            b.Height = 33;
            b.Margin = new Thickness(2, 0, 2, 0);
            DockPanel.SetDock(b, d);
            bar.Children.Add(b);
        };
        var handle = Box(Dots(true), 7);
        handle.Cursor = Cursors.SizeAll;
        handle.ToolTip = "拖动卡片，拖到其他标题栏可合并";
        handle.Opacity = 0.55;
        handle.MouseEnter += delegate
        {
            handle.Opacity = 1;
        };
        handle.MouseLeave += delegate
        {
            handle.Opacity = 0.55;
        };
        put(handle, Dock.Left);
        handle.Width = 17;
        put(Tool(arrow, "展开或收起", Fold), Dock.Left);
        put(Tool(Dots(false), "更多选项", Menu), Dock.Right);
        addBtn = Tool(null, "添加文件夹标签", PickTab);
        put(addBtn, Dock.Right);
        count.VerticalAlignment = VerticalAlignment.Center;
        count.Margin = new Thickness(8, 0, 10, 0);
        badge.Child = count;
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.CornerRadius = new CornerRadius(11);
        badge.Height = 23;
        badge.Margin = new Thickness(4, 0, 5, 0);
        DockPanel.SetDock(badge, Dock.Right);
        bar.Children.Add(badge);
        tabs.Content = row;
        bar.Children.Add(tabs);
        tabs.PreviewMouseWheel += (s, e) =>
        {
            tabs.ScrollToHorizontalOffset(tabs.HorizontalOffset + (e.Delta > 0 ? -100 : 100));
            e.Handled = true;
        };
        EnableHeader(header);
        scroll.Margin = new Thickness(12, 66, 10, 18);
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroll.Content = items;
        root.Children.Add(scroll);
        InstallRail(root);
        scroll.ScrollChanged += (s, e) =>
        {
            double w = scroll.ViewportWidth;
            if (w > 0 && items.Children.Count == 1 && ((Border)items.Children[0]).Height == 150)
            {
                ((Border)items.Children[0]).Width = w - 1;
                return;
            }
            if (w > 0)
                items.ItemWidth = Math.Floor(w / Math.Max(1, Math.Floor(w / 89)));
        };
        grip = Box(null, 0);
        grip.Width = 23;
        grip.Height = 23;
        grip.HorizontalAlignment = HorizontalAlignment.Right;
        grip.VerticalAlignment = VerticalAlignment.Bottom;
        grip.Margin = new Thickness(0);
        grip.Cursor = Cursors.SizeNWSE;
        root.Children.Add(grip);
        double dx = 0, dy = 0;
        grip.MouseLeftButtonDown += (s, e) =>
        {
            var pt = e.GetPosition(this);
            dx = Width - pt.X;
            dy = Height - pt.Y;
            grip.CaptureMouse();
        };
        grip.MouseMove += (s, e) =>
        {
            if (grip.IsMouseCaptured)
            {
                var p = e.GetPosition(this);
                Width = Math.Max(290, p.X + dx);
                Height = expanded = Math.Max(160, p.Y + dy);
            }
        };
        grip.MouseLeftButtonUp += delegate
        {
            grip.ReleaseMouseCapture();
            ArrangeStack();
            Save();
        };
        AllowDrop = true;
        PreviewDragOver += (s, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (s, e) =>
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null)
                foreach (var f in files.Where(Directory.Exists))
                    AddTab(f);
            e.Handled = true;
        };
        Deactivated += delegate
        {
            if (edge != "")
                return;
            SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
        };
        EdgeEvents();
        Closed += delegate
        {
            ClearLip();
            debounce.Stop();
            if (watch != null)
                watch.Dispose();
            var stack = StackCards();
            cards.Remove(this);
            if (!loading && stack.Count > 1)
            {
                var rest = StackCards();
                (rest.FirstOrDefault(c => c.active) ?? rest[0]).ArrangeStack();
            }
            if (cards.Count == 0 && !loading)
                Quit();
            else
                Save();
        };
        debounce.Interval = TimeSpan.FromMilliseconds(400);
        debounce.Tick += delegate
        {
            debounce.Stop();
            Refresh();
        };
        Paint();
        LayoutCard();
        Bind();
        cards.Add(this);
        DrawTabs();
    }
}
