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
    [STAThread]
    public static int Main(string[] args)
    {

        bool first;
        mutex = new System.Threading.Mutex(true, "Local\\FolderDeck_v1", out first);
        if (!first)
        {
            MessageBox.Show("FolderDeck 已运行，请从系统托盘打开。");
            return 0;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        tray = new Forms.NotifyIcon { Icon = appIcon, Text = "FolderDeck", Visible = true };
        var m = new Forms.ContextMenuStrip();
        m.Items.Add("新建卡片", null, delegate { NewCard(); });
        m.Items.Add("添加文件夹", null, delegate { Pick(); });
        Action show = () =>
        {
            foreach (var c in cards.Where(d => d.active))
            {
                c.WindowState = WindowState.Normal;
                c.Reveal(4500);
                c.Activate();
            }
        };
        m.Items.Add("显示卡片", null, delegate { show(); });
        m.Items.Add("退出", null, delegate { Quit(); });
        tray.ContextMenuStrip = m;
        tray.DoubleClick += delegate
        {
            show();
        };
        if (File.Exists(config))
            foreach (var line in File.ReadAllLines(config))
                try
                {
                    var a = line.Split('|');
                    new Deck(a[6], a);
                }
                catch
                {
                }
        if (cards.Count == 0)
            new Deck("", null).Show();
        foreach (var set in cards.GroupBy(c => c.group))
        {
            var current = set.FirstOrDefault(d => d.active) ?? set.First();
            current.active = true;
            current.ArrangeStack();
        }
        loading = false;
        app.Run();
        return 0;
    }
}
