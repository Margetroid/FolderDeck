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
    void Changed(object sender, FileSystemEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
                                          {
                                              if (cards.Contains(this))
                                              {
                                                  debounce.Stop();
                                                  debounce.Start();
                                              }
                                          }));
    }
    void Bind()
    {
        page = 0;
        if (watch != null)
        {
            watch.Dispose();
            watch = null;
        }
        if (folder != "")
            try
            {
                watch = new FileSystemWatcher(folder);
                watch.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName;
                watch.Created += Changed;
                watch.Deleted += Changed;
                watch.Renamed += Changed;
                watch.EnableRaisingEvents = true;
            }
            catch
            {
            }
        LayoutCard();
        Refresh();
        if (cards.Contains(this) && active)
            DrawTabs();
    }
    void Refresh()
    {
        items.Children.Clear();
        items.ItemWidth = Double.NaN;
        BadgeMode(StackCards().Count);
        count.Text = "";
        title.Text = folder == "" ? "新建文件夹卡片" : new DirectoryInfo(folder).Name;
        title.ToolTip = folder;
        string hint = "拖入文件夹，或点击这里选择";
        if (folder != "")
            try
            {
                var list = new DirectoryInfo(folder)
                               .EnumerateFileSystemInfos()
                               .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                               .OrderByDescending(f => f is DirectoryInfo)
                               .ThenBy(f => f.Name)
                               .ToArray();
                count.Text = list.Length.ToString();
                hint = "文件夹为空";
                if (page * 100 >= list.Length)
                    page = 0;
                if (list.Length > 100)
                {
                    Action<string, int> nav = (label, step) =>
                    {
                        var b =
                            ActionBox(new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center,
                                                      VerticalAlignment = VerticalAlignment.Center },
                                      label,
                                      () =>
                                      {
                                          page += step;
                                          Refresh();
                                          scroll.ScrollToTop();
                                      });
                        b.Height = 96;
                        items.Children.Add(b);
                    };
                    if (page > 0)
                        nav("← 上一页", -1);
                    if ((page + 1) * 100 < list.Length)
                        nav("下一页 →", 1);
                    count.Text = (page + 1) + "/" + ((list.Length + 99) / 100) + " 页";
                }
                foreach (var f in list.Skip(page * 100).Take(100))
                    Tile(f);
                if (list.Length > 0)
                {
                    items.ItemWidth = 94;
                    double w = scroll.ViewportWidth;
                    if (w > 0 && items.Children.Count == 1 && ((Border)items.Children[0]).Height == 150)
                    {
                        ((Border)items.Children[0]).Width = w - 1;
                        return;
                    }
                    if (w > 0)
                        items.ItemWidth = Math.Floor(w / Math.Max(1, Math.Floor(w / 89)));
                    return;
                }
            }
            catch
            {
                hint = "无法读取文件夹，点击重试";
            }
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var icon = Glyph("\uE8B7");
        icon.FontSize = 36;
        icon.Foreground = count.Foreground;
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = hint, Margin = new Thickness(0, 14, 0, 0),
                                           HorizontalAlignment = HorizontalAlignment.Center });
        var box = ActionBox(panel, hint,
                            () =>
                            {
                                if (folder == "")
                                    Pick(this);
                                else
                                    Bind();
                            });
        box.Height = 150;
        box.Width = Width - 32;
        items.Children.Add(box);
    }
    void Tile(FileSystemInfo f)
    {
        var p = new StackPanel { Margin = new Thickness(4, 10, 4, 0) };
        Info info;
        var img = new Image { Height = 36, Width = 36, SnapsToDevicePixels = true };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        if (SHGetFileInfo(f.FullName, 0, out info, (uint)Marshal.SizeOf(typeof(Info)), 256) != IntPtr.Zero &&
            info.icon != IntPtr.Zero)
        {
            try
            {
                img.Source = Imaging.CreateBitmapSourceFromHIcon(
                    info.icon, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
            finally
            {
                DestroyIcon(info.icon);
            }
        }
        p.Children.Add(img);
        p.Children.Add(new TextBlock { Text = DisplayName(f), Foreground = B("#E5EBF4"),
                                       TextAlignment = TextAlignment.Center, FontSize = 12.5, LineHeight = 17,
                                       LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                                       TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                                       Height = 34, Margin = new Thickness(0, 8, 0, 0) });
        var box = Box(p, 12);
        box.Height = 96;
        box.ToolTip = f.FullName;
        ToolTipService.SetInitialShowDelay(box, 350);
        box.MouseEnter += delegate
        {
            Tint(box, B("#20FFFFFF"));
        };
        box.MouseLeave += delegate
        {
            Tint(box, B("#00FFFFFF"));
        };
        box.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2)
                OpenPath(f.FullName);
        };
        items.Children.Add(box);
    }
    static void Quit()
    {
        loading = true;
        if (tray != null)
        {
            tray.Visible = false;
            tray.Dispose();
            tray = null;
        }
        Application.Current.Shutdown();
    }
}
