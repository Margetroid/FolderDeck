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
    static List<Deck> cards = new List<Deck>();
    static string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                        "FolderDeck", "layout.txt");
    static Forms.NotifyIcon tray;
    static System.Drawing.Icon appIcon =
        System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
    static bool loading = true;
    static System.Threading.Mutex mutex;
    string folder = "";
    double expanded = 348;
    bool folded;
    bool glass, blurActive;
    int transparency = 42;
    [StructLayout(LayoutKind.Sequential)]
    struct Accent
    {
        public int state, flags, color, animation;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Data
    {
        public int attribute;
        public IntPtr ptr;
        public int size;
    }
    [DllImport("user32.dll")]
    static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref Data data);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateRoundRectRgn(int x, int y, int w, int h, int rx, int ry);
    [DllImport("user32.dll")]
    static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    void ClipGlass()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !blurActive || ActualWidth <= 0)
            return;
        var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        int r = (int)(38 * scale);
        var region = CreateRoundRectRgn(0, 0, (int)Math.Round(ActualWidth * scale) + 1,
                                        (int)Math.Round(ActualHeight * scale) + 1, r, r);
        if (region != IntPtr.Zero && SetWindowRgn(hwnd, region, true) == 0)
            DeleteObject(region);
    }
    void ApplyGlass()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
            return;
        var policy = new Accent { state = glass ? 3 : 0 };
        var data = new Data { attribute = 19, size = Marshal.SizeOf(policy) };
        data.ptr = Marshal.AllocHGlobal(data.size);
        try
        {
            Marshal.StructureToPtr(policy, data.ptr, false);
            blurActive = SetWindowCompositionAttribute(hwnd, ref data) && glass;
        }
        catch (EntryPointNotFoundException)
        {
            blurActive = false;
        }
        finally
        {
            Marshal.FreeHGlobal(data.ptr);
        }
        if (blurActive)
            ClipGlass();
        else
            SetWindowRgn(hwnd, IntPtr.Zero, true);
        Paint();
    }
    int tint, page;
    string[] colors = { "#88E5D0", "#B9B1FF", "#FFCA95", "#95CEFF" };
    WrapPanel items = new WrapPanel();
    TextBlock title = new TextBlock(), count = new TextBlock();
    Grid arrow = new Grid();
    Border addBtn;
    Brush Rest(Border b)
    {
        var c = ((SolidColorBrush)B(colors[tint])).Color;
        return b == addBtn ? new SolidColorBrush(Color.FromArgb(48, c.R, c.G, c.B)) : B("#0EFFFFFF");
    }
    Border Tool(UIElement icon, string tip, Action action)
    {
        var b = Box(icon, 10);
        b.Background = Rest(b);
        b.ToolTip = tip;
        b.Cursor = Cursors.Hand;
        ToolTipService.SetInitialShowDelay(b, 350);
        b.MouseEnter += delegate
        {
            Tint(b, B("#25FFFFFF"));
        };
        b.MouseLeave += delegate
        {
            Tint(b, Rest(b));
        };
        b.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            b.CaptureMouse();
            b.Background = B("#42FFFFFF");
        };
        b.LostMouseCapture += delegate
        {
            b.Background = Rest(b);
        };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            if (!b.IsMouseCaptured)
                return;
            var pt = e.GetPosition(b);
            b.ReleaseMouseCapture();
            if (new Rect(b.RenderSize).Contains(pt))
                action();
        };
        return b;
    }
    static Grid Dots(bool drag)
    {
        var g = new Grid { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Center,
                           VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < (drag ? 6 : 3); i++)
        {
            double size = drag ? 2.6 : 3.2;
            g.Children.Add(new System.Windows.Shapes.Ellipse {
                Width = size, Height = size, Fill = B("#DFE9F2FA"), HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness((drag ? 6 + 6 * (i % 2) : 3 + 6 * i) - size / 2,
                                       (drag ? 3 + 6 * (i / 2) : 9) - size / 2, 0, 0)
            });
        }
        return g;
    }
    static UIElement StrokeIcon(string path, Brush color)
    {
        return new System.Windows.Shapes.Path { Data = Geometry.Parse(path),
                                                Stroke = color,
                                                StrokeThickness = 1.8,
                                                StrokeStartLineCap = PenLineCap.Round,
                                                StrokeEndLineCap = PenLineCap.Round,
                                                StrokeLineJoin = PenLineJoin.Round,
                                                Stretch = Stretch.None,
                                                Width = 18,
                                                Height = 18,
                                                HorizontalAlignment = HorizontalAlignment.Center,
                                                VerticalAlignment = VerticalAlignment.Center };
    }

    Border frame = new Border(), header = new Border(), badge = new Border();
    ScrollViewer scroll = new ScrollViewer();
    FileSystemWatcher watch;
    DispatcherTimer debounce = new DispatcherTimer();
    Border grip;
    Grid rail = new Grid();
    Border thumb = Box(null, 3);
    void UpdateRail()
    {
        double h = rail.ActualHeight, range = scroll.ScrollableHeight;
        double fade = Math.Min(0.22, 22 / Math.Max(1, scroll.ViewportHeight));
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        mask.GradientStops.Add(new GradientStop(scroll.VerticalOffset > 1 ? Colors.Transparent : Colors.White, 0));
        mask.GradientStops.Add(new GradientStop(Colors.White, fade));
        mask.GradientStops.Add(new GradientStop(Colors.White, 1 - fade));
        mask.GradientStops.Add(
            new GradientStop(range - scroll.VerticalOffset > 1 ? Colors.Transparent : Colors.White, 1));
        mask.Freeze();
        scroll.OpacityMask = range > 0 ? mask : null;
        if (range <= 0 || h < 1)
        {
            thumb.Visibility = Visibility.Hidden;
            rail.IsHitTestVisible = false;
            return;
        }
        thumb.Visibility = Visibility.Visible;
        rail.IsHitTestVisible = true;
        thumb.Height = Math.Min(h, Math.Max(24, h * scroll.ViewportHeight / scroll.ExtentHeight));
        thumb.Margin = new Thickness(0, (h - thumb.Height) * scroll.VerticalOffset / range, 0, 0);
    }
    void InstallRail(Grid root)
    {
        rail.HorizontalAlignment = HorizontalAlignment.Right;
        rail.Width = 14;
        rail.Margin = new Thickness(0, 70, 0, 24);
        rail.Background = Brushes.Transparent;
        thumb.VerticalAlignment = VerticalAlignment.Top;
        thumb.Width = 4;
        thumb.Background = B("#48FFFFFF");
        rail.Children.Add(thumb);
        root.Children.Add(rail);
        rail.SizeChanged += delegate
        {
            UpdateRail();
        };
        scroll.ScrollChanged += delegate
        {
            UpdateRail();
        };
        rail.MouseEnter += delegate
        {
            thumb.Width = 6;
            thumb.Background = B("#94FFFFFF");
        };
        rail.MouseLeave += delegate
        {
            thumb.Width = 4;
            thumb.Background = B("#48FFFFFF");
        };
        double offset = 0;
        Action<double> seek = y =>
        {
            double span = rail.ActualHeight - thumb.Height;
            if (span > 0)
                scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(1, (y - offset) / span)) * scroll.ScrollableHeight);
        };
        rail.MouseLeftButtonDown += (s, e) =>
        {
            double y = e.GetPosition(rail).Y;
            offset = y - thumb.Margin.Top;
            if (offset < 0 || offset > thumb.Height)
                offset = thumb.Height / 2;
            rail.CaptureMouse();
            seek(y);
            e.Handled = true;
        };
        rail.MouseMove += (s, e) =>
        {
            if (rail.IsMouseCaptured)
                seek(e.GetPosition(rail).Y);
        };
        rail.MouseLeftButtonUp += delegate
        {
            rail.ReleaseMouseCapture();
        };
        rail.MouseWheel += (s, e) =>
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset - e.Delta * 0.4);
            e.Handled = true;
        };
    }
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public IntPtr icon;
        public int index;
        public uint attr;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string display;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attr, out Info info, uint size, uint flags);
    static Brush B(string s)
    {
        return (Brush) new BrushConverter().ConvertFromString(s);
    }
    static Border Box(UIElement child, int radius)
    {
        return new Border { Child = child, CornerRadius = new CornerRadius(radius), Background = Brushes.Transparent };
    }
    static Border ActionBox(UIElement child, string tip, Action action)
    {
        var b = Box(child, 9);
        b.Cursor = Cursors.Hand;
        b.ToolTip = tip;
        b.MouseEnter += delegate
        {
            b.Background = B("#20FFFFFF");
        };
        b.MouseLeave += delegate
        {
            b.Background = Brushes.Transparent;
        };
        b.MouseLeftButtonDown += (s, e) =>
        { e.Handled = true; };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            action();
        };
        return b;
    }
    static TextBlock Glyph(string code)
    {
        return new TextBlock { Text = code, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15,
                               VerticalAlignment = VerticalAlignment.Center,
                               HorizontalAlignment = HorizontalAlignment.Center };
    }
}
