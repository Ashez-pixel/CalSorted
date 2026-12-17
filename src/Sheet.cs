using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace CalSorted;
public partial class Board
{
    void ShowSheet(string title)
    {
        SheetTitle.Text = title; Sheet.Children.Clear(); Shade.Visibility = Visibility.Visible; MainPane.IsEnabled = false;
        if (Sheet.Parent is ScrollViewer sv) sv.ScrollToTop();
    }
    void HideSheet() { signInStop?.Cancel(); Shade.Visibility = Visibility.Collapsed; MainPane.IsEnabled = true; }
    void Dismiss(object s, MouseButtonEventArgs e) { if (e.OriginalSource == Shade) HideSheet(); }
    void CloseSheet(object s, RoutedEventArgs e) => HideSheet();
    void Line(string text, string? color = null, double size = 14)
    {
        var line = T(text, size, color ?? muted); line.TextWrapping = TextWrapping.Wrap; line.Margin = new(0, 4, 0, 6); Sheet.Children.Add(line);
    }
    void OpenDate(object s, MouseButtonEventArgs e)
    {
        e.Handled = true; Month(date);
    }
    void Details(Item item, Lane lane, string color)
    {
        ShowSheet(item.Title);
        var source = raw.FirstOrDefault(l => l.Events.Any(i => ReferenceEquals(i, item)));
        Line(lane.Name + (source != null && lane.Key != source.Key ? "   ·   " + source.Name : "") + (item.Repeat ? "   ·   重复日程" : ""), color);
        var s = Local(item.Start); var f = Local(item.End);
        Line(item.AllDay ? date.ToString("M月d日") + "  全天" : s.ToString("M月d日 HH:mm") + " – " + f.ToString(f.Date == s.Date ? "HH:mm" : "M月d日 HH:mm") + "   ·   " + Duration(item), ink, 16);
        FinishButton(item, lane);
        if (Locked(item) == null)
        {
            var move = new Button { Content = "更改日期…", Background = Soft, Margin = new(0, 4, 0, 8) };
            move.Click += (_, _) => MoveSheet(item, lane); Sheet.Children.Add(move);
        }
        else Line(Locked(item)!, muted, 12);
        if (item.Place != "") Line(item.Place);
        if (item.Online) Line("线上会议");
        if (!string.IsNullOrEmpty(item.Notes))
        {
            var notes = new TextBox { Text = item.Notes, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new(0), Height = double.NaN, Padding = new(0), Margin = new(0, 6, 0, 0), Foreground = B(ink) };
            Sheet.Children.Add(notes);
        }
    }
    void Settings(object s, RoutedEventArgs e)
    {
        ShowSheet("设置");
        if (!demo)
        {
            var setup = new Button { Content = Configured ? "飞书连接与重新授权" : "连接飞书日历", Background = Soft, Margin = new(0, 0, 0, 10) };
            setup.Click += (_, _) => ConnectionSheet(); Sheet.Children.Add(setup);
        }
        Line("管理分栏", ink, 16);
        var hide = new CheckBox { Content = "隐藏没有日程的列", IsChecked = opt.HideEmpty, Margin = new(0, 4, 0, 12) };
        Sheet.Children.Add(hide);
        if (opt.LaneOrder.Count > 0)
        {
            var restore = new Button { Content = "恢复默认列顺序", Background = Soft, HorizontalAlignment = HorizontalAlignment.Left };
            restore.Click += (_, _) => { opt.LaneOrder.Clear(); Save(); HideSheet(); HScroll.ScrollToLeftEnd(); Render(); };
            Sheet.Children.Add(restore);
        }
        Line("每本飞书日历单独一列。添加项目后，标题含关键词的日程会移到第一个匹配的项目列。仅更改本机显示。");
        Line("多个关键词用逗号分开，例如「A项目，项目A」。", muted, 13);
        var rows = new StackPanel(); Sheet.Children.Add(rows);
        var fields = new List<(TextBox name, TextBox words)>();
        void Add(string name, string words)
        {
            var grid = new Grid { Margin = new(0, 5, 0, 3) };
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(1.7, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(42) });
            var n = new TextBox { Text = name, ToolTip = "项目列名", Margin = new(0, 0, 5, 0), MaxLength = 30 };
            var w = new TextBox { Text = words, ToolTip = "匹配标题的关键词", MaxLength = 300 };
            var remove = new Button { Content = "移除", Foreground = B(red), FontSize = 12, Padding = new(4, 3, 4, 3) };
            fields.Add((n, w)); Grid.SetColumn(w, 1); Grid.SetColumn(remove, 2);
            grid.Children.Add(n); grid.Children.Add(w); grid.Children.Add(remove); rows.Children.Add(grid);
            remove.Click += (_, _) => { fields.Remove((n, w)); rows.Children.Remove(grid); };
            if (name == "") { n.Focus(); n.BringIntoView(); }
        }
        foreach (var r in opt.Rules) Add(r.Name, r.Words);
        var info = T("", 12, red); Sheet.Children.Add(info);
        var buttons = new DockPanel { Margin = new(0, 10, 0, 0) };
        var add = new Button { Content = "＋ 添加项目列", Foreground = B(opt.Dark ? "#64B5FF" : "#0070DC"), HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) => { Add("", ""); info.Text = "左侧填列名，右侧填关键词。"; };
        var save = new Button { Content = "保存", Width = 79, Background = B("#007AFF"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right };
        save.Click += (_, _) =>
        {
            var rules = fields.Select(i => new Rule(i.name.Text.Trim(), i.words.Text.Trim())).ToList();
            if (rules.Any(r => r.Name == "" || r.Words.Trim(' ', ',', '，', ';', '；', '、') == "") || rules.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rules.Count)
            {
                info.Text = "请填写不同的列名和对应关键词。"; return;
            }
            opt.Rules = rules; opt.HideEmpty = hide.IsChecked == true; Save(); HideSheet(); HScroll.ScrollToLeftEnd(); Render();
        };
        buttons.Children.Add(add); buttons.Children.Add(save); Sheet.Children.Add(buttons);
    }
}
