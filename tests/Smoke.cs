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
    static void Pump(int ms)
    {
        var loop = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += delegate
        {
            timer.Stop();
            loop.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(loop);
    }
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (DisplayName(new FileInfo("image.final.png")) != "image.final" ||
            DisplayName(new FileInfo(".config")) != ".config" || DisplayName(new DirectoryInfo("v1.2")) != "v1.2")
            return 20;
        config = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
        var c = new Deck(args[1], null);
        c.Show();
        c.UpdateLayout();
        c.glass = true;
        c.ApplyGlass();
        bool active = c.blurActive;
        c.transparency = 65;
        c.Paint();
        bool valid = ((LinearGradientBrush)c.frame.Background).GradientStops[0].Color.A == 89;
        c.glass = false;
        c.ApplyGlass();
        if (!valid || c.blurActive)
            return 3;
        if (!active)
            return 4;
        var testMenu = c.BuildMenu();
        testMenu.PlacementTarget = c.addBtn;
        testMenu.IsOpen = true;
        testMenu.UpdateLayout();
        if (testMenu.ActualHeight < 200)
            return 21;
        testMenu.IsOpen = false;
        NewCard();
        var other = cards.Last();
        other.UpdateLayout();
        if (cards.Count != 2 || other.folder != "" || other.header.BorderThickness.Bottom != 1)
            return 5;
        if (SystemParameters.WorkArea.Width >= 880 &&
            new Rect(c.Left, c.Top, c.Width, c.Height)
                .IntersectsWith(new Rect(other.Left, other.Top, other.Width, other.Height)))
            return 6;
        other.Fold();
        if (c.folded || other.header.CornerRadius.BottomLeft != 19)
            return 7;
        other.Join(c);
        var third = new Deck(Path.GetDirectoryName(args[1]), null);
        third.Join(c);
        if (c.row.Children.Count != 3 || other.IsVisible || third.IsVisible)
            return 8;
        var pos = c.Top;
        var x = c.Left;
        third.SelectTab();
        if (c.folder != Path.GetDirectoryName(args[1]) || c.Top != pos || c.Left != x || c.Height != 348 ||
            !c.IsVisible)
            return 9;
        other.SelectTab();
        if (c.rank != 1 || c.folder != "" || c.folded)
            return 10;
        c.ToggleEdge();
        if (c.edge == "")
            return 22;
        loading = false;
        Save();
        loading = true;
        var lines = File.ReadAllLines(config);
        File.Delete(config);
        foreach (var d in cards.ToArray())
            d.Close();
        foreach (var line in lines)
        {
            var a = line.Split('|');
            new Deck(a[6], a);
        }
        var host = cards.Single(d => d.active);
        host.ArrangeStack();
        if (host.edge == "")
            return 23;
        foreach (char side in "LRTB")
        {
            host.edge = side.ToString();
            host.Snap(false);
            if (Motion)
            {
                host.Tuck();
                Pump(55);
                if (!host.leaving)
                    return 28;
                host.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                Pump(310);
                if (host.leaving || host.lip != null || !host.IsVisible || host.frame.Opacity != 1)
                    return 29;
            }
            host.Tuck();
            Pump(300);
            if (host.IsVisible || host.lip == null || !host.lip.IsVisible)
                return 24;
            var a = host.Area();
            if (!a.Contains(new Rect(host.lip.Left, host.lip.Top, host.lip.Width, host.lip.Height)))
                return 25;
            host.Reveal();
            Pump(300);
            if (!host.IsVisible || host.lip != null)
                return 26;
        }
        host.ToggleEdge();
        if (host.edge != "" || host.Topmost)
            return 27;
        if (host.rank != 1 || cards.Count(d => d.IsVisible) != 1 || host.row.Children.Count != 3)
            return 11;
        host.StackCards() [0].SelectTab();
        host.Height = 160;
        host.UpdateLayout();
        host.UpdateRail();
        if (host.scroll.ScrollableHeight <= 0 || host.thumb.Visibility != Visibility.Visible)
            return 15;
        host.scroll.ScrollToBottom();
        host.UpdateLayout();
        if (host.thumb.Margin.Top <= 0)
            return 16;
        host.Height = 348;
        host.UpdateLayout();
        if (host.thumb.Visibility != Visibility.Hidden)
            return 17;
        if (host.items.Children.Count != 2 || host.folder != args[1])
            return 12;
        host.Separate();
        if (cards.Count(d => d.IsVisible) != 2)
            return 13;
        host.StackAll();
        host.Fold();
        host.Fold();
        if (host.row.Children.Count != 3 || host.Height != 348)
            return 14;
        foreach (var d in cards.ToArray())
            d.Close();
        return 0;
    }
}
