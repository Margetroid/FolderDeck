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
    string edge = "";
    Window lip;
    bool menuOpen, busy;
    DispatcherTimer delay = new DispatcherTimer();
    Rect Area()
    {
        var source = PresentationSource.FromVisual(this);
        if (source == null)
            return SystemParameters.WorkArea;
        var m = source.CompositionTarget.TransformToDevice;
        var pt = m.Transform(new Point(Left + Width / 2, Top + Height / 2));
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)pt.X, (int)pt.Y));
        var a = screen.WorkingArea;
        return new Rect(a.Left / m.M11, a.Top / m.M22, a.Width / m.M11, a.Height / m.M22);
    }
    void Snap(bool nearest)
    {
        if (edge == "" || !active)
            return;
        var a = Area();
        if (nearest)
        {
            var dist = new[] { Math.Abs(Left - a.Left), Math.Abs(a.Right - Left - Width), Math.Abs(Top - a.Top),
                               Math.Abs(a.Bottom - Top - Height) };
            edge = "LRTB" [Array.IndexOf(dist, dist.Min())].ToString();
        }
        Left = edge == "L"   ? a.Left
               : edge == "R" ? Math.Max(a.Left, a.Right - Width)
                             : Math.Max(a.Left, Math.Min(a.Right - Width, Left));
        Top = edge == "T"   ? a.Top
              : edge == "B" ? Math.Max(a.Top, a.Bottom - Height)
                            : Math.Max(a.Top, Math.Min(a.Bottom - Height, Top));
        foreach (var c in StackCards())
        {
            c.edge = edge;
            c.Left = Left;
            c.Top = Top;
        }
    }
    static bool Motion
    {
        get {
            return SystemParameters.ClientAreaAnimation;
        }
    }
    static DoubleAnimation Ease(double from, double to, int ms, bool inward = false)
    {
        return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = inward ? EasingMode.EaseIn : EasingMode.EaseOut }
        };
    }
    static void Tint(Border b, Brush end)
    {
        var before = b.Background as SolidColorBrush;
        var after = end as SolidColorBrush;
        if (!Motion || before == null || after == null)
        {
            b.Background = end;
            return;
        }
        var fill = new SolidColorBrush(after.Color);
        b.Background = fill;
        fill.BeginAnimation(SolidColorBrush.ColorProperty,
                            new ColorAnimation(before.Color, after.Color,
                                               TimeSpan.FromMilliseconds(115)) { FillBehavior = FillBehavior.Stop });
    }
    void EnterContent(int direction)
    {
        if (!Motion)
            return;
        var move = new TranslateTransform();
        scroll.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.XProperty, Ease(direction * 14, 0, 175));
        scroll.BeginAnimation(OpacityProperty, Ease(0.25, 1, 155));
    }
    bool leaving;
    int revision;
    void StopSlide()
    {
        revision++;
        leaving = false;
        frame.BeginAnimation(OpacityProperty, null);
        frame.RenderTransform = Transform.Identity;
    }
    void Slide(bool closing, Action done)
    {
        double current = frame.Opacity;
        var old = frame.RenderTransform as TranslateTransform;
        bool across = edge == "L" || edge == "R";
        double distance = (edge == "L" || edge == "T" ? -1 : 1) * (across ? Width : Height);
        double origin = old == null ? (closing ? 0 : distance) : (across ? old.X : old.Y);
        StopSlide();
        if (!Motion)
        {
            done();
            return;
        }
        leaving = closing;
        int version = revision;
        var move = new TranslateTransform();
        frame.RenderTransform = move;
        var duration = closing ? 170 : 225;
        var shift = Ease(origin, closing ? distance : 0, duration, closing);
        var opacity = Ease(old == null && !closing ? 0.15 : current, closing ? 0 : 1, duration, closing);
        opacity.FillBehavior = shift.FillBehavior = FillBehavior.HoldEnd;
        opacity.Completed += delegate
        {
            if (version != revision)
                return;
            StopSlide();
            done();
        };
        move.BeginAnimation(across ? TranslateTransform.XProperty : TranslateTransform.YProperty, shift);
        frame.BeginAnimation(OpacityProperty, opacity);
    }
    void Arm(int ms = 700)
    {
        delay.Stop();
        if (edge == "" || !active || !IsVisible || menuOpen || busy || lip != null)
            return;
        delay.Interval = TimeSpan.FromMilliseconds(ms);
        delay.Start();
    }
    void ClearLip()
    {
        StopSlide();
        delay.Stop();
        if (lip != null)
        {
            var w = lip;
            lip = null;
            w.Close();
        }
    }
    void Reveal(int ms = 700)
    {
        bool hidden = lip != null;
        ClearLip();
        if (!active)
            return;
        if (!IsVisible)
            Show();
        if (edge != "")
        {
            Snap(false);
            Topmost = true;
            if (hidden)
                Slide(false, delegate {});
            Arm(ms);
        }
    }
    void Tuck()
    {
        delay.Stop();
        if (leaving || edge == "" || !active || !IsVisible || lip != null)
            return;
        Slide(true, FinishTuck);
    }
    void FinishTuck()
    {
        delay.Stop();
        if (edge == "" || !active || !IsVisible || lip != null)
            return;
        Snap(false);
        var a = Area();
        bool vertical = edge == "L" || edge == "R";
        double w = vertical ? 10 : 68, h = vertical ? 68 : 10;
        double x = edge == "L"   ? a.Left
                   : edge == "R" ? a.Right - w
                                 : Math.Max(a.Left, Math.Min(a.Right - w, Left + (Width - w) / 2));
        double y = edge == "T"   ? a.Top
                   : edge == "B" ? a.Bottom - h
                                 : Math.Max(a.Top, Math.Min(a.Bottom - h, Top + (Height - h) / 2));

        var occupied = cards.Where(c => c.lip != null)
                           .Select(c => new Rect(c.lip.Left, c.lip.Top, c.lip.Width, c.lip.Height))
                           .ToList();
        for (int i = 0; i <= occupied.Count * 2 + 2; i++)
        {
            double step = ((i + 1) / 2) * 74 * (i % 2 == 0 ? -1 : 1);
            var slot = new Rect(x + (vertical ? 0 : step), y + (vertical ? step : 0), w, h);
            if (a.Contains(slot) && !occupied.Any(r => r.IntersectsWith(slot)))
            {
                x = slot.X;
                y = slot.Y;
                break;
            }
        }
        var stripe = Box(null, 3);
        stripe.Background = B(colors[tint]);
        stripe.Width = vertical ? 4 : 44;
        stripe.Height = vertical ? 44 : 4;
        var shell = Box(stripe, 5);
        shell.Background = B("#ED202934");
        shell.Cursor = Cursors.Hand;
        shell.ToolTip = title.Text;
        var handle = new Window { WindowStyle = WindowStyle.None,
                                  ResizeMode = ResizeMode.NoResize,
                                  AllowsTransparency = true,
                                  Background = Brushes.Transparent,
                                  Topmost = true,
                                  ShowActivated = false,
                                  ShowInTaskbar = false,
                                  Width = w,
                                  Height = h,
                                  Left = x,
                                  Top = y,
                                  Content = shell };
        lip = handle;
        handle.MouseEnter += delegate
        {
            if (lip == handle)
                Dispatcher.BeginInvoke(new Action(() =>
                                                  {
                                                      if (lip == handle)
                                                          Reveal();
                                                  }));
        };
        handle.Closed += delegate
        {
            if (lip == handle)
                lip = null;
        };
        Hide();
        Topmost = false;
        handle.Show();
        if (Motion)
            shell.BeginAnimation(OpacityProperty, Ease(0, 1, 120));
    }
    void ToggleEdge()
    {
        if (edge == "")
        {
            edge = "R";
            Snap(true);
            Arm();
        }
        else
        {
            ClearLip();
            Topmost = false;
            edge = "";
            foreach (var c in StackCards())
                c.edge = "";
        }
        Save();
    }
    void EdgeEvents()
    {
        MouseEnter += delegate
        {
            delay.Stop();
            if (leaving)
                Slide(false, delegate {});
        };
        MouseLeave += delegate
        {
            Arm();
        };
        delay.Tick += delegate
        {
            delay.Stop();
            if (!IsVisible || IsMouseOver || menuOpen || busy)
                return;
            if (Mouse.Captured != null || Mouse.LeftButton == MouseButtonState.Pressed)
            {
                Arm();
                return;
            }
            Tuck();
        };
    }
}
