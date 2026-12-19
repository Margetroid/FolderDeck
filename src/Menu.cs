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
    const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string StartupCommand
    {
        get {
            return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\"";
        }
    }
    static bool StartupEnabled()
    {
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(runKey)) return key != null &&
            String.Equals(key.GetValue("FolderDeck") as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
    }
    static void ToggleStartup()
    {
        try
        {
            bool enabled = StartupEnabled();
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(runKey))
            {
                if (enabled)
                    key.DeleteValue("FolderDeck", false);
                else
                    key.SetValue("FolderDeck", StartupCommand, Microsoft.Win32.RegistryValueKind.String);
            }
            if (StartupEnabled() == enabled)
                throw new IOException("登录启动设置未生效。");
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "开机自启");
        }
    }
    static ControlTemplate Skin(string markup)
    {
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(markup);
    }
    static readonly ControlTemplate menuSkin = Skin(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'>
 <Border Background='#FE20252F' CornerRadius='15' Padding='7' BorderBrush='#18FFFFFF' BorderThickness='1'>
 <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False'><ItemsPresenter/></ScrollViewer>
 </Border></ControlTemplate>");
    static readonly ControlTemplate rowSkin = Skin(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='MenuItem'>
 <Border x:Name='row' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' CornerRadius='8' Padding='10,0' Background='Transparent'>
 <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/></Border>
 <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='#18FFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    ContextMenu BuildMenu()
    {
        var menu = new ContextMenu { FontFamily = FontFamily,
                                     Background = Brushes.Transparent,
                                     BorderThickness = new Thickness(0),
                                     FontSize = 13,
                                     Foreground = B("#F1F4FA"),
                                     Template = menuSkin,
                                     Width = 244,
                                     MaxHeight = SystemParameters.WorkArea.Height - 24,
                                     HasDropShadow = false };
        Action<string> section = name =>
        {
            var label = new TextBlock { Text = name, FontSize = 11, Foreground = B("#94A4B8"),
                                        Margin = new Thickness(1, 7, 0, 4) };
            menu.Items.Add(new MenuItem { Header = label, IsEnabled = false, Focusable = false,
                                          IsHitTestVisible = false, Template = rowSkin, Height = 29 });
        };
        Action<string, string, Action, UIElement> row = (icon, label, run, extra) =>
        {
            var panel = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            var glyph = Glyph(icon);
            glyph.Width = 16;
            glyph.Margin = new Thickness(0, 0, 11, 0);
            glyph.Foreground = B("#B5C2D2");
            glyph.FontSize = 14;
            panel.Children.Add(glyph);
            if (extra != null)
            {
                DockPanel.SetDock(extra, Dock.Right);
                panel.Children.Add(extra);
            }
            panel.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center,
                                               Foreground = B(label == "退出程序" ? "#FFB1AB" : "#EEF2F7") });
            var item = new MenuItem { Header = panel, Height = 33, Template = rowSkin };
            System.Windows.Automation.AutomationProperties.SetName(item, label);
            item.Click += delegate
            {
                menu.IsOpen = false;
                Dispatcher.BeginInvoke(new Action(() =>
                                                  {
                                                      busy = true;
                                                      try
                                                      {
                                                          run();
                                                      }
                                                      finally
                                                      {
                                                          busy = false;
                                                          Arm();
                                                      }
                                                  }));
            };
            menu.Items.Add(item);
        };
        Func<bool, Border> toggle = on =>
        {
            var knob = Box(null, 7);
            knob.Width = knob.Height = 12;
            knob.Margin = new Thickness(3, 0, 3, 0);
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.Background = B(on ? "#18222B" : "#E1E8EF");
            var track = Box(knob, 9);
            track.Width = 32;
            track.Height = 18;
            track.Background = B(on ? colors[tint] : "#515B6C");
            return track;
        };
        section("文件夹与标签");
        if (folder != "")
            row("\uE8B7", "在资源管理器中打开", () => OpenPath(folder), null);
        row("\uE72C", "刷新", Bind, null);
        row("\uE710", "添加文件夹标签", PickTab, null);
        row("\uE78B", "新建独立卡片", NewCard, null);
        if (cards.Any(c => c.group != group))
            row("\uE8FD", "合并所有卡片", StackAll, null);
        if (StackCards().Count > 1)
            row("\uE8A7", "拆为独立卡片", Separate, null);
        if (folder != "" || cards.Count > 1)
            row("\uE711", StackCards().Count > 1 ? "关闭当前标签" : "移除卡片",
                () =>
                {
                    if (cards.Count == 1)
                    {
                        folder = "";
                        SetFold(false);
                        Bind();
                    }
                    else
                        Close();
                    Save();
                },
                null);
        section("卡片外观");
        row("\uE7F4", "贴边收纳", ToggleEdge, toggle(edge != ""));
        var chip = Box(null, 8);
        chip.Height = chip.Width = 15;
        chip.Background = B(colors[tint]);
        chip.Margin = new Thickness(0, 0, 8, 0);
        row("\uE790", "切换主题色",
            () =>
            {
                tint = (tint + 1) % colors.Length;
                Paint();
                DrawTabs();
                Save();
            },
            chip);
        row("\uE91B", glass && !blurActive ? "毛玻璃（仅透明）" : "毛玻璃",
            () =>
            {
                glass = !glass;
                ApplyGlass();
                Save();
            },
            toggle(glass));
        section("背景透明度");
        var levels =
            new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (int level in new[] { 15, 30, 42, 55, 65, 75 })
        {
            var text =
                new TextBlock { Text = level + "%", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center,
                                VerticalAlignment = VerticalAlignment.Center,
                                Foreground = B(glass && transparency == level ? colors[tint] : "#C6D0DD") };
            var choice = ActionBox(text, "背景透明度 " + level + "%",
                                   () =>
                                   {
                                       glass = true;
                                       transparency = level;
                                       ApplyGlass();
                                       Save();
                                       menu.IsOpen = false;
                                   });
            choice.Width = 32;
            choice.Height = 26;
            choice.Margin = new Thickness(1, 0, 1, 0);
            if (glass && transparency == level)
            {
                choice.Background = B("#25FFFFFF");
                choice.MouseLeave += delegate
                {
                    choice.Background = B("#25FFFFFF");
                };
            }
            levels.Children.Add(choice);
        }
        menu.Items.Add(new MenuItem { Header = levels, Template = rowSkin, StaysOpenOnClick = true, Height = 32,
                                      Focusable = false });
        section("应用");
        row("\uE768", "开机自启", ToggleStartup, toggle(StartupEnabled()));
        row("\uE7E8", "退出程序", Quit, null);
        return menu;
    }
}
