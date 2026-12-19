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
    static void Save()
    {
        if (loading)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(
                config, cards.Select(c => String.Format(CultureInfo.InvariantCulture,
                                                        "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}|{12}",
                                                        c.Left, c.Top, c.Width, c.expanded, c.folded, c.tint, c.folder,
                                                        c.glass, c.transparency, c.group, c.rank, c.active, c.edge)));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "无法保存布局");
        }
    }
    static void NewCard()
    {
        var c = new Deck("", null);
        c.Show();
        Save();
    }
    void Place(Rect area)
    {
        var used = cards.Where(c => c != this).Select(c => new Rect(c.Left, c.Top, c.Width, c.expanded)).ToList();
        var xs = new List<double> { area.Right - Width - 20, area.Left + 20 };
        var ys = new List<double> { area.Top + 20, area.Bottom - expanded - 20 };
        foreach (var r in used)
        {
            xs.Add(r.Left - Width - 16);
            xs.Add(r.Right + 16);
            ys.Add(r.Bottom + 16);
            ys.Add(r.Top - expanded - 16);
        }
        double best = double.MaxValue;
        foreach (var y in ys.Distinct().OrderBy(v => v))
            foreach (var x in xs.Distinct().OrderByDescending(v => v))
            {
                var slot = new Rect(x, y, Width, expanded);
                if (!area.Contains(slot))
                    continue;
                slot.Inflate(15, 15);
                double overlap = 0;
                foreach (var r in used)
                {
                    var hit = Rect.Intersect(slot, r);
                    if (!hit.IsEmpty)
                        overlap += hit.Width * hit.Height;
                }
                if (overlap < best)
                {
                    Left = x;
                    Top = y;
                    best = overlap;
                    if (best == 0)
                        return;
                }
            }
    }
    static void Add(string path, Deck target = null)
    {
        if (target != null && target.folder == "")
        {
            target.folder = path;
            if (target.folded)
                target.Fold();
            target.Bind();
            Save();
            return;
        }
        var existing = cards.FirstOrDefault(c => String.Equals(c.folder, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            existing.SelectTab();
            return;
        }
        var empty = cards.FirstOrDefault(c => c.folder == "");
        if (empty != null)
        {
            empty.folder = path;
            empty.Bind();
            empty.SelectTab();
            Save();
            return;
        }
        new Deck(path, null).Show();
        Save();
    }
    static void Pick(Deck target = null)
    {
        using (var p =
                   new Forms.FolderBrowserDialog { Description = "选择要展开的文件夹", ShowNewFolderButton = false })
        {
            if (p.ShowDialog() == Forms.DialogResult.OK)
                Add(p.SelectedPath, target);
        }
    }
    void OpenPath(string p)
    {
        try
        {
            Process.Start(new ProcessStartInfo(p) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "无法打开");
        }
    }
}
